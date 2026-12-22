using UnityEngine;

namespace StackBAGG.Downrange
{
    [CreateAssetMenu(menuName = "StackBAGG/Down Range/Modification Profile", fileName = "ModificationProfile")]
    public class ModificationProfile : ScriptableObject
    {
        public string Id = "muzzle-suppressor-rifle";
        public string DisplayName = "Rifle Sound Suppressor";
        public string Slot = "muzzle";
        public Provenance Provenance = Provenance.Nominal;
        public ModSpec Spec = ModSpec.Default;
    }
}
