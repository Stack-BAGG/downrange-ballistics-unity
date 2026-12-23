using System.Collections.Generic;
using UnityEngine;

namespace StackBAGG.Downrange.Samples
{
    /// <summary>
    /// Procedural WebGL-ready 3D ballistics range sandbox.
    /// Drop onto an empty GameObject in an empty scene and press Play (or export straight to WebGL).
    /// Zero external textures or heavy meshes; uses Unity primitives + LineRenderer trails.
    /// </summary>
    public class BallisticsRangeBootstrap : MonoBehaviour
    {
        private BallisticWorld _world;
        private FirearmEmitter _emitter;
        private Camera _cam;

        private readonly List<AmmoSpec> _loads = new List<AmmoSpec>();
        private readonly List<string> _loadNames = new List<string>();
        private readonly List<FirearmSpec> _firearms = new List<FirearmSpec>();
        private int _selectedIndex;
        private bool _highHotAir;
        private bool _crosswind;
        private bool _suppressor;
        private bool _slowMo;
        private float _pitchDeg = 0.25f;
        private float _yawDeg;

        private readonly Dictionary<int, LineRenderer> _trails = new Dictionary<int, LineRenderer>();
        private readonly List<Vector3> _pointBuf = new List<Vector3>(256);
        private readonly Dictionary<int, List<Vector3>> _trailPoints = new Dictionary<int, List<Vector3>>();
        private string _lastTelemetry = "Press Fire to launch a round downrange (25, 100, 300, 500 yd steel targets).";

        private void Start()
        {
            SetupCatalog();
            BuildProceduralRange();
            SetupSimulation();
            ApplySelection();
        }

        private void SetupCatalog()
        {
            AddPreset("9mm 115 gr FMJ (4 in pistol)",
                new FirearmSpec { BarrelLengthIn = 4.02, MassKg = 0.67, SightHeightIn = 0.65, BaseDispersionMoa = 0.95 },
                new AmmoSpec { DragModel = DragModel.G1, BcImperial = 0.12, BulletWeightGr = 115, BulletDiameterIn = 0.355, MuzzleVelocityFps = 1180, MvSdFps = 18, TestBarrelIn = 4.0, VelocityPerInchFps = 35, PowderChargeGr = 4.5, GasVelocityMps = 1220, PelletCount = 1, AmmoDispersionMoa = 0.70 });

            AddPreset(".223 Rem 55 gr FMJ (16 in carbine)",
                new FirearmSpec { BarrelLengthIn = 16.0, MassKg = 3.1, SightHeightIn = 2.6, BaseDispersionMoa = 0.48 },
                new AmmoSpec { DragModel = DragModel.G1, BcImperial = 0.269, BulletWeightGr = 55, BulletDiameterIn = 0.224, MuzzleVelocityFps = 3240, MvSdFps = 26, TestBarrelIn = 24.0, VelocityPerInchFps = 35, PowderChargeGr = 25.0, GasVelocityMps = 1430, PelletCount = 1, AmmoDispersionMoa = 0.42 });

            AddPreset(".308 Win 150 gr FMJ (22 in bolt)",
                new FirearmSpec { BarrelLengthIn = 22.0, MassKg = 2.86, SightHeightIn = 1.75, BaseDispersionMoa = 0.32 },
                new AmmoSpec { DragModel = DragModel.G1, BcImperial = 0.408, BulletWeightGr = 150, BulletDiameterIn = 0.308, MuzzleVelocityFps = 2820, MvSdFps = 22, TestBarrelIn = 24.0, VelocityPerInchFps = 28, PowderChargeGr = 44.0, GasVelocityMps = 1430, PelletCount = 1, AmmoDispersionMoa = 0.36 });

            AddPreset("6.5 Creedmoor 140 gr Match (22 in bolt)",
                new FirearmSpec { BarrelLengthIn = 22.0, MassKg = 3.4, SightHeightIn = 1.8, BaseDispersionMoa = 0.22 },
                new AmmoSpec { DragModel = DragModel.G1, BcImperial = 0.578, BulletWeightGr = 140, BulletDiameterIn = 0.264, MuzzleVelocityFps = 2675, MvSdFps = 12, TestBarrelIn = 24.0, VelocityPerInchFps = 25, PowderChargeGr = 41.5, GasVelocityMps = 1430, PelletCount = 1, AmmoDispersionMoa = 0.16 });

            AddPreset("12 ga 00 Buckshot (8 pellets, 20 in)",
                new FirearmSpec { BarrelLengthIn = 20.0, MassKg = 3.29, SightHeightIn = 0.75, BaseDispersionMoa = 0.90 },
                new AmmoSpec { DragModel = DragModel.GS, BcImperial = 0.0717401286, BulletWeightGr = 54.7, BulletDiameterIn = 0.33, MuzzleVelocityFps = 1325, MvSdFps = 25, TestBarrelIn = 28.0, VelocityPerInchFps = 10, PowderChargeGr = 28.0, GasVelocityMps = 1220, PelletCount = 8, AmmoDispersionMoa = 0.75, BasePatternMoa = 30.0 });
        }

        private void AddPreset(string label, FirearmSpec fw, AmmoSpec am)
        {
            _loadNames.Add(label);
            _firearms.Add(fw);
            _loads.Add(am);
        }

        private void BuildProceduralRange()
        {
            // Ground range floor (600 m long)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "RangeFloor";
            ground.transform.position = new Vector3(0f, -0.5f, 280f);
            ground.transform.localScale = new Vector3(80f, 1f, 620f);
            ground.AddComponent<BallisticSurface>().Preset = SurfacePreset.DirtBerm;

            // Safe backstop berm at 550 yd (~503 m)
            GameObject berm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            berm.name = "BackstopBerm";
            berm.transform.position = new Vector3(0f, 10f, 520f);
            berm.transform.localScale = new Vector3(80f, 20f, 16f);
            berm.AddComponent<BallisticSurface>().Preset = SurfacePreset.DirtBerm;

            // Steel gongs at 25, 100, 300, and 500 yards
            int[] yards = { 25, 100, 300, 500 };
            for (int i = 0; i < yards.Length; i++)
            {
                float z = yards[i] * (float)BallisticMath.MetersPerYard;
                float x = (i - 1.5f) * 3.5f;
                GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = $"AR500_{yards[i]}yd";
                plate.transform.position = new Vector3(x, 1.524f, z);
                plate.transform.localScale = new Vector3(0.46f, 0.46f, 0.05f);
                plate.AddComponent<BallisticSurface>().Preset = SurfacePreset.Ar500Steel;
            }

            if (Camera.main == null)
            {
                GameObject camGo = new GameObject("RangeCamera");
                _cam = camGo.AddComponent<Camera>();
            }
            else
            {
                _cam = Camera.main;
            }
            _cam.transform.position = new Vector3(0f, 1.75f, -2.5f);
            _cam.transform.rotation = Quaternion.identity;
            _cam.farClipPlane = 2500f;
        }

        private void SetupSimulation()
        {
            _world = gameObject.AddComponent<BallisticWorld>();
            _world.OnProjectileSegment += HandleSegment;
            _world.OnProjectileImpact += HandleImpact;

            GameObject emitterGo = new GameObject("MuzzleEmitter");
            emitterGo.transform.position = new Vector3(0f, 1.524f, 0f); // 5 ft muzzle height
            _emitter = emitterGo.AddComponent<FirearmEmitter>();
            _emitter.World = _world;
            _emitter.Firearm = ScriptableObject.CreateInstance<FirearmProfile>();
            _emitter.Ammo = ScriptableObject.CreateInstance<AmmoProfile>();
        }

        private void ApplySelection()
        {
            _emitter.Firearm.Spec = _firearms[_selectedIndex];
            _emitter.Ammo.Spec = _loads[_selectedIndex];

            if (_suppressor)
            {
                ModificationProfile sup = ScriptableObject.CreateInstance<ModificationProfile>();
                sup.Spec = ModSpec.Default;
                sup.Spec.DeltaMassKg = 0.4;
                sup.Spec.MuzzleVelocityDeltaFps = 20.0;
                sup.Spec.GasRecoilMultiplier = 0.72;
                sup.Spec.AudioTag = AudioTag.Suppressed;
                _emitter.Modifications = new[] { sup };
            }
            else
            {
                _emitter.Modifications = null;
            }

            _world.RuntimeEnvironment = new EnvironmentSpec
            {
                ElevationM = _highHotAir ? 5000.0 * BallisticMath.MetersPerFoot : 0.0,
                GroundTempC = _highHotAir ? 30.0 : 15.0,
                WindMps = _crosswind ? new BallisticVec3(6.7056, 0.0, 0.0) : BallisticVec3.Zero
            };
            _emitter.transform.rotation = Quaternion.Euler(-_pitchDeg, _yawDeg, 0f);
            Time.timeScale = _slowMo ? 0.15f : 1f;
        }

        private void HandleSegment(int id, Vector3 from, Vector3 to)
        {
            if (!_trails.TryGetValue(id, out LineRenderer lr))
            {
                GameObject go = new GameObject($"Trail_{id}");
                lr = go.AddComponent<LineRenderer>();
                lr.startWidth = 0.04f;
                lr.endWidth = 0.02f;
                lr.material = new Material(Shader.Find("Sprites/Default"));
                lr.startColor = new Color(0.82f, 0.67f, 0.32f, 1f);
                lr.endColor = new Color(0.96f, 0.95f, 0.92f, 0.6f);
                _trails[id] = lr;
                _trailPoints[id] = new List<Vector3> { from };
            }

            List<Vector3> pts = _trailPoints[id];
            pts.Add(to);
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
        }

        private void HandleImpact(ProjectileImpactEvent evt)
        {
            double distYd = evt.Point.z / BallisticMath.MetersPerYard;
            double fps = evt.StateAtImpact.SpeedMps / BallisticMath.MetersPerFoot;
            _lastTelemetry =
                $"Hit {evt.Collider.name} at {distYd:F1} yd | TOF {evt.StateAtImpact.TimeS:F2} s | " +
                $"{fps:F0} fps | {evt.Impact.ImpactEnergyJ:F0} J | {evt.Impact.Outcome}";
        }

        private void ClearTrails()
        {
            _world.ClearAll();
            foreach (LineRenderer lr in _trails.Values)
            {
                if (lr != null) Destroy(lr.gameObject);
            }
            _trails.Clear();
            _trailPoints.Clear();
            _pointBuf.Clear();
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(14, 14, 370, 340), GUI.skin.box);
            GUILayout.Label("StackBAGG Down Range — 3D Physics Sandbox");
            GUILayout.Label($"Load: {_loadNames[_selectedIndex]}");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("< Prev Load")) { _selectedIndex = (_selectedIndex + _loads.Count - 1) % _loads.Count; ApplySelection(); }
            if (GUILayout.Button("Next Load >")) { _selectedIndex = (_selectedIndex + 1) % _loads.Count; ApplySelection(); }
            GUILayout.EndHorizontal();

            GUILayout.Label($"Elevation: {_pitchDeg:F2} deg | Yaw: {_yawDeg:F2} deg");
            float newPitch = GUILayout.HorizontalSlider(_pitchDeg, -1f, 15f);
            float newYaw = GUILayout.HorizontalSlider(_yawDeg, -10f, 10f);
            if (!Mathf.Approximately(newPitch, _pitchDeg) || !Mathf.Approximately(newYaw, _yawDeg))
            {
                _pitchDeg = newPitch;
                _yawDeg = newYaw;
                ApplySelection();
            }

            bool nextHot = GUILayout.Toggle(_highHotAir, "High & hot air (5,000 ft, 86 F)");
            bool nextWind = GUILayout.Toggle(_crosswind, "15 mph crosswind (+X)");
            bool nextSup = GUILayout.Toggle(_suppressor, "Attach suppressor (+mass, -recoil)");
            bool nextSlow = GUILayout.Toggle(_slowMo, "Slow-motion bullet time (0.15x)");
            if (nextHot != _highHotAir || nextWind != _crosswind || nextSup != _suppressor || nextSlow != _slowMo)
            {
                _highHotAir = nextHot;
                _crosswind = nextWind;
                _suppressor = nextSup;
                _slowMo = nextSlow;
                ApplySelection();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("FIRE", GUILayout.Height(32)))
            {
                ShotFiredEvent shot = _emitter.Fire(true);
                _lastTelemetry =
                    $"Fired {shot.ResolvedShot.MuzzleVelocityMps / BallisticMath.MetersPerFoot:F0} fps | " +
                    $"Recoil {shot.ResolvedShot.Recoil.ImpulseNs:F2} N*s ({shot.ResolvedShot.Recoil.EnergyJ:F1} J) | " +
                    $"Audio: {shot.ResolvedShot.AudioTag}";
            }
            if (GUILayout.Button("Clear Trails", GUILayout.Height(32)))
            {
                ClearTrails();
            }
            GUILayout.EndHorizontal();

            GUILayout.Label(_lastTelemetry);
            GUILayout.EndArea();
        }
    }
}
