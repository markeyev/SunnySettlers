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
| `[3]` | **Hunter's Lodge** | Hunts wild deer for Food |
| `[4]` | **Farm** | Produces Food in fertile pasture (1 per zone) |
| `[5]` | **Fisherman's Hut** | Fishes riverbanks for Food (1 per zone) |
| `[6]` | **Barracks** | Independently trains Settlers into Soldiers (Food + Wood) |
| `[7]` | **Watchtower** | Claims adjacent neutral or enemy zones |
| `[8]` | **Scout Lodge** | Reveals hidden mist & enemy expansion |
| `[9]` | **Militia Reserve** | Buildable bellhouse (`10W`, `1000 HP`, `0S`); blocks enemy Watchtowers until sieged (`60s` cooldown) |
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
pwsh -File SunnySettlers/Scripts/package-release.ps1 -Version 0.35.1
pwsh -File SunnySettlers/Scripts/publish-itch.ps1 -ItchTarget markeyev/sunny-settlers -Version 0.35.1
```

---

## Devlog / Release Notes (`v0.35.1` — Ready to Paste)

### Sunny Settlers v0.35.1 — Cleaner Meadow Footpath Threshold
- **Busy-Route-Only Sandy Footpaths**: Raised the foot-traffic threshold from 4 to **20 unit passes** (building up to full width at 32 passes), keeping meadows clean and green while genuinely busy supply and march routes wear natural sandy trails.

## Devlog / Release Notes (`v0.35.0` — Ready to Paste)

### Sunny Settlers v0.35.0 — Dynamic Sandy Footpaths & Instant Post-Capture Garrisoning
- **Living Sandy Pathways**: Settlers walking repeatedly across the meadow (`> 3` passes) now naturally wear warm, organic sandy footpaths into the 3D hilly terrain. Trails last **3 minutes** from the last footstep—restarting the 3-minute timer whenever traffic continues and gently fading back into green grass once unused.
- **Victorious Armies Hold New Towers Immediately**: Fixed an issue where soldiers capturing an enemy zone briefly marched back to their launching Watchtower after construction finished—armies now stay stationed directly beside the newly captured Watchtower.
- **Online PvP**: Online PvP multiplayer servers updated to **`v0.35.0`**.

## Devlog / Release Notes (`v0.34.0` — Ready to Paste)

### Sunny Settlers v0.34.0 — New 3D Bridges, Quarry Deposits, Faction Roofs & Bridge Pathfinding
- **New 3D Wooden Arch River Bridges**: Upgraded all river crossings with arched plank decks, handrails, capped newel posts, timber piles, and riverside boulders.
- **Upgraded Granite Stone Quarries**: Stone deposits now showcase chiseled quarry monoliths and cut blocks that progressively deplete down to flat rubble scars as your miners work.
- **Faction-Colored Roofs & Landmark Prefabs**: Upgraded **Town Hall**, **Watchtower**, and **Citizen Militia Reserve** 3D prefabs with crisp Blue/Red terracotta tile roofs.
- **Smoother Bridge Crossing**: Hardened bridge navigation so settlers keep centered between the new handrails, exit cleanly onto parallel riverbanks without ping-ponging, and cross in opposing crowds without getting stuck.
- **Online PvP**: Online PvP multiplayer servers updated to **`v0.34.0`**.

## Devlog / Release Notes (`v0.33.0` — Ready to Paste)

### Sunny Settlers v0.33.0 — Cleaner Rolling Meadows & 10-Minute River Bridge Timer
- **Cleaner Rolling Terrain**: Removed all 3 terrain road strips (along with road signposts/milestones) and flat painted green grass spots that only looked right on flat ground—letting the hilly 3D terrain, upright grass tufts, and wildflowers shine naturally.
- **River Bridges Open at Minute 10:00 (`5:00` at `2x` Speed)**: River crossings are now closed during the opening **10:00 of in-game time**, giving both kingdoms room to claim and build up their shore first before crossing to clash. A live **`Bridges M:SS`** countdown shows in the top-center HUD until the bridges appear with a smoke burst and war horn!
- **Online PvP**: Online PvP multiplayer servers updated to **`v0.33.0`**.

## Devlog / Release Notes (`v0.32.0` — Ready to Paste)

### Sunny Settlers v0.32.0 — Stronger Watchtowers, Population-Scaled Armies & Attack Cursor
- **Stronger Watchtowers**: Watchtowers are now sturdier (`320 HP`) and hit harder and faster (`28` arrow damage every `1.45s` across a wider `19.5m` range, with Town Halls guarding `21.0m`), making frontier defense and assaults much more rewarding.
- **Population-Based Soldier Limit (`1` per `2.3` Citizens)**: Your army cap now scales directly with your kingdom's total population (`1` Soldier for every `2.3` citizens), displayed live in the top-left HUD alongside your citizen count.
- **Crossed-Swords Attack Cursor & Click-to-Siege**: Hovering an explored bordering enemy Citizen Militia Reserve now turns your cursor into a crossed-swords attack symbol with a pulsing target ring—just click to launch a siege!
- **Online PvP**: Multiplayer servers and matchmaking have also been updated to **`v0.32.0`**.

## Devlog / Release Notes (`v0.31.1` — Ready to Paste)

### Sunny Settlers v0.31.1 — Upgraded Pathfinder's Lodge & Explorer Scout 3D Models
- **Upgraded Pathfinder's Lodge**: Reworked the Scout Lookout Tower with beveled timber posts, stone footings, a pyramidal spire roof, and heraldic heater shields alongside a detailed Cartography Station.
- **Upgraded Pathfinder Scout**: Distinct Explorer look with a wide-brimmed leather explorer hat & brass compass badge, cream-parchment coat with diagonal bandolier, leather pack with bedroll & map scrolls, and a taller lantern-and-pennant guide staff.
- **Baked Woodcutter & Prefab Asset Pipeline**: Upgraded building and unit prefab loading (`Woodcutter`, `PathfinderLodge`, `Pathfinder`) with `ProceduralMeshCombiner` stability improvements across both factions.
- **Online PvP Server**: Dedicated server and matchmaking coordinator remain at **`v0.31.0`** on `https://sunnysettlers.markeyev.ru` (fully compatible with `v0.31.1` clients).

## Devlog / Release Notes (`v0.31.0` — Ready to Paste)

### Sunny Settlers v0.31.0 — Citizen Militia Reserve & Enemy Tower Stone Salvage
- **Citizen Militia Reserve (`[9]` — `10 Wood`, `1000 HP`, Zero Obstacles)**: Replaced physical perimeter wooden fences with a real buildable **Citizen Militia Reserve** bellhouse. Once constructed, its ringing bell and 4 spear-and-buckler Citizen Militia defenders protect the zone and block rival Watchtower placement until besieged (`60s` rebuild cooldown after defeat)—with zero perimeter walls to trap settlers or bridge traffic!
- **Enemy Watchtower Stone Salvage**: Capturing or destroying an enemy Watchtower now salvages all Stone spent on that tower (`3 Stone` on completed towers) back to your economy, fixing late-game stone lockouts without tearing down your own buildings.
- **Online PvP Sync Updated**: Dedicated server and matchmaking coordinator updated to **`v0.31.0`** at `https://sunnysettlers.markeyev.ru`.

## Devlog / Release Notes (`v0.30.2` — Ready to Paste)

### Sunny Settlers v0.30.2 — Collision-Bypass Unstuck Mechanism & Bridge Recovery
- **Automatic Collision-Bypass (> 10 Ticks Stuck)**: Any settler or soldier pinned in place against a palisade fence, building corner, bridge abutment, or unit crowd for more than 10 ticks (`~1.1s`) now temporarily ignores blocking collisions until back on open ground, ensuring workers, carriers, builders, and scouts never stall permanently.
- **Cleaner Bridge Approaches**: Fixed laterally offset river-crossing paths so units align smoothly onto the bridge center deck before crossing instead of clipping beside abutments.
- **Online PvP Sync Updated**: Dedicated server and matchmaking coordinator updated to **`v0.30.2`** at `https://sunnysettlers.markeyev.ru`.

## Devlog / Release Notes (`v0.30.1` — Ready to Paste)

### Sunny Settlers v0.30.1 — "Floating Glass & Crest" Visual & Main Menu Rework
- **Frosted Navy Glass & Painted Icon Art**: Upgraded the HUD and builder dock to shaded frosted cool-navy glass pills with champagne-gold rims, drop shadows, painted resource & economy icons, studio-rendered 3D military/palisade/axe icons, and non-overlapping speech-bubble hover tooltips.
- **Reworked Diorama Main Menu & Matching Modals**: Opened up the Title screen over a fog-free sunlit valley diorama crowned by a painted royal crest and dark-glass command deck, and restyled Pause, PvP Lobby, How-to-Play, End screens, and the WebGL Fullscreen button to match.
- **Online PvP Server**: Dedicated server and matchmaking coordinator stay compatible at **`v0.30.0`** on `https://sunnysettlers.markeyev.ru`.

## Devlog / Release Notes (`v0.30.0` — Ready to Paste)

### Sunny Settlers v0.30.0 — "Floating Glass & Crest" HUD & 2-Tab Builder Rework
- **Floating Glass & Crest HUD**: Replaced the bulky wooden top/bottom bars with sleek dark-slate translucent glass pills and circular top-right controls (`2x`, Pause, Fullscreen), keeping ~90% of the island clear. Added storage fill bars under Wood/Stone/Food and a live green/red **Army Fed** status indicator.
- **Compact 2-Tab Builder Drawer & Hover Popovers**: Grouped buildings into **ECONOMY** (`1–5`) and **MILITARY & DEFENSE** (`6–9`), separated the red **Demolish (`X`)** axe button, added automatic hotkey tab switching, highlighted missing resources directly on tiles, and introduced a clean hover tooltip showing full costs, roles, and lock reasons.
- **Online PvP Sync Updated**: Dedicated server and matchmaking coordinator updated to **`v0.30.0`** at `https://sunnysettlers.markeyev.ru`.

## Devlog / Release Notes (`v0.29.3` — Ready to Paste)

### Sunny Settlers v0.29.3 — Stuck-Unit & Builder Flow Fixes
- **Zero Stuck Units**: Fixed units wedged near buildings/coastlines (4s stall escape to nearest clear path), routed exterior and interior palisade walks along the shortest ring visibility graph path, clamped river-water destinations onto dry banks, and relaxed close-range (~1m) arrival stalls.
- **Smarter Builders**: Builders prioritize construction sites with all materials already delivered, re-check every 3s while waiting, and reposition to their work corner cleanly.
- **Online PvP Sync Updated**: Dedicated server and matchmaking coordinator updated to **`v0.29.3`** at `https://sunnysettlers.markeyev.ru`.

## Devlog / Release Notes (`v0.29.2` — Ready to Paste)

### Sunny Settlers v0.29.2 — Viking Palisades, Single-Gate Borders & Zero-Stuck Movement
- **One Gate per Neighbor Border**: Fixed coastline-subdivided borders spawning extra gates on the same wall (`<= 1` gate per dry land neighbor border, `0` on coastline edges).
- **Viking Sharpened-Log Palisades**: Replaced square posts/rails with tightly packed round bark timber logs topped with lighter freshly-carved sharpened tips, horizontal binding timbers, and shield-crested gatehouses.
- **Zero-Stuck Perimeter & Mid-Walk Navigation**: Added exterior corner-rounding waypoints (`ExteriorOffsetRingXZ`), allied gate corridor clearance exemptions, mid-walk plank push-clear recovery, and destination sanitization so units never get pinned when a fence spawns.
- **Online PvP Sync Updated**: Dedicated server and matchmaking coordinator updated to **`v0.29.2`** at `https://sunnysettlers.markeyev.ru`.

## Devlog / Release Notes (`v0.29.1` — Ready to Paste)

### Sunny Settlers v0.29.1 — Fence Navigation, Combat Balance & Visual Polish
- **Smooth Fence & Gate Pathfinding**: Merged shared borders when neighboring friendly zones are both fenced (no more double-wall corridors), widened gates, and fixed corner/outer-rim gate routing so settlers and carriers flow smoothly without snagging.
- **Wooden Fence Post Visuals**: Redesigned zone fences with short square brown wooden posts topped with pitched pyramid caps and sturdy double rails.
- **Fairer Combat & Damaged Soldier HP Bars**: Fixed enemy soldiers regenerating in the middle of tower fire or assaults (added an `8s` post-damage regen cooldown, `20` Watchtower arrow damage, removed free assault heal, and added floating HP bars above wounded soldiers).
- **Online PvP Sync Updated**: Dedicated server and matchmaking coordinator updated to **`v0.29.1`** at `https://sunnysettlers.markeyev.ru`.
