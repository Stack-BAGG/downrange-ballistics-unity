# Unity Developer & Parameter Guide (`com.stackbagg.downrange` v0.2)

`com.stackbagg.downrange` is a pure-C#, zero-GC 3D ballistics package for **Unity 2022.3 LTS and Unity 6**, mathematically locked (`< 0.01%`) across all 39 golden trajectory vectors to [`Stack-BAGG/downrange-ballistics-core`](https://github.com/Stack-BAGG/downrange-ballistics-core).

> **Game development & physics education only.** Never use this package as a real-world aiming, doping, or fire-control tool, and never treat `BallisticSurface` barriers as real-world ballistic cover ratings.

---

## 1. Core Components & Architecture

Every shot in Unity flows through four zero-allocation runtime layers (`namespace StackBAGG.Downrange`):

1. **ScriptableObject Profiles** (`FirearmProfile`, `AmmoProfile`, `ModificationProfile`, `BallisticEnvironmentAsset`):
   - Inspector-editable assets holding plain C# value structs (`FirearmSpec`, `AmmoSpec`, `ModSpec`, `EnvironmentSpec`).
   - One-click import from JSON: **Tools → StackBAGG Down Range → Import Core JSON Catalog**.
2. **FirearmEmitter** (`MonoBehaviour`):
   - Combines `FirearmProfile` + `ModificationProfile[]` + `AmmoProfile` (+ optional `MeasuredOverride`) via `ResolveCurrentShot()` into an `EffectiveShot`.
   - `Fire(bool applyDispersion = true)` samples muzzle velocity SD & 2D Gaussian bore dispersion, spawns `1..N` projectiles/pellets into `BallisticWorld`, and returns a `ShotFiredEvent` containing physical free-recoil impulse (`N·s`), velocity (`m/s`), and energy (`J`).
3. **BallisticWorld** (`MonoBehaviour`):
   - Preallocated struct pool (`MaxActiveProjectiles`, default `512`) stepping active projectiles in `FixedUpdate` via sub-stepped 4th-order Runge-Kutta (`SubStepsPerFixedUpdate`, default `2`).
   - Performs swept `Physics.Raycast` collision checks between RK4 sub-steps so `3,200+ fps` rifle rounds never tunnel through thin walls.
4. **BallisticSurface** (`MonoBehaviour`):
   - Attach to any Unity `Collider` (`BoxCollider`, `MeshCollider`, etc.) to configure illustrative material perforation & ricochet (`SurfacePreset` or custom `SurfaceSpec` with Poncelet-inspired velocity-squared drag `DragJPerCm2Mps2`).

---

## 2. Inspector & Struct Parameters

### 2.1 `FirearmSpec` (`FirearmProfile.Spec`)

| Field | Unit | Typical | Role |
| :--- | :--- | :--- | :--- |
| `BarrelLengthIn` | inches | `4.0–28.0` | Scales muzzle velocity relative to `AmmoSpec.TestBarrelIn`. |
| `TwistRateIn` | in/turn | `0` or `7–18.75` | Rifling twist (`0` for smoothbore shotguns). Stored as metadata; not yet used in flight physics. |
| `MassKg` | kg | `0.65–4.5` | Unloaded host firearm mass for free-recoil calculation (clamped `≥ 0.15 kg` after mods). |
| `SightHeightIn` | inches | `0.55–2.9` | Resolved onto `EffectiveShot.EffectiveSightHeightM` for downstream sightline solvers; not yet applied by `FirearmEmitter`. |
| `BaseDispersionMoa` | **1-axis σ MOA** | `0.22–0.95` | Platform 1-axis angular standard deviation (σ); combines in quadrature with `AmmoDispersionMoa`. |

### 2.2 `AmmoSpec` (`AmmoProfile.Spec`)

| Field | Unit | Typical | Role |
| :--- | :--- | :--- | :--- |
| `DragModel` | `G1`, `G7`, `GS` | `G1` | `G1` (flat-base/FMJ), `G7` (boat-tail match — lower drag overall), `GS` (smooth sphere pellets). |
| `BcImperial` | lb/in² | `0.02–0.75` | Ballistic coefficient relative to `DragModel`. |
| `BulletWeightGr` | grains | `1.25–437.5` | Single-projectile or single-pellet mass. |
| `BulletDiameterIn` | inches | `0.095–0.729` | Caliber diameter (sets frontal area for barrier impacts). |
| `MuzzleVelocityFps` | ft/s | `850–3250` | Reference muzzle velocity from `TestBarrelIn`. |
| `MvSdFps` | ft/s | `10–28` | Shot-to-shot muzzle velocity standard deviation (`σ_v`). |
| `TestBarrelIn` | inches | `4.0–30.0` | Reference barrel length for `MuzzleVelocityFps`. |
| `VelocityPerInchFps` | fps / in | `8–55` | Linear barrel-length velocity slope. |
| `PowderChargeGr` | grains | `1.5–45` | Propellant charge mass for gas-jet recoil impulse. |
| `GasVelocityMps` | m/s | `1220–1430` | Propellant gas exit speed (`1220` pistol/shotgun, `1430` rifle). |
| `PelletCount` | count | `1`, `8`, `350` | Projectiles spawned per shot (`1` for bullets/slugs). |
| `AmmoDispersionMoa` | **1-axis σ MOA** | `0.16–1.05` | Cartridge 1-axis angular standard deviation (σ). |
| `BasePatternMoa` | MOA | `0` or `30–42` | Multi-pellet shotgun cone parameter. Code samples pellets with 1-axis `σ_pellet = BasePatternMoa × PatternSpreadMultiplier / 2`, so ~95% fall within a full pattern diameter of `≈ 2.45 × BasePatternMoa × PatternSpreadMultiplier`. |

> **Important Unit Note (1-Axis σ MOA):** `BaseDispersionMoa` and `AmmoDispersionMoa` are **1-axis standard deviations (σ)**, not 5-shot Extreme Spreads. An isotropic 2D Gaussian group with `σ_eff = √(σ_gun² + σ_ammo²)` produces an expected **5-shot Extreme Spread of ≈ 3.06 × σ_eff** (`3-shot ≈ 2.41`, `10-shot ≈ 3.81`, `20-shot ≈ 4.45`, and Mean Radius `≈ 1.253 × σ_eff`). Divide a typical 5-shot group MOA by `~3.06` to estimate `σ_eff`.

### 2.3 `ModSpec` (`ModificationProfile.Spec`)

- **`DeltaMassKg`**: Added to firearm mass (total clamped `≥ 0.15 kg`; e.g., `+0.42 kg` rifle suppressor, `+0.62 kg` LPVO optic).
- **`OverrideBarrelLengthIn` / `OverrideSightHeightIn` / `OverrideTwistRateIn`**: Positive values override host firearm specs (`>= 0` for sight height and twist rate).
- **`MuzzleVelocityDeltaFps`**: Additive muzzle velocity shift (e.g., `+20 fps` suppressor freebore boost).
- **`GasRecoilMultiplier`**: Multiplies propellant gas recoil (`~0.55–0.65` muzzle brake, `~0.72` suppressor; combined product clamped to `[0.1, 1.5]`; default `1.0`).
- **`DispersionMultiplier` / `PatternSpreadMultiplier`**: Scales rifle `σ_eff` (unclamped when `> 0`) or shotgun choke pattern (`0.58` for Full Choke; default `1.0`).
- **`AudioTag`**: When multiple mods are stacked, the **last non-`Standard` mod** in the array sets `EffectiveShot.AudioTag` (`Suppressed` or `Braked`).

### 2.4 `MeasuredOverride` (`FirearmEmitter.MeasuredData`)

When `Enabled = true`, each positive field (`MeanMvFps`, `MvSdFps`, `HorizontalSigmaMoa`, `VerticalSigmaMoa`) overrides its resolved nominal value **independently** (so setting chronograph velocity alone preserves nominal dispersion rather than zeroing spread) and sets `EffectiveShot.Provenance = Provenance.Measured` whenever any field applies.

### 2.5 `EnvironmentSpec` (`BallisticWorld.RuntimeEnvironment` / `BallisticEnvironmentAsset`)

- **`ElevationM`**: Ground altitude above mean sea level in meters (`5,000 ft = 1524 m`).
- **`GroundTempC`**: Ambient ground temperature in °C (`15 °C` ICAO standard).
- **`PressurePaOverride`**: Station pressure in Pascals (`0` uses automatic ICAO barometric pressure at `ElevationM`).
- **`WindMps`**: 3D world-space wind vector in `m/s` (`1 mph = 0.44704 m/s`).

### 2.6 `SurfaceSpec` (`BallisticSurface.CustomSpec`)

- **`HardnessJPerCm2`** (`H`) & **`DragJPerCm2Mps2`** (`k_v`): Simplified **Poncelet-inspired** perforation energy `E_req = (H + k_v × v²) × A_bullet × (t_eff / 5 cm)` for illustrative game-scene demos. Built-in presets: `Drywall` (`H = 40`), `PineWood` (`H = 85`, `k_v = 0.0019`, `RicochetMaxGrazingDeg = 5°`), `DirtBerm` (`H = 4000`), and `Ar500Steel` (`H = 6000`).
- **`ThicknessCm`**: Slab thickness in cm (scaled automatically by `1 / max(0.25, sin(θ_g))` on oblique hits; keep thin `4 cm` Unity `BoxCollider` geometry if needed while setting `ThicknessCm = 10.0` in `SurfaceSpec` so `BallisticWorld`'s `6 cm` penetration exit nudge clears the collider cleanly in a single impact).
- **`RicochetMaxGrazingDeg`** & **`RicochetSpeedRetention`**: Ricochet triggers whenever `grazing_angle_deg <= RicochetMaxGrazingDeg` and `RicochetSpeedRetention > 0` (no hardness gate; set either to `0` to disable ricochet, as on `Drywall`).
- **`ExitScatterDeg`**: Post-perforation Gaussian angular deflection scale; code applies 1-axis `σ_exit = 0.5 × ExitScatterDeg`.

---

## 3. `BallisticWorld` Events & Quick C# Recipe

| Event | Signature | When Fired |
| :--- | :--- | :--- |
| `OnProjectileSegment` | `Action<int, Vector3, Vector3>` | Every RK4 sub-step `(id, fromPos, toPos)` — ideal for `LineRenderer` trails or bullet meshes. |
| `OnTransonicCrossing` | `Action<int, Vector3, ProjectileState>` | Once when a supersonic projectile drops below local `Mach 1.0`. |
| `OnProjectileImpact` | `Action<ProjectileImpactEvent>` | On collider hit (`Stopped`, `Penetrated`, or `Ricocheted`), carrying `ImpactEnergyJ`, `RemainingEnergyJ`, `Point`, `Normal`, and `Collider`. |
| `OnProjectileExpired` | `Action<int, ProjectileState>` | When an airborne projectile exceeds `MaxFlightTimeSeconds` (default `60 s`) without hitting a collider. |

```csharp
using UnityEngine;
using StackBAGG.Downrange;

public class SimpleRangeShooter : MonoBehaviour
{
    public BallisticWorld World;
    public FirearmEmitter Emitter;

    private void OnEnable()
    {
        World.OnProjectileImpact += HandleImpact;
        World.OnProjectileExpired += HandleExpired;
    }

    private void OnDisable()
    {
        World.OnProjectileImpact -= HandleImpact;
        World.OnProjectileExpired -= HandleExpired;
    }

    public void FireOnce()
    {
        ShotFiredEvent shot = Emitter.Fire(applyDispersion: true);
        Debug.Log($"Fired at {shot.ResolvedShot.MuzzleVelocityMps * 3.28084:F0} fps | " +
                  $"Free recoil: {shot.Recoil.ImpulseNs:F2} N·s ({shot.Recoil.EnergyJ:F1} J) | " +
                  $"Audio: {shot.ResolvedShot.AudioTag}");
    }

    private void HandleImpact(ProjectileImpactEvent evt)
    {
        Debug.Log($"Hit {evt.Collider.name} at {evt.Point} | " +
                  $"Outcome={evt.Impact.Outcome} | ImpactE={evt.Impact.ImpactEnergyJ:F0} J");
    }

    private void HandleExpired(int id, ProjectileState st)
    {
        Debug.Log($"Projectile {id} timed out at t={st.TimeS:F1}s");
    }
}
```

---

## 4. WebGL & Mobile Production Tips

- **Prevent Collider Stripping in IL2CPP / WebGL:** If you spawn `BoxCollider` or `BallisticSurface` procedurally at runtime, retain `UnityEngine.PhysicsModule` types in `Assets/link.xml` (or keep an inactive reference `BoxCollider` in the baked scene).
- **Avoid Native `ScriptableObject` Leaks:** Preallocate `ModificationProfile` instances once during initialization and swap array references rather than calling `ScriptableObject.CreateInstance` per UI slider input.
- **iOS Safari WebGL 2 Compatibility:** Build Unity 6 WebGL with `PlayerSettings.WebGL.emscriptenArgs = "-sJSPI=0 -sASYNCIFY=0"` so touch callbacks never trigger WebKit `SuspendError`.
