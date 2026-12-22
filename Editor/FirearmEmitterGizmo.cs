using UnityEditor;
using UnityEngine;

namespace StackBAGG.Downrange.Editor
{
    /// <summary>
    /// Draws a live 3D RK4 predicted arc (gold = supersonic, muted = subsonic) in the Unity Scene view.
    /// </summary>
    public static class FirearmEmitterGizmo
    {
        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void DrawTrajectory(FirearmEmitter emitter, GizmoType gizmoType)
        {
            if (emitter == null) return;
            Transform origin = emitter.MuzzlePoint != null ? emitter.MuzzlePoint : emitter.transform;
            EffectiveShot shot = emitter.ResolveCurrentShot();
            EnvironmentSpec env = emitter.World != null ? emitter.World.CurrentEnvironment : EnvironmentSpec.SeaLevel;

            ProjectileState st = BallisticMath.InitProjectile(
                in shot,
                BallisticVec3.FromUnity(origin.position),
                BallisticVec3.FromUnity(origin.forward),
                in env);

            const double dt = 0.04;
            const int maxSteps = 120; // ~4.8 s preview arc
            for (int i = 0; i < maxSteps && st.Active; i++)
            {
                StepResult step = BallisticMath.StepRk4(ref st, in shot, in env, dt, 0.0);
                Gizmos.color = st.IsSupersonic
                    ? new Color(0.82f, 0.67f, 0.32f, 0.9f)
                    : new Color(0.66f, 0.68f, 0.70f, 0.75f);
                Gizmos.DrawLine(step.PrevPosition.ToUnity(), step.NextPosition.ToUnity());

                if (step.CrossedTransonic)
                {
                    Gizmos.color = new Color(0.94f, 0.64f, 0.61f, 0.95f);
                    Gizmos.DrawWireSphere(step.NextPosition.ToUnity(), 0.25f);
                }
            }
        }
    }
}
