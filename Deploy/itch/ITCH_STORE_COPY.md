# Sunny Settlers — itch.io Storefront Copy & Checklist

## Pricing & Embed Settings
- **Title**: Sunny Settlers
- **Pricing**: Pay-What-You-Want (`$0` / Donate)
- **Kind of project**: HTML5 (`SunnySettlers-vX.Y.Z-webgl.zip`, embed dimensions `1280x720`, Fullscreen button enabled, Frame Options -> `Click to start` or auto-start) + Downloadable Desktop builds (`win-64`, `mac-universal`)
- **Classification**: Games
- **Genre**: Strategy / Real-Time Strategy
- **Tags**: `strategy`, `rts`, `city-builder`, `medieval`, `low-poly`, `1v1`, `multiplayer`, `casual`
- **Assets**:
  - Cover image (`630x500`): `Deploy/itch/cover-630x500.png`
  - Page banner (`960x240`): `Deploy/itch/banner-960x240.png`

---

## Short Tagline (Summary)
Cozy toy-diorama kingdom skirmish: gather wood, stone & food, expand territory with watchtowers, and clash in Solo vs AI or Online 1v1!

---

## Description (Ready to Paste on itch.io)

### Build Your Kingdom. Claim the Valley.
**Sunny Settlers** is a handcrafted toy-diorama real-time strategy skirmish inspired by classic settler games. Place timber cottages directly onto a sunlit valley across a winding stone-bridged river, watch little settlers harvest resources and construct every frame by hand, expand your border with Watchtowers, and muster your army to topple the rival Castle!

### Play Options
- **Play in Browser (WebGL)**: Instant **Solo vs AI** skirmish + live **Ranked Leaderboard** view right in your browser.
- **Free Desktop Download (Windows & macOS)**: Includes **Solo vs AI**, **Ranked 1v1 Matchmaking (ELO Leaderboard)**, **Public 1v1**, and **Private Friend Rooms (Join Codes)**.

---

### Buildings & Hotkeys
| Key | Building | Role |
|---|---|---|
| `[1]` | **Lumber Hut** | Harvests Wood from nearby pine forests |
| `[2]` | **Stone Quarry** | Mines Stone from nearby rock outcrops |
| `[3]` | **Farm** | Produces Food in fertile pasture (1 per zone) |
| `[4]` | **Hunter's Lodge** | Hunts wild deer for Food |
| `[5]` | **Fisherman's Hut** | Fishes riverbanks for Food (1 per zone) |
| `[6]` | **Barracks** | Trains Settlers into Soldiers (Food + Wood) |
| `[7]` | **Bakery** | Expands resource Storage Cap |
| `[8]` | **Scout Lodge** | Reveals hidden mist & enemy expansion |
| `[*]` | **Watchtower** | Claims adjacent neutral or enemy zones |
| `[X]` | **Remove** | Demolishes Houses/Towers (`50% Wood / 100% Stone` refund) |

**Camera Controls**: `WASD` or Arrow keys to pan · Mouse Wheel to zoom · Left-click to place · Right-click or `Esc` to cancel.

---

### Install Notes (Desktop Builds)
- **Recommended**: Install & launch through the **itch.io Desktop App** for automatic delta updates.
- **macOS (Unsigned Early Access)**: Because this early release is not yet Apple-notarized, macOS Gatekeeper may warn on first launch if downloaded via browser. Either use the itch.io app, **Control-click -> Open**, or run once in Terminal:
  ```bash
  xattr -cr SunnySettlers.app
  ```
- **Windows SmartScreen**: If Windows shows *"Windows protected your PC"*, click **More info -> Run anyway**.

---

## Pushing Updates with Butler
```powershell
pwsh -File SunnySettlers/Scripts/package-release.ps1 -Version 0.28.0
pwsh -File SunnySettlers/Scripts/publish-itch.ps1 -ItchTarget <your-itch-user>/sunny-settlers -Version 0.28.0
```
