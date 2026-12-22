using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StackBAGG.Downrange.Editor
{
    /// <summary>
    /// Imports downrange-ballistics-core JSON catalog files into Unity ScriptableObject assets.
    /// </summary>
    public class CatalogImporterWindow : EditorWindow
    {
        private string _coreDataFolder = "";
        private string _outputFolder = "Assets/DownRangeCatalog";
        private string _status = "Select the downrange-ballistics-core/data folder to import starter ammo, firearms, and modifications.";

        [MenuItem("Tools/StackBAGG Down Range/Import Core JSON Catalog")]
        public static void Open()
        {
            GetWindow<CatalogImporterWindow>("Down Range Importer");
        }

        private void OnGUI()
        {
            GUILayout.Label("Import downrange-ballistics-core Catalog", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUILayout.BeginHorizontal();
            _coreDataFolder = EditorGUILayout.TextField("Core data/ Path", _coreDataFolder);
            if (GUILayout.Button("Browse", GUILayout.Width(72)))
            {
                string picked = EditorUtility.OpenFolderPanel("Select downrange-ballistics-core/data", _coreDataFolder, "");
                if (!string.IsNullOrEmpty(picked)) _coreDataFolder = picked;
            }
            EditorGUILayout.EndHorizontal();

            _outputFolder = EditorGUILayout.TextField("Output Asset Folder", _outputFolder);
            EditorGUILayout.Space();

            if (GUILayout.Button("Import / Sync ScriptableObjects", GUILayout.Height(30)))
            {
                ImportAll();
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(_status, MessageType.Info);
        }

        private void ImportAll()
        {
            if (string.IsNullOrEmpty(_coreDataFolder) || !Directory.Exists(_coreDataFolder))
            {
                _status = "Please choose a valid downrange-ballistics-core/data directory.";
                return;
            }

            EnsureFolder(_outputFolder);
            string ammoDir = EnsureFolder(_outputFolder + "/Ammo");
            string fwDir = EnsureFolder(_outputFolder + "/Firearms");
            string modDir = EnsureFolder(_outputFolder + "/Mods");

            var ammoMap = new Dictionary<string, AmmoProfile>(StringComparer.OrdinalIgnoreCase);
            int ammoCount = 0, fwCount = 0, modCount = 0;

            string ammoPath = Path.Combine(_coreDataFolder, "ammo", "starter-loads.json");
            if (File.Exists(ammoPath))
            {
                AmmoCatalogJson cat = JsonUtility.FromJson<AmmoCatalogJson>(File.ReadAllText(ammoPath));
                if (cat?.loads != null)
                {
                    foreach (AmmoEntryJson e in cat.loads)
                    {
                        AmmoProfile asset = LoadOrCreate<AmmoProfile>($"{ammoDir}/{e.id}.asset");
                        asset.Id = e.id;
                        asset.DisplayName = e.name;
                        asset.Caliber = e.caliber;
                        asset.Provenance = e.provenance == "measured_range_test" ? Provenance.Measured : Provenance.Nominal;
                        asset.Spec = new AmmoSpec
                        {
                            DragModel = CatalogParsing.ParseDragModel(e.drag_model),
                            BcImperial = e.bc_imperial,
                            BulletWeightGr = e.bullet_weight_gr,
                            BulletDiameterIn = e.bullet_diameter_in,
                            MuzzleVelocityFps = e.muzzle_velocity_fps,
                            MvSdFps = e.mv_sd_fps,
                            TestBarrelIn = e.test_barrel_in,
                            VelocityPerInchFps = e.velocity_per_inch_fps,
                            PowderChargeGr = e.powder_charge_gr,
                            GasVelocityMps = e.gas_velocity_mps,
                            PelletCount = Mathf.Max(1, e.pellet_count),
                            AmmoDispersionMoa = e.ammo_dispersion_moa,
                            BasePatternMoa = e.base_pattern_moa
                        };
                        EditorUtility.SetDirty(asset);
                        ammoMap[e.id] = asset;
                        ammoCount++;
                    }
                }
            }

            string fwPath = Path.Combine(_coreDataFolder, "firearms", "starter-firearms.json");
            if (File.Exists(fwPath))
            {
                FirearmCatalogJson cat = JsonUtility.FromJson<FirearmCatalogJson>(File.ReadAllText(fwPath));
                if (cat?.firearms != null)
                {
                    foreach (FirearmEntryJson e in cat.firearms)
                    {
                        FirearmProfile asset = LoadOrCreate<FirearmProfile>($"{fwDir}/{e.id}.asset");
                        asset.Id = e.id;
                        asset.DisplayName = e.name;
                        asset.Category = e.category;
                        asset.ActionType = e.action_type;
                        asset.Provenance = e.provenance == "measured_range_test" ? Provenance.Measured : Provenance.Nominal;
                        asset.CompatibleCalibers = e.compatible_calibers;
                        asset.DefaultAmmo = e.default_ammo_id != null && ammoMap.TryGetValue(e.default_ammo_id, out AmmoProfile def) ? def : null;
                        asset.CyclicRateRpm = (float)e.cyclic_rate_rpm;
                        asset.MagazineCapacity = e.magazine_capacity;
                        asset.Spec = new FirearmSpec
                        {
                            BarrelLengthIn = e.barrel_length_in,
                            TwistRateIn = e.twist_rate_in,
                            MassKg = e.mass_kg,
                            SightHeightIn = e.sight_height_in,
                            BaseDispersionMoa = e.base_dispersion_moa
                        };
                        EditorUtility.SetDirty(asset);
                        fwCount++;
                    }
                }
            }

            string modPath = Path.Combine(_coreDataFolder, "mods", "starter-mods.json");
            if (File.Exists(modPath))
            {
                ModCatalogJson cat = JsonUtility.FromJson<ModCatalogJson>(File.ReadAllText(modPath));
                if (cat?.modifications != null)
                {
                    foreach (ModEntryJson e in cat.modifications)
                    {
                        ModificationProfile asset = LoadOrCreate<ModificationProfile>($"{modDir}/{e.id}.asset");
                        asset.Id = e.id;
                        asset.DisplayName = e.name;
                        asset.Slot = e.slot;
                        asset.Provenance = e.provenance == "measured_range_test" ? Provenance.Measured : Provenance.Nominal;
                        asset.Spec = new ModSpec
                        {
                            DeltaMassKg = e.delta_mass_kg,
                            OverrideBarrelLengthIn = e.override_barrel_length_in,
                            OverrideTwistRateIn = e.override_twist_rate_in > 0 ? e.override_twist_rate_in : -1.0,
                            OverrideSightHeightIn = e.override_sight_height_in > 0 ? e.override_sight_height_in : -1.0,
                            MuzzleVelocityDeltaFps = e.muzzle_velocity_delta_fps,
                            GasRecoilMultiplier = e.gas_recoil_multiplier > 0 ? e.gas_recoil_multiplier : 1.0,
                            DispersionMultiplier = e.dispersion_multiplier > 0 ? e.dispersion_multiplier : 1.0,
                            PatternSpreadMultiplier = e.pattern_spread_multiplier > 0 ? e.pattern_spread_multiplier : 1.0,
                            AudioTag = CatalogParsing.ParseAudioTag(e.audio_tag)
                        };
                        EditorUtility.SetDirty(asset);
                        modCount++;
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            _status = $"Imported {ammoCount} ammo loads, {fwCount} firearms, and {modCount} modifications into {_outputFolder}.";
        }

        private static T LoadOrCreate<T>(string assetPath) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null) return existing;
            T created = CreateInstance<T>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        private static string EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return path;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
            return path;
        }
    }
}
