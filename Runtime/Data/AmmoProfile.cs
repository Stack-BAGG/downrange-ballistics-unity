using UnityEngine;

namespace StackBAGG.Downrange
{
    [CreateAssetMenu(menuName = "StackBAGG/Down Range/Ammo Profile", fileName = "AmmoProfile")]
    public class AmmoProfile : ScriptableObject
    {
        public string Id = "9mm-115-fmj";
        public string DisplayName = "9mm Luger 115 gr FMJ";
        public string Caliber = "9mm Luger";
        public Provenance Provenance = Provenance.Nominal;

        public AmmoSpec Spec = new AmmoSpec
        {
            DragModel = DragModel.G1,
            BcImperial = 0.12,
            BulletWeightGr = 115.0,
            BulletDiameterIn = 0.355,
            MuzzleVelocityFps = 1180.0,
            MvSdFps = 18.0,
            TestBarrelIn = 4.0,
            VelocityPerInchFps = 35.0,
            PowderChargeGr = 4.5,
            GasVelocityMps = 1220.0,
            PelletCount = 1,
            AmmoDispersionMoa = 0.70,
            BasePatternMoa = 0.0
        };
    }
}
