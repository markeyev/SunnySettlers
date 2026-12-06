# Sunny Settlers — Project Notes

## Craft & Visual Standards
When building gameplay, feel, audio, shell, or live features, load the `craft-game-floors` skill; if it isn't installed, ask the user whether to run `unity skill install <client>` (ask: never run it without a yes).

- Keep one `MonoBehaviour` per `.cs` file, named after its class (`Assets/Scripts/...`).
- Read all colors and materials from `Assets/Scripts/Core/Palette.cs`; never use `Default-Material` or bypass the palette.
- Ensure URP base shader template materials (`Assets/Resources/BaseMaterials/BaseUrp*.mat`) remain referenced by `SceneBootstrap` in `Assets/Scenes/MainGame.unity` so player builds retain all URP `Lit` (opaque, emissive, transparent) and `Unlit` shader variants.

## Steam Release Checklist
1. Implement `SteamPlatformService : IPlatformService` in `Assets/Scripts/Platform/` (alongside `LocalPlatformService.cs`) using Steamworks.NET or Facepunch.Steamworks.
2. Wire `GameManager.Platform` to `SteamPlatformService` in `GameManager.cs` (`FIRST_CONQUEST` achievement + Steam Cloud save).
3. Rebuild Windows 64-bit player via `unity build --target StandaloneWindows64 --output Builds/Windows/SunnySettlers.exe`.

## Release & Archiving Workflow
At the end of every implementation:
1. Bump SemVer (`MAJOR.MINOR.PATCH`) in `ProjectSettings/ProjectSettings.asset` (`bundleVersion`).
2. Add a dated entry for that version at the top of `RELEASE_NOTES.md`.
3. Close Unity Editor cleanly (if running), then run:
   `pwsh -File Scripts/package-release.ps1`
   This builds both **Windows 64-bit** (`Builds/Windows/SunnySettlers.exe`) and **macOS Universal** (`Builds/macOS/SunnySettlers.app` with POSIX `0755` executable permissions preserved), bundles `RELEASE_NOTES.md` alongside each build (excluding `DontShip` / `.pdb` / `.provenance.json` files), and writes:
   - `Builds/Releases/SunnySettlers-v<semver>-win64.zip`
   - `Builds/Releases/SunnySettlers-v<semver>-macos-universal.zip`
   (Optional flags: `-SkipWindows`, `-SkipMacOS`, `-SkipBuild`.)
4. To publish on GitHub Releases (`gh release create v<semver> Builds/Releases/SunnySettlers-v<semver>-win64.zip Builds/Releases/SunnySettlers-v<semver>-macos-universal.zip ...`), document platform requirements and remind macOS players of `xattr -cr SunnySettlers.app` for unsigned downloads.

## Automated Testing & Verification (3 Tiers)
1. **Tier 1 — Fast EditMode Unit Tests (`Assets/Tests/EditMode/`)**:
   - Covers `IslandTopology` symmetry/Voronoi parity, `FactionEconomy` & `GameConfig` rules/caps, and procedural mesh/albedo/pad/collider integrity.
   - Run in open Editor: `unity command --project-path . test run --mode editor`
   - Run headless: `unity test . --mode EditMode -- -nographics`
2. **Tier 2 — PlayMode Regression Tests (`Assets/Tests/PlayMode/`)**:
   - Covers `MainGame` boot parity, hillside lowest-corner grounding & Pathfinder cap, Siege Defender Lock, Zone Capture worker cleanup & bounded border triangles, and Fog vantage / bridge continuity.
   - Run in open Editor: `unity command --project-path . test run --mode playmode --async-tests true` (poll `unity command --project-path . test status`)
   - Run headless or changed-only: `unity test . --mode PlayMode -- -nographics` (or `unity test . --affected`)
3. **Tier 3 — Visual Snapshot Script (`Scripts/CaptureViews.cs`, outside `Assets/`)**:
   - Only run for visual/model/terrain changes; compiles in memory with zero asset import or domain reload.
   - Example: `unity command --project-path . script run --file Scripts/CaptureViews.cs --entry CaptureViews.Capture --args '["townhall,hillside",""]'`
   - Supported presets: `townhall`, `overview`, `river`, `hillside`.
