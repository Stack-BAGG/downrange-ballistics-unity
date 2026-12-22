# Spec: `downrange-ballistics-unity` v0.1 (`com.stackbagg.downrange`)

**Status**: v0.1 APPROVED 2026-12-22
**Repository**: `Stack-BAGG/downrange-ballistics-unity` (Public, MIT License)
**Reference Core**: `Stack-BAGG/downrange-ballistics-core` v0.1

## 1. Goals
1. Ship a valid root Unity Package Manager (UPM) package (`com.stackbagg.downrange`) installable directly by Git URL on Unity `2022.3 LTS` and Unity `6` (tested locally on Unity `6000.7.1f1`).
2. Mirror `downrange-ballistics-core`'s C++17 physics kernel in pure zero-GC double-precision C# structs so macOS, Windows, Linux, iOS, Android, and **WebGL** work without native binary cross-compilation.
3. Verify `< 0.01%` parity against all 39 golden trajectory vectors from `downrange-ballistics-core` via Unity EditMode tests.
4. Provide composable `ScriptableObject` assets, a 1-click Core JSON Catalog Importer window, pooled swept-raycast `BallisticWorld`, `FirearmEmitter`, Scene-view trajectory gizmo, and a procedural WebGL-ready `01-BallisticsRange` sample.

## 2. Coordinate Mapping (Core -> Unity)
- Unity uses left-handed Y-up coordinates (`+Y` up, `+Z` forward, `+X` right).
- Gravity acts along `-Y` (`(0, -9.80665, 0)`), and all drag/wind math is purely vector-isotropic (`v_rel = v - w`), so `BallisticMath` operates identically in any Y-up 3D basis (`X`, `Y`, `Z` in meters).
- Dispersion tangent basis computes `right = normalize(cross(up_ref, forward))` / `up = cross(forward, right)` symmetrically around any aim unit vector.

## 3. Acceptance Criteria
1. Package compiles cleanly under Unity `6000.7.1f1` with zero compiler errors or warnings via Unity CLI.
2. All EditMode tests (`DownrangePhysicsTests`) pass 100%, including all 39 golden trajectory vectors within `0.01%` of `downrange-ballistics-core`.
3. `Samples~/01-BallisticsRange` compiles cleanly and uses zero external textures/meshes so WebGL builds remain lean (`< 15 MB` compressed).
