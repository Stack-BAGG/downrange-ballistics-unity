# CLAUDE.md — Down Range Ballistics Unity Plugin Governance

- **Organization:** `Stack-BAGG` (`https://github.com/Stack-BAGG`)
- **Repository:** `downrange-ballistics-unity` (Public, MIT License, UPM name `com.stackbagg.downrange`)
- **Core Reference Repository:** `Stack-BAGG/downrange-ballistics-core`
- **Mission:** Deliver a zero-GC, cross-platform Unity Package Manager (UPM) plugin mirroring `downrange-ballistics-core` in pure C#, verified via EditMode tests against `downrange-ballistics-core`'s golden trajectory vectors, and cleanly exportable to macOS, Windows, Linux, mobile, and WebGL (`range.stackbagg.com`).

## Engineering Standards
- Keep `package.json` at repository root so developers install directly via Git URL.
- Keep `Runtime/Core/` pure double-precision value types with zero per-frame heap allocations and zero native binary dependencies so WebGL, Apple Silicon, Windows, Linux, iOS, and Android compile out of the box.
- Keep `Tests/Editor/golden-trajectories.json` synced to `downrange-ballistics-core/vectors/golden-trajectories.json` and assert `< 0.01%` parity across all 39 trajectory vectors.
- Frame all samples and documentation strictly for game development, physics education, and range safety simulation.
