using System;
using System.Collections.Generic;
using UnityEngine;

namespace StackBAGG.Downrange
{
    public struct ShotFiredEvent
    {
        public EffectiveShot ResolvedShot;
        public Vector3 MuzzlePosition;
        public Vector3 AimDirection;
        public RecoilResult Recoil;
        public int FirstProjectileId;
    }

    /// <summary>
    /// Drop-in weapon component combining FirearmProfile + ModificationProfiles + AmmoProfile into live projectiles.
    /// </summary>
    public class FirearmEmitter : MonoBehaviour
    {
        public BallisticWorld World;
        public Transform MuzzlePoint;
        public FirearmProfile Firearm;
        public AmmoProfile Ammo;
        public ModificationProfile[] Modifications;
        public MeasuredOverride MeasuredData;

        [Tooltip("Deterministic starting seed (0 uses an automatic incrementing seed).")]
        public ulong SeedCounter = 1;

        public event Action<ShotFiredEvent> OnFired;

        private readonly List<ModSpec> _modBuffer = new List<ModSpec>(8);

        public EffectiveShot ResolveCurrentShot()
        {
            FirearmSpec fw = Firearm != null
                ? Firearm.Spec
                : new FirearmSpec { BarrelLengthIn = 4.0, MassKg = 0.7, SightHeightIn = 0.65, BaseDispersionMoa = 0.85 };
            AmmoSpec am = Ammo != null
                ? Ammo.Spec
                : (Firearm != null && Firearm.DefaultAmmo != null
                    ? Firearm.DefaultAmmo.Spec
                    : new AmmoSpec
                    {
                        DragModel = DragModel.G1,
                        BcImperial = 0.12,
                        BulletWeightGr = 115.0,
                        BulletDiameterIn = 0.355,
                        MuzzleVelocityFps = 1180.0,
                        TestBarrelIn = 4.0,
                        PelletCount = 1
                    });

            _modBuffer.Clear();
            if (Modifications != null)
            {
                for (int i = 0; i < Modifications.Length; i++)
                {
                    if (Modifications[i] != null) _modBuffer.Add(Modifications[i].Spec);
                }
            }

            return BallisticMath.ResolveShot(in fw, in am, _modBuffer, MeasuredData.Enabled ? MeasuredData : (MeasuredOverride?)null);
        }

        public ShotFiredEvent Fire(bool applyDispersion = true)
        {
            Transform origin = MuzzlePoint != null ? MuzzlePoint : transform;
            Vector3 muzzlePos = origin.position;
            Vector3 aimDir = origin.forward;
            EffectiveShot resolved = ResolveCurrentShot();
            EnvironmentSpec env = World != null ? World.CurrentEnvironment : EnvironmentSpec.SeaLevel;

            ulong shotSeed = SeedCounter == 0 ? (ulong)Time.frameCount + 1UL : SeedCounter++;
            int firstId = -1;

            if (World != null)
            {
                int count = Mathf.Max(1, resolved.PelletCount);
                for (int p = 0; p < count; p++)
                {
                    ProjectileState state = applyDispersion
                        ? BallisticMath.SampleShot(in resolved, BallisticVec3.FromUnity(muzzlePos), BallisticVec3.FromUnity(aimDir), in env, shotSeed, p)
                        : BallisticMath.InitProjectile(in resolved, BallisticVec3.FromUnity(muzzlePos), BallisticVec3.FromUnity(aimDir), in env);
                    int id = World.SpawnProjectile(in resolved, in state, shotSeed ^ (ulong)(p + 1));
                    if (p == 0) firstId = id;
                }
            }

            ShotFiredEvent evt = new ShotFiredEvent
            {
                ResolvedShot = resolved,
                MuzzlePosition = muzzlePos,
                AimDirection = aimDir,
                Recoil = resolved.Recoil,
                FirstProjectileId = firstId
            };
            OnFired?.Invoke(evt);
            return evt;
        }
    }
}
