using System;
using UnityEngine;

namespace StackBAGG.Downrange
{
    public struct ProjectileImpactEvent
    {
        public int ProjectileId;
        public Vector3 Point;
        public Vector3 Normal;
        public Collider Collider;
        public ProjectileState StateAtImpact;
        public ImpactResult Impact;
    }

    /// <summary>
    /// Zero-GC pooled 3D ballistics manager with swept Physics.Raycast collision and penetration/ricochet.
    /// </summary>
    public class BallisticWorld : MonoBehaviour
    {
        [Tooltip("Maximum simultaneously active projectiles in the preallocated pool.")]
        public int MaxActiveProjectiles = 512;

        [Tooltip("Maximum lifetime (seconds) before an airborne projectile is retired.")]
        public float MaxFlightTimeSeconds = 60f;

        [Tooltip("LayerMask tested by swept segment raycasts.")]
        public LayerMask CollisionMask = ~0;

        [Tooltip("Environment asset (falls back to ICAO sea level when unassigned).")]
        public BallisticEnvironmentAsset EnvironmentAsset;

        [Tooltip("Override environment spec directly at runtime (used if EnvironmentAsset is null).")]
        public EnvironmentSpec RuntimeEnvironment = EnvironmentSpec.SeaLevel;

        [Tooltip("Number of RK4 sub-steps per FixedUpdate for high-precision curves.")]
        [Range(1, 8)]
        public int SubStepsPerFixedUpdate = 2;

        public event Action<ProjectileImpactEvent> OnProjectileImpact;
        public event Action<int, Vector3, ProjectileState> OnTransonicCrossing;
        public event Action<int, Vector3, Vector3> OnProjectileSegment;
        public event Action<int, ProjectileState> OnProjectileExpired;

        private struct Slot
        {
            public bool InUse;
            public int Id;
            public EffectiveShot Shot;
            public ProjectileState State;
            public ulong Seed;
        }

        private Slot[] _pool;
        private int _nextId = 1;

        public int ActiveCount { get; private set; }

        public EnvironmentSpec CurrentEnvironment =>
            EnvironmentAsset != null ? EnvironmentAsset.Spec : RuntimeEnvironment;

        private void Awake()
        {
            EnsurePool();
        }

        private void EnsurePool()
        {
            int cap = Mathf.Max(16, MaxActiveProjectiles);
            if (_pool == null || _pool.Length != cap)
            {
                _pool = new Slot[cap];
            }
        }

        /// <summary>
        /// Spawns a single projectile (or pellet) into the zero-GC pool and returns its handle ID (-1 if full).
        /// </summary>
        public int SpawnProjectile(in EffectiveShot shot, in ProjectileState initialState, ulong seed)
        {
            EnsurePool();
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].InUse)
                {
                    int id = _nextId++;
                    _pool[i] = new Slot
                    {
                        InUse = true,
                        Id = id,
                        Shot = shot,
                        State = initialState,
                        Seed = seed
                    };
                    ActiveCount++;
                    return id;
                }
            }
            return -1;
        }

        public void ClearAll()
        {
            if (_pool == null) return;
            for (int i = 0; i < _pool.Length; i++) _pool[i].InUse = false;
            ActiveCount = 0;
        }

        private void FixedUpdate()
        {
            if (_pool == null || ActiveCount == 0) return;

            EnvironmentSpec env = CurrentEnvironment;
            int subSteps = Mathf.Clamp(SubStepsPerFixedUpdate, 1, 8);
            double dt = Time.fixedDeltaTime / subSteps;

            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].InUse) continue;

                for (int s = 0; s < subSteps && _pool[i].InUse; s++)
                {
                    StepSlot(ref _pool[i], in env, dt);
                }
            }
        }

        private void StepSlot(ref Slot slot, in EnvironmentSpec env, double dt)
        {
            StepResult step = BallisticMath.StepRk4(ref slot.State, in slot.Shot, in env, dt);
            Vector3 from = step.PrevPosition.ToUnity();
            Vector3 to = step.NextPosition.ToUnity();
            Vector3 seg = to - from;
            float segLen = seg.magnitude;

            if (step.CrossedTransonic)
            {
                OnTransonicCrossing?.Invoke(slot.Id, to, slot.State);
            }

            if (segLen > 1e-5f && Physics.Raycast(from, seg / segLen, out RaycastHit hit, segLen, CollisionMask, QueryTriggerInteraction.Ignore))
            {
                OnProjectileSegment?.Invoke(slot.Id, from, hit.point);

                BallisticSurface surfComp = hit.collider != null ? hit.collider.GetComponent<BallisticSurface>() : null;
                SurfaceSpec surfSpec = surfComp != null ? surfComp.GetSpec() : SurfaceSpec.DirtBerm;

                ImpactResult impact = BallisticMath.EvaluateImpact(
                    in slot.State,
                    in slot.Shot,
                    BallisticVec3.FromUnity(hit.normal),
                    in surfSpec,
                    slot.Seed ^ (ulong)(slot.State.TimeS * 10000.0));

                OnProjectileImpact?.Invoke(new ProjectileImpactEvent
                {
                    ProjectileId = slot.Id,
                    Point = hit.point,
                    Normal = hit.normal,
                    Collider = hit.collider,
                    StateAtImpact = slot.State,
                    Impact = impact
                });

                if (impact.Outcome == ImpactOutcome.Penetrated || impact.Outcome == ImpactOutcome.Ricocheted)
                {
                    Vector3 nudge = impact.Outcome == ImpactOutcome.Penetrated
                        ? (seg / segLen) * 0.06f
                        : hit.normal * 0.02f;
                    slot.State.Position = BallisticVec3.FromUnity(hit.point + nudge);
                    slot.State.Velocity = impact.OutVelocity;
                    slot.State.SpeedMps = impact.OutVelocity.Magnitude;
                    slot.State.KineticEnergyJ = impact.RemainingEnergyJ;
                    if (slot.State.SpeedMps < 15.0)
                    {
                        Retire(ref slot);
                    }
                }
                else
                {
                    Retire(ref slot);
                }
                return;
            }

            OnProjectileSegment?.Invoke(slot.Id, from, to);

            if (!slot.State.Active || slot.State.TimeS >= MaxFlightTimeSeconds || slot.State.Position.Y < -500.0)
            {
                int expiredId = slot.Id;
                ProjectileState expiredState = slot.State;
                Retire(ref slot);
                OnProjectileExpired?.Invoke(expiredId, expiredState);
            }
        }

        private void Retire(ref Slot slot)
        {
            slot.InUse = false;
            slot.State.Active = false;
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
        }
    }
}
