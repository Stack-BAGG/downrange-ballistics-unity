using UnityEngine;

namespace StackBAGG.Downrange
{
    public enum SurfacePreset
    {
        Custom = 0,
        Drywall = 1,
        PineWood = 2,
        Ar500Steel = 3,
        DirtBerm = 4
    }

    /// <summary>
    /// Attaches simplified game-surface penetration and ricochet parameters to any Unity Collider.
    /// </summary>
    [DisallowMultipleComponent]
    public class BallisticSurface : MonoBehaviour
    {
        public SurfacePreset Preset = SurfacePreset.Ar500Steel;
        public SurfaceSpec CustomSpec = SurfaceSpec.Ar500Steel;

        public SurfaceSpec GetSpec()
        {
            switch (Preset)
            {
                case SurfacePreset.Drywall: return SurfaceSpec.Drywall;
                case SurfacePreset.PineWood: return SurfaceSpec.PineWood;
                case SurfacePreset.Ar500Steel: return SurfaceSpec.Ar500Steel;
                case SurfacePreset.DirtBerm: return SurfaceSpec.DirtBerm;
                default: return CustomSpec;
            }
        }
    }
}
