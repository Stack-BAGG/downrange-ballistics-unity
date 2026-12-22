using System;

namespace StackBAGG.Downrange
{
    [Serializable]
    public class AmmoCatalogJson
    {
        public string schema_version;
        public AmmoEntryJson[] loads;
    }

    [Serializable]
    public class AmmoEntryJson
    {
        public string id;
        public string name;
        public string short_name;
        public string caliber;
        public string reference_product;
        public string provenance;
        public string drag_model;
        public double bc_imperial;
        public double bullet_weight_gr;
        public double bullet_diameter_in;
        public double muzzle_velocity_fps;
        public double mv_sd_fps;
        public double test_barrel_in;
        public double velocity_per_inch_fps;
        public double powder_charge_gr;
        public double gas_velocity_mps;
        public int pellet_count;
        public double ammo_dispersion_moa;
        public double base_pattern_moa;
    }

    [Serializable]
    public class FirearmCatalogJson
    {
        public string schema_version;
        public FirearmEntryJson[] firearms;
    }

    [Serializable]
    public class FirearmEntryJson
    {
        public string id;
        public string name;
        public string category;
        public string action_type;
        public string provenance;
        public string[] compatible_calibers;
        public string default_ammo_id;
        public double barrel_length_in;
        public double twist_rate_in;
        public double mass_kg;
        public double sight_height_in;
        public double cyclic_rate_rpm;
        public int magazine_capacity;
        public double base_dispersion_moa;
        public string notes;
    }

    [Serializable]
    public class ModCatalogJson
    {
        public string schema_version;
        public ModEntryJson[] modifications;
    }

    [Serializable]
    public class ModEntryJson
    {
        public string id;
        public string name;
        public string slot;
        public string provenance;
        public double delta_mass_kg;
        public double override_barrel_length_in;
        public double override_twist_rate_in;
        public double override_sight_height_in;
        public double muzzle_velocity_delta_fps;
        public double gas_recoil_multiplier;
        public double dispersion_multiplier;
        public double pattern_spread_multiplier;
        public string audio_tag;
        public string notes;
    }

    [Serializable]
    public class GoldenVectorsJson
    {
        public string schema_version;
        public string generator;
        public GoldenVectorEntry[] vectors;
    }

    [Serializable]
    public class GoldenVectorEntry
    {
        public string ammo_id;
        public string environment_id;
        public string drag_model;
        public double bc_imperial;
        public double muzzle_fps;
        public double angle_deg;
        public double distance_yd;
        public double lateral_drift_yd;
        public double time_s;
        public double apex_ft;
        public double landing_fps;
    }

    public static class CatalogParsing
    {
        public static DragModel ParseDragModel(string s)
        {
            if (string.Equals(s, "G7", StringComparison.OrdinalIgnoreCase)) return DragModel.G7;
            if (string.Equals(s, "GS", StringComparison.OrdinalIgnoreCase)) return DragModel.GS;
            return DragModel.G1;
        }

        public static AudioTag ParseAudioTag(string s)
        {
            if (string.Equals(s, "suppressed", StringComparison.OrdinalIgnoreCase)) return AudioTag.Suppressed;
            if (string.Equals(s, "braked", StringComparison.OrdinalIgnoreCase)) return AudioTag.Braked;
            return AudioTag.Standard;
        }
    }
}
