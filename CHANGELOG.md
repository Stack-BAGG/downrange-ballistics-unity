# Changelog

## [0.1.0] - 2026-12-22
### Added
- Root Unity Package Manager (`com.stackbagg.downrange`) compatible with Unity 2022.3 LTS and Unity 6.
- Pure double-precision C# 3D RK4 solver (`BallisticMath`, `DragTables`, `BallisticTypes`) mirroring `downrange-ballistics-core` v0.1 (`< 0.01%` parity across all 39 golden trajectory vectors).
- Composable `ScriptableObject` profiles (`AmmoProfile`, `FirearmProfile`, `ModificationProfile`, `BallisticEnvironmentAsset`) plus `BallisticSurface` collider component.
- Zero-GC pooled `BallisticWorld` manager with swept `Physics.Raycast` collision detection, penetration/ricochet handling, and transonic crossing events.
- `FirearmEmitter` component with barrel-length velocity scaling, stackable mods, Gaussian mechanical dispersion, shotgun pellet spread, recoil impulse events, and Scene-view trajectory gizmo (`FirearmEmitterGizmo`).
- Editor importer window (*Tools → StackBAGG Down Range → Import Core JSON Catalog*) to sync profiles directly from `downrange-ballistics-core`.
- `Samples~/01-BallisticsRange`: WebGL-ready procedural 3D shooting range sandbox (25–500 yd targets, backstop berm, bullet trails, slow-motion toggle, live telemetry HUD).
