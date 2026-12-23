using UnityEngine;

namespace StackBAGG.Downrange
{
    [CreateAssetMenu(menuName = "StackBAGG/Down Range/Firearm Profile", fileName = "FirearmProfile")]
    public class FirearmProfile : ScriptableObject
    {
        public string Id = "pistol-compact-9mm";
        public string DisplayName = "Compact Duty Pistol (9mm, 4.02 in)";
        public string Category = "pistol";
        public string ActionType = "semi_auto";
        public Provenance Provenance = Provenance.Nominal;
        public string[] CompatibleCalibers = { "9mm Luger" };
        public AmmoProfile DefaultAmmo;
        public float CyclicRateRpm = 300f;
        public int MagazineCapacity = 15;

        public FirearmSpec Spec = new FirearmSpec
        {
            BarrelLengthIn = 4.02,
            TwistRateIn = 9.84,
            MassKg = 0.67,
            SightHeightIn = 0.65,
            BaseDispersionMoa = 0.95
        };
    }
}
