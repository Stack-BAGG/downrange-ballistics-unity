using UnityEngine;

namespace StackBAGG.Downrange
{
    [CreateAssetMenu(menuName = "StackBAGG/Down Range/Environment", fileName = "BallisticEnvironment")]
    public class BallisticEnvironmentAsset : ScriptableObject
    {
        public string Id = "icao-sea-level";
        public string DisplayName = "ICAO Standard Sea Level (0 ft, 15 C)";
        public EnvironmentSpec Spec = EnvironmentSpec.SeaLevel;
    }
}
