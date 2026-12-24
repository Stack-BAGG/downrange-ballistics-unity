# Down Range Ballistics for Unity (`com.stackbagg.downrange`)

Open-source 3D ballistics simulation plugin for **Unity 2022.3 LTS and Unity 6** — pure zero-GC C# structs mathematically locked (`< 0.01%`) to [`Stack-BAGG/downrange-ballistics-core`](https://github.com/Stack-BAGG/downrange-ballistics-core).

Because it ships with **zero precompiled native binaries**, it builds cleanly out of the box for **macOS (Apple Silicon & Intel), Windows, Linux, iOS, Android, and WebGL**.

> **Game development & physics education only.** Never use this package as a real-world aiming or fire-control tool.

---

## Install via Unity Package Manager (Git URL)

1. Open your Unity project (`2022.3+` or Unity `6`).
2. Open **Window → Package Manager**.
3. Click **`+` → Add package from git URL…**
4. Paste:
   ```text
   https://github.com/Stack-BAGG/downrange-ballistics-unity.git
   ```

## Features

- **3D RK4 Point-Mass Ballistics (`BallisticMath`):** Exact `G1`, `G7`, and `GS` (smooth sphere) Mach-indexed drag curves, ICAO elevation/temperature/pressure atmosphere, and 3D wind drift.
- **Composable Profiles (`ScriptableObject`):** Stack `FirearmProfile` + `ModificationProfile[]` (barrel swaps, suppressors, muzzle brakes, optics, shotgun chokes) + `AmmoProfile` + optional measured range overrides.
- **Mechanical Dispersion & Velocity SD:** Deterministic seeded 2D Gaussian dispersion ($\sigma_x, \sigma_y$ in MOA), chronograph velocity SD sampling, and multi-pellet shotgun cone spread.
- **Free Recoil Impulse & Energy:** Exposes physically grounded recoil impulse (`N·s`), velocity (`m/s`), and energy (`J`) on every shot for camera kick and procedural weapon animation.
- **Zero-GC Pooled Simulation (`BallisticWorld`):** Swept `Physics.Raycast` segments prevent fast rifle rounds from tunneling through thin walls, with `OnProjectileImpact` and `OnTransonicCrossing` events plus simplified `BallisticSurface` penetration & ricochet.
- **Editor Tooling:**
  - *Tools → StackBAGG Down Range → Import Core JSON Catalog* converts `downrange-ballistics-core/data/*.json` into Unity `ScriptableObject` assets in one click.
  - Scene-view trajectory gizmo (`FirearmEmitterGizmo`) draws predicted 3D bullet arcs right from the muzzle.
- **WebGL-Ready Demo Sample (`Samples~/01-BallisticsRange`):** Import from Package Manager and drop `BallisticsRangeBootstrap` into an empty scene to launch a 25–500 yd ballistics range with trails, slow-motion bullet time, and live telemetry.
- **Complete Unity Developer & Parameter Guide:** See [`docs/unity-developer-guide.md`](docs/unity-developer-guide.md) for every Inspector/struct parameter, 1-axis $\sigma$ MOA dispersion notes, `BallisticWorld` events, Poncelet `BallisticSurface` tuning, and WebGL/mobile best practices.

## Running EditMode Tests

Open **Window → General → Test Runner → EditMode** and run `StackBAGG.Downrange.Editor.Tests` — verifies all **39 golden vectors** (13 real-world loads × sea level, 5,000 ft / 30 °C, and 15 mph crosswind) against `downrange-ballistics-core` C++17 output within `0.01%`.

## License

MIT — see [`LICENSE.md`](LICENSE.md).
