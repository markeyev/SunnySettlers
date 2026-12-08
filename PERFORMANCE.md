# Sunny Settlers Performance Log

Automated benchmark runs via `PerformanceBudgetTests.MidGamePopulation_FrameTimeAndGcBudget` (`unity test ... --mode playmode --filter MidGamePopulation_FrameTimeAndGcBudget --format json`) on seed `1337` (`8` buildings, `80` units: `40` Blue + `40` Red).

> **Note on test environment**: Automated CI/CLI tests run in Unity Editor batchmode (`-nographics`) on Windows 11 (`Intel Core i7-8700 @ 3.20 GHz`, `NVIDIA GeForce GTX 1080 Ti`), so `FrameTime` and `GC.Alloc/frame` reflect main-thread CPU simulation/UI and managed allocations without GPU swapchain presentation. On interactive Windows builds, press **`F3`** to toggle the runtime `FrameStatsOverlay` (FPS, CPU ms, GPU ms).

## Benchmark History

| Phase | Description | Buildings / Units | Unity `FrameTime` Median (ms) | Loop Median / Mean / P95 (ms) | `GC.Alloc/frame` Median (B) | `GC.Alloc/frame` Mean / P95 (B) |
| --- | --- | --- | --- | --- | --- | --- |
| **B0** | Unmodified baseline (`v0.23.1`) | 8 / 80 | 2.20 | 1.990 / 2.059 / 2.420 | 23,754 | 23,615 / 24,780 |
| **B1** | Frame pacing (VSync / FPS cap) | 8 / 80 | 2.25 | 1.976 / 2.052 / 2.446 | 23,626 | 23,388 / 24,650 |
| **B2** | URP GPU settings & quality presets | 8 / 80 | 2.30 | 1.945 / 2.028 / 2.487 | 22,602 | 22,963 / 24,191 |
| **B3** | Spatial hash grid, throttled hover, central animator, cached fog | 8 / 80 | 1.96 | 1.693 / 1.778 / 2.074 | 24,138 | 24,002 / 24,691 |
| **B4** | Zero-GC snapshots & steady-state cleanup | 8 / 80 | 1.91 | 1.669 / 1.755 / 2.105 | 17,178 | 17,060 / 17,742 |

## Summary Notes

- **Windows cursor lag / GPU saturation (B1 + B2)**:
  - Default PC builds now enable VSync (`vSyncCount = 1`, or user-selectable `60 / 120 / 144 FPS` caps via Pause → Settings → `FPS CAP`), and throttle to `30 FPS` (`vSyncCount = 0, targetFrameRate = 30`) on the Title screen and when unfocused (keeping `Application.runInBackground = true` for PvP).
  - URP PC defaults tuned (`PC_RPAsset.asset`: `1024` main shadow map, `60 m` shadow distance, Low soft shadows, additional-light shadows / cookies / layers disabled; `PC_Renderer.asset`: downsampled after-opaque Low SSAO) alongside runtime `Low / Medium / High` quality presets (`Pause → Settings → QUALITY`). GPU frame-time savings apply on interactive Windows presentation and can be inspected via `F3`.
- **Main-thread CPU (B3)**:
  - `FrameTime` median improved from **2.20 ms → 1.91 ms** (-13.2%) and loop median improved from **1.990 ms → 1.669 ms** (-16.1%) with `80` units active via `UnitSpatialGrid` (4 m XZ hash cells), throttled pointer hover inspection (`> 2 px` or `>= 0.1 s` + `StoneNodes` list), centralized `AmbientAnimationSystem`, and zone-cached `SettlerUnit` fog visibility.
- **GC Allocations (B4)**:
  - Total frame `GC.Alloc` dropped from **23,754 B/frame → 17,178 B/frame** (-6,576 B/frame, -27.7%) by pooling `PvPNetworkController` snapshot buffers, `SettlementDirector` soldier/guard scratch lists, `EnemyAIController` candidate lists, UI card string caching, shader property ID caching, and removing per-frame closures.
  - Measuring the same warmed scene while paused isolates **15,434 B/frame** as Unity Editor / URP RenderGraph / TestRunner PlayerLoop overhead, leaving **1,744 B/frame** net active simulation delta (under live resource gathering/text events) and **0 B** across 50 iterations in `PerformanceBudgetTests.SteadyStateHotPaths_AllocateZeroBytes`.
