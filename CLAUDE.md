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
   This builds `Builds/Windows/SunnySettlers.exe`, bundles `RELEASE_NOTES.md` alongside the game (excluding `DontShip` / `.pdb` / `.provenance.json` files), and writes `Builds/Releases/SunnySettlers-v<semver>-win64.zip`.
