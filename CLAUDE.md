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

## Interactive Visual Asset Workflow (Unity Editor + Antigravity)
Both Buildings (`Assets/Resources/Prefabs/Buildings/<BuildingType>.prefab`, `BuildingVisualPrefab`) and Units (`Assets/Resources/Prefabs/Units/<UnitType>.prefab`, `UnitVisualPrefab`) support editable prefab overrides, while unbaked types continue using `ToyBuildingFactory` / `ToyUnitFactory` C# generation seamlessly. See also workspace-wide rules in `../AGENTS.md`.

- **Studio Scene & Window:** Open `Assets/Scenes/AssetWorkbench.unity` and `SunnySettlers > Building Asset Workbench` (`BuildingWorkbenchWindow`, with **Buildings** and **Units** tabs) in Unity Editor. Use **Bake C# -> Editable Prefab** to convert any building or unit into an editable prefab with persisted `.mat`/`.png`/`.asset` meshes, preview Construction Stages / Unit Poses / Cargo / Tools and Blue/Red heraldry live, edit meshes with **ProBuilder** (`Tools > ProBuilder > ProBuilder Window`), and click **Save Workbench Edits -> Prefab** (which strips child colliders and restores Blue faction materials and neutral/complete state cleanly).
- **Live Editor Driving (Zero Domain Reload):** When Unity Editor is open (and not in Play Mode), drive it via `unity command --project-path .` (`gameobject`/`component` commands or `<1s` out-of-Assets scripts in `Scripts/*.cs` run via `unity command script run`). Always bind persisted `.mat` assets from `Assets/Art/Materials/` (or `Assets/Art/Materials/Units/`) and persist any newly created procedural `Mesh` to `Assets/Art/Buildings/<BuildingType>/Meshes/*.asset` or `Assets/Art/Units/<UnitType>/Meshes/*.asset` before saving prefabs.
- **Mandatory Visual Checkpoints for Model/Asset Tasks:** Never iterate blindly in C# (`ToyBuildingFactory.cs` / `MedievalBuildingMeshFactory.cs` / `ToyUnitFactory.cs`). Work in short visible steps in `AssetWorkbench.unity`:
  1. **Load / Bake & Blockout:** Put the target on the workbench, apply the structural pass, repaint `SceneView`, and pause for the user to inspect or tweak directly in Unity Scene View.
  2. **Details & Materials:** Read back any manual user edits via `BuildingAssetWorkbench.GetActiveAssetSummary()` / hierarchy inspection, refine details/materials, and pause again for user feedback.
  3. **Save & Verify:** Click/call `SaveActiveWorkbenchPrefab()`, run `ProceduralVisualIntegrityTests`, and verify zero new console errors via `unity command --project-path . console get --since <cursor> --level error`.
- **Unit Model Rules (`UnitVisualPrefab` + `UnitAssetBaker`):** Use `Scripts/UpgradePathfinderUnit.cs` as the template for out-of-Assets unit edits. Keep all `ToyUnitRig` limb pivots and swappable tool/hat containers (`WalkingStaffObj`, `SpyglassObj`, `SwordObj`, `ShieldObj`, `AxeObj`, `PickaxeObj`, `BowObj`, `HammerObj`, `SawObj`, `ScytheObj`, `FishingRodObj`, `FishingLineObj`, `WoodcutterHat`, `StonemasonHat`) intact (replace children inside containers rather than the containers themselves). If changing a previously faction-tinted material (e.g., `Tunic`) to a non-faction material, set `vp.factionTintSlots = null;` before `UnitAssetBaker.PrepareInstanceForPrefabSave(root)`. Units face `+Z`; frame with `SceneView.LookAtDirect(...)` and capture via `capture scene_view --source screen` when verifying visually.
- **Future Asset Types:** Apply this same Prefab Override + Workbench pattern before performing heavy model iterations on world props/environment rather than blind C# editing.
