# Sunny Settlers — Release Notes

## v0.39.2 (2026-12-19)

### Client (v0.39.2)

- **Fixed Invisible River Bridges in Online Multiplayer**:
  - Fixed a bug where river bridges remained hidden on multiplayer clients (1v1, 2v2, and 3P/4P) after the 10-minute bridge-opening timer elapsed even while units crossed them. Clients now reveal bridge models, play the opening warhorn & notification, and unlock cross-river placement checks in sync with the match clock.

### Server (v0.39.0 — unchanged)

- No dedicated server changes required; online multiplayer servers remain on **v0.39.0** (compatible with Client **v0.39.2**).

## v0.39.1 (2026-12-19)

### Client (v0.39.1)

- **Expanded Peace & Combat Music Rotation**:
  - Added **3 new soundtrack pieces** — *Meadow Dance* and *Evening Hearth* joining *Sunlit Village* in the Peace rotation (3 tracks total), plus *Iron March* joining *Skirmish* in the Combat rotation (2 tracks total).
- **Shuffled Non-Repeating Playlists**:
  - Updated audio playback to auto-discover and shuffle Peace and Combat playlists cleanly, preserving ambient nature pauses between Peace tracks and avoiding back-to-back repeats across reshuffles.

### Server (v0.39.0 — unchanged)

- No dedicated server changes required; online multiplayer servers remain on **v0.39.0** (compatible with Client **v0.39.1**).

## v0.39.0 (2026-12-18)

### Client (v0.39.0)

- **Brand-New Soundtrack & Sound Effects**:
  - Replaced legacy synthesized music and ambient tracks with a full new **Peace** and **Combat** soundtrack, stereo nature ambience (`AMB_RiverFlow`, `AMB_ForestWind`), and rich spatialized **SFX** across gathering, construction, combat, alarms, and UI interactions.
- **Reinforced Town Halls (1,000 HP)**:
  - Increased **Town Hall** health from `320 HP` to **`1,000 HP`** (more than 3× Watchtower health), giving defenders real breathing room to rally against early rushes and match the resilience of a fortified Militia Bellhouse.
- **Accurate Multi-Player Combat Alerts (1v1, 2v2 & 3P/4P Free-for-All)**:
  - Rebuilt all battle, Militia Bellhouse, Watchtower siege, and kingdom elimination messages around the viewing player's faction, alliance, and Fog of War visibility — third-party clashes (such as Gold vs. Red while playing Blue) never falsely claim your own forces or Militia are under attack, and fogged battles stay hidden.
- **Cleaner Build Cost Tooltips**:
  - Removed redundant `"0 Stone"` entries from Wood-only building hover hints, insufficient-resource notices, and assault refund popups so buildings like Woodcutter's Hut and Stone Quarry simply show `"2 Wood"` or `"3 Wood"`.

### Server (v0.39.0)

- Updated dedicated multiplayer server binary to **v0.39.0** with reinforced `1,000 HP` Town Halls and perspective-aware combat alert broadcasting across 2–4 player matches (minimum compatible client version **0.39.0**).

## v0.38.1 (2026-12-18)

### Client (v0.38.1)

- **Neutral Watchtower Race Condition Fixed**:
  - Simultaneous Watchtower placements in an unowned zone can no longer allow two towers to finish peacefully side by side. Allies are blocked from stacking a second Watchtower in the same contested neutral zone, rival factions must contest normally, and cancelled or duplicate build reserves are refunded cleanly.
- **3-Player & 4-Player River Border Geometry Fixed**:
  - Clipped 3-player (**Three Rivers**) and 4-player (**Crossroads Isle**) territory polygons cleanly along river arms and hardened concave coastal clamping so thin cross-river slivers no longer appear and fish shoals and home resources spawn symmetrically across all sectors.
- **Grounded 3D Farmland**:
  - Reworked Fertile Fields from flat ground patches into sculpted 3D furrowed earth beds with sloped embankment skirts and terrain-conforming wheat, fences, and props so farm plots hug hillsides cleanly without floating corners.
- **Militia Bellhouse Belfry Polish**:
  - Grounded all four belfry pillars solidly into the lower roof with a timber belfry sill curb.

### Server (v0.38.1)

- Updated dedicated multiplayer server binary to **v0.38.1** with synchronized 3-player and 4-player island topology and Watchtower contest handling (minimum compatible client version **0.38.1**).

## v0.38.0 (2026-12-17)

### Client (v0.38.0)

- **Complete Visual Asset Overhaul & Variety**:
  - Baked and upgraded all **10 building types** into shared pre-built prefabs with distinct architectural variants across **Town Halls**, **Watchtowers** (including creeping ivy details), **Woodcutter's Huts**, **Stone Quarries**, **Hunter's Lodges**, **Farms**, **Fisherman's Huts**, **Barracks**, **Pathfinder's Lodges**, and **Militia Bellhouses**.
  - Upgraded all **9 unit types** (`Builder`, `Carrier`, `Gatherer`, `Hunter`, `Farmer`, `Fisherman`, `Pathfinder`, `Soldier`, `Militia`) with **Male and Female character variants** and varied outfits/appearances while keeping faction colors crisp.
  - Upgraded natural world & prop assets with baked **Pine**, **Oak**, **Birch**, and **Autumn Oak** tree variants, detailed **Stone Deposits**, **Wooden Bridges**, animated **Wildlife**, **Fertile Fields**, and **Fish Shoals**.
- **Rendering & Memory Optimization**:
  - Moved buildings, units, trees, bridges, and deposits onto shared serialized meshes, materials, and variant prefabs to eliminate redundant runtime mesh rebuilding, cut draw overhead, and keep matches smoother across 2–4 player islands.

### Server (v0.38.0)

- Updated dedicated game server binary to **v0.38.0** alongside the `v0.38.0` world and entity updates (compatible with clients `>= 0.37.0`).

## v0.37.0 (2026-12-16)

### Client (v0.37.0)

- **Watchtower Rally Point**:
  - Clicking any of your completed **Watchtowers** now sets it as your kingdom's **Rally Point**, summoning all idle **Soldiers** across your territory and routing newly trained Soldiers to gather there.
  - Added a custom golden banner **Rally Point cursor** when hovering your completed Watchtowers, plus a golden ground ring and overhead beacon marking the active Rally Watchtower.
  - Updated Watchtower hover inspect tooltips, card hover summaries, and **How To Play** guidance to explain the Rally Point action clearly using canonical **Watchtower**, **Rally Point**, and **Soldiers** terminology.
  - Demolishing, losing, or switching the active Watchtower clears or transfers the Rally Point cleanly.

### Server (v0.37.0)

- Updated dedicated game server binary to **v0.37.0** with authoritative Rally Watchtower selection RPC handling and state snapshot synchronization across online matches (minimum compatible client version **0.37.0**).

## v0.36.5 (2026-12-16)

### Client (v0.36.5)

- **Game-Wide Branding, Naming & UI Copy Polish**:
  - Updated the title tagline to **Build a Village · Claim the Island** and removed `"Skirmish"` and `"Toy-Diorama"` phrasing across menus, guides, and tooltips.
  - Standardized all building, unit, and tool names everywhere (`Town Hall`, `Woodcutter's Hut`, `Stone Quarry`, `Hunter's Lodge`, `Farm`, `Fisherman's Hut`, `Barracks`, `Watchtower`, `Pathfinder's Lodge` / `Pathfinder`, `Militia Bellhouse` / `Militia`, and `[X] Demolish`).
  - Introduced named islands and clear mode titles across Solo vs AI, Public Matchmaking, Private Rooms, How To Play, and Victory/Defeat screens (`1v1 Duel` on **Twin Shores**, `3-Player Free-for-All` on **Three Rivers**, `2v2 Teams` and `4-Player Free-for-All` on **Crossroads Isle**).
  - Removed raw coordinates, internal terms, and technical shorthand from inspect cards, placement hints, toasts, spectator/end screens, and navigation buttons (`MAIN MENU`, `CLOSE`, `QUIT GAME`, `START WITH AI`), and refreshed the opening match toast and browser loading subtitle.

### Server (v0.36.5)

- Updated dedicated game server binary to **v0.36.5** with synchronized territory, assault, and status messaging across multiplayer matches.

## v0.36.4 (2026-12-15)

### Client (v0.36.4)

- **Assault Watchtower Unlock Fix**:
  - Fixed a bug where destroying an enemy Town Hall left the attacker's Watchtower site stuck in an occupied assault state instead of unlocking for construction.
  - When an enemy kingdom is eliminated in multi-player or team matches, any active `AssaultContested` or rescued `UnderDemolition` Watchtower sites targeting that kingdom now immediately unlock into buildable Blueprints so Carriers and Builders finish raising the tower and claim the zone.
  - Kept surviving attackers posted near the unlocked Watchtower site while construction completes.

### Server (v0.36.4)

- Updated dedicated game server binary to **v0.36.4** with the Town Hall elimination assault-tower unlock fix so 3P/4P online matches behave identically to solo play.

## v0.36.3 (2026-12-15)

### Client (v0.36.3)

- **WebGL Rendering & Pipeline Fix**:
  - Fixed WebGL builds omitting the URP `Mobile_RPAsset` pipeline and fallback renderer, restoring 3D island rendering and proper framebuffer clearing so menus and hover tooltips never smear across the canvas.
  - Let the browser `requestAnimationFrame` loop drive WebGL frame pacing cleanly instead of desktop FPS overrides.
- **Browser Edition Settings & Pause Menu Cleanup**:
  - Updated the WebGL **Game Settings** and **Pause Menu** to show browser-relevant controls (Music Volume, SFX Volume, Player Name) without desktop-only FPS Cap, Graphics Quality, Display Mode, or server URL fields.

### Server (v0.36.1 — Unchanged)

- Dedicated multiplayer server remains on **v0.36.1** (compatible with clients `>= 0.36.0`); no server changes or restart required.

## v0.36.2 (2026-12-15)

### Client (v0.36.2)

- **Streamlined Title Screen & Solo Match Setup**:
  - Replaced cluttered top-level mode toggles with a focused command deck (`PLAY VS AI`, unified `MULTIPLAYER`, `SETTINGS`, `HOW TO PLAY`, and `QUIT TO DESKTOP` on desktop builds).
  - Moved match format (`1v1 Duel`, `3-Player FFA`, `4-Player 2v2`, `4-Player FFA`), plain-English rules preview, and kingdom color/team selection into a dedicated **Solo vs AI — Match Setup** modal.
- **Title-Accessible Game Settings**:
  - Added a **Game Settings** modal accessible straight from the Title Screen and synchronized live with the in-game Pause Menu (audio sliders with percentage readouts, display/FPS settings, and a collapsible Advanced section).
- **Clearer Online Multiplayer Lobby**:
  - Consolidated **Play Online** and **Play With Friends** into a single **Multiplayer** entry point with three clearly labeled tabs: **Public Matchmaking** (automatic queues), **Leaderboard** (Ranked ELO), and **Private Room** (invite-only room codes & AI seat fill), each with a descriptive subtitle.

### Server (v0.36.1 — Unchanged)

- Dedicated multiplayer server remains on **v0.36.1** (compatible with clients `>= 0.36.0`); no server changes or restart required.

## v0.36.1 (2026-12-15)
### Client (`v0.36.1`)
- **Fixed Tree Regrowth After Skirmish / World Rebuild (`AmbientAnimationSystem`, `DioramaWorldBuilder`, `ResourceNode`)**:
  - Added a `BuildGeneration` counter so `AmbientAnimationSystem` always refreshes its cached tree, field, and fish arrays even when starting a `3P` / `4P` / non-Blue match reuses the diorama seed — fixing felled trees never ticking regrowth.
  - Hardened `ResourceNode` felling/regrow transitions when a tree GameObject becomes inactive or disabled mid-fell.
- **Guaranteed Home Zone Bare-Minimum Resources Across 2P, 3P & 4P (`DioramaWorldBuilder`)**:
  - Added sector-agnostic multi-tier fallback placement and exact home-zone clamping for starter **stone** (`10` total across two `{5,5}` outcrops), starter **trees** (`4` trees), and starter **deer** (`2` deer), guaranteeing every faction's home zone always spawns its full baseline resources with clean Town Hall clearances across all island seeds.

### Server (`v0.36.1`)
- Dedicated server and matchmaking coordinator updated to **`v0.36.1`** with the world generation & tree regrowth fixes (`minClientVersion: "0.36.0"` — backwards-compatible with `v0.36.0` clients).

## v0.36.0 (2026-12-14)
### Client (`v0.36.0`)
- **2–4 Player Matches (`1v1`, `3P FFA`, `4P 2v2 Teams`, `4P FFA`)**:
  - Added full support for **3-player Free-For-All**, **4-player 2v2 Teams** (`Blue + Gold` vs `Red + Purple`), and **4-player Free-For-All**, alongside classic **1v1**, across Solo vs AI skirmishes, Private Rooms, and Public Matchmaking.
  - Added **Gold** and **Purple** playable factions with distinct royal gold & amethyst coats, banners, roofs, and territory borders (`FactionUtility`, `Palette`).
- **Larger Symmetric Multi-Kingdom Islands & River Maps (`IslandTopology`, `DioramaWorldBuilder`)**:
  - **3-Player Maps**: 31-zone 3-fold symmetric island divided by a Y-shaped river with **6 bridges**.
  - **4-Player Maps**: 41-zone 4-fold symmetric island divided by a `+`-shaped cross river with **8 bridges**.
  - Cloned starting wedges symmetrically so timber, stone outcrops, fertile fields, wildlife, fish shoals, and capture distances maintain strict parity between all kingdoms.
- **2v2 Alliances, Spectator Mode & Multi-Faction UI (`GameShellUI`, `FogOfWarSystem`, `SettlementDirector`, `SettlerUnit`)**:
  - **2v2 Team Play**: Allied kingdoms (`Blue + Gold` vs `Red + Purple`) share Fog of War, never engage in friendly fire, and win together once both enemy Town Halls fall. Eliminated teammates seamlessly transition into **Spectator Mode** while their ally fights on.
  - **Main Menu & Multiplayer Lobby**: Added skirmish format/faction selectors on the Title Screen, public **3P FFA**, **4P 2v2**, and **4P FFA** queue buttons, Private Room 2–4P format selectors + **Start Match with AI Fill**, and a dynamic multi-faction Territory Crest HUD.

### Server (`v0.36.0`)
- Added **Public 3P FFA**, **Public 4P 2v2**, and **Public 4P FFA** matchmaking queues, per-match 2–4P dedicated server allocation with token authentication, 64-bit 4-faction fog & snapshot replication, and 2v2 / FFA settlement (`minClientVersion: "0.36.0"`).

## v0.35.2 (2026-12-13)
### Client (`v0.35.2`)
- **Warm East-to-West Moving Sunlight (`SunWeatherController`, `SceneBootstrap`)**:
  - Added a slow, pleasant daytime sun arc sweeping East → West over **`22:00` of match time** (**`11:00` at `2×` game speed**, never entering night), casting shallow diagonal shadows (`22°` early morning → `45°` midday → `22°` golden afternoon) from buildings, units, trees, rocks, and bridges.
- **Drifting Invisible Cloud Shadows (`PC_RPAsset`, `PC_High_RPAsset`, `SunnyIslandTerrain.shader`)**:
  - Enabled URP directional light cookies on **Medium** and **High** quality presets and added `_LIGHT_COOKIES` support to the 3D terrain shader (`0 B/frame` GC, zero visible cloud meshes).
  - Generates a seamless `256×256` directional cloud shadow cookie combining **9 varied cloud formations** — dense irregular cumulus banks, wind-stretched clouds, compact fair-weather puffs, and shallow wispy veils — slowly gliding across the valley.

### Server (`v0.35.0` — Unchanged)
- Multiplayer servers remain at **`v0.35.0`** (`minClientVersion: "0.35.0"`) and are fully compatible with **`v0.35.2`** clients.

## v0.35.1 (2026-12-13)
### Client (`v0.35.1`)
- **Cleaner Dynamic Sandy Footpaths (`TerrainPathWearSystem`)**:
  - Raised the sandy footpath threshold from **4** passes to **20 unit passes** (reaching full sandy depth at **32 passes**) so meadows stay lush and green and only genuinely busy supply/army routes form visible trails.

### Server (`v0.35.0` — Unchanged)
- Multiplayer servers remain at **`v0.35.0`** (`minClientVersion: "0.35.0"`) and are fully compatible with **`v0.35.1`** clients.

## v0.35.0 (2026-12-13)
### Client (`v0.35.0`)
- **Dynamic Sandy Footpaths (`TerrainPathWearSystem`, `SunnyIslandTerrain.shader`, `DioramaWorldBuilder`, `SettlerUnit`)**:
  - Settler foot traffic now naturally wears organic sandy footpaths across the 3D terrain wherever units pass more than **3 times** (`4+` passes), while leaving cobblestone town plazas, bridges, and water untouched.
  - Trails last **3 minutes** (`180s`), automatically reset their 3-minute timer whenever any unit walks that path again, and softly fade back into green meadow grass when unused (`0 B/frame` runtime GC, single `256×256` wear mask).
- **Post-Capture Soldier Guard Fix (`SettlerUnit`)**:
  - Fixed an issue where victorious armies capturing an enemy zone by finishing a Watchtower briefly marched back to their launching tower before returning—soldiers now stay right beside their newly built Watchtower immediately upon victory.

### Server (`v0.35.0`)
- Online PvP multiplayer servers updated to **`v0.35.0`**.

## v0.34.0 (2026-12-13)
### Client (`v0.34.0`)
- **Upgraded 3D Wooden Arch River Bridges (`WoodenBridge.prefab`)**:
  - Replaced basic river spans with a handcrafted 3D arched timber bridge prefab featuring beveled planks, curved stringers and joists, timber pile piers, square newel posts with pyramidal caps, handrails, and bank boulders (`Assets/Resources/Prefabs/World/WoodenBridge.prefab`).
- **Upgraded Stepped Granite Stone Deposits (`StoneDeposit_Large.prefab`, `StoneDeposit_Small.prefab`)**:
  - Added multi-stage stone quarry prefabs (`StoneDepositVisualPrefab`) with bright cut granite blocks and monoliths that chip away as stone is harvested down to flat depleted rubble scars.
- **Faction-Tinted Building Roofs & Upgraded Landmark Prefabs (`TownHall`, `DefenseTower`, `MilitiaGarrison`)**:
  - Baked upgraded 3D prefabs for Town Hall, Watchtower, and Citizen Militia Reserve with crisp faction-colored terracotta tile roofs (`Blue` / `Red`) via `FactionMaterialStyle.FactionRoof`.
- **Hardened Bridge Navigation & Crossing Tests (`SettlerUnit`, `GameplayRegressionTests`)**:
  - Added handrail corridor clamping inside the new bridge width, parallel-bank exit steering to eliminate ping-pong loops, and guaranteed forward progress during stuck recovery, verified by PlayMode crossing tests across all bridges and opposing crowds.

### Server (`v0.34.0`)
- Online PvP multiplayer servers updated to **`v0.34.0`**.

## v0.33.0 (2026-12-13)
### Client (`v0.33.0`)
- **Cleaner 3D Rolling Terrain (`DioramaWorldBuilder`)**:
  - Removed all 3 painted dirt/cobble road strips (`Road_KingsHighway_*`, `Road_Blue*`, `Road_Red*`, along with signposts and milestones) so meadows blend naturally into slopes.
  - Removed all flat green grass patch spots (`GrassKnoll_*`) that were designed for flat terrain, preserving upright 3D grass tufts and wildflower clusters anchored to hilly slopes.
- **10-Minute River Bridge Unlock (`GameConfig`, `DioramaWorldBuilder`, `SettlementDirector`, `TerritorySystem`, `FogOfWarSystem`, `SettlerUnit`, `GameShellUI`)**:
  - River bridges now stay closed during the opening **`10:00` of match time** (**`5:00` real time at `2x` game speed**), letting both kingdoms settle and expand their own side of the valley before cross-river attacks begin.
  - Added a live **`Bridges M:SS`** countdown in the top-center HUD pill and clear bank containment blocking cross-river building, scouting, unit movement, and Militia sieges until the bridges open with construction smoke bursts and a war horn cue.

### Server (`v0.33.0`)
- Online PvP multiplayer servers updated to **`v0.33.0`**.

## v0.32.0 (2026-12-12)
### Client (`v0.32.0`)
- **Stronger Watchtowers & Castle Defense (`GameConfig`, `BuildingInstance`)**:
  - Buffed Watchtowers to **`320 HP`** (up from `180 HP`), **`28` arrow damage** (up from `20`), **`1.45s` fire cooldown** (up from `2.0s`), and **`19.5m` range** (up from `16.0m`), and increased Town Hall defense range to **`21.0m`**.
- **Population-Based Army Limit (`1` Soldier per `2.3` Population)**:
  - Replaced the flat fixed soldier cap with dynamic population scaling (`floor(TotalPopulation / 2.3)`): starting `7` population supports up to `3` Soldiers, growing naturally as Carriers, Builders, Gatherers, Farmers, Hunters, Fishermen, Pathfinders, and Soldiers grow your kingdom.
  - Updated the top-left HUD pill to display **Total Population** alongside your live dynamic `Soldiers / MaxSoldiers` army cap, and wired Barracks training caps, replica status reporting, and Enemy AI strategy to use the live limit.
- **Direct Click-to-Attack on Enemy Militia Reserves & Crossed-Swords Attack Cursor (`ToyIconGenerator`, `BuildPlacementController`, `BuildingInstance`)**:
  - Hovering an explored, bordering enemy **Citizen Militia Reserve** (either in idle mode or while holding `[7] Defense Tower`) switches the mouse cursor to a custom **Crossed-Swords Attack Icon**, displays a pulsing crimson-gold target ring around the garrison, and lets you simply left-click to dispatch idle Soldiers into siege.
  - Increased clickable building hitbox height on taller structures (`MilitiaGarrison`, `DefenseTower`, `TownHall`) for effortless click targeting.

### Server (`v0.32.0`)
- Updated authoritative multiplayer simulation and matchmaking version enforcement to **`v0.32.0`**.

## v0.31.1 (2026-12-12)
### Client (`v0.31.1`)
- **Upgraded Pathfinder's Lodge 3D Model (`PathfinderLodge.prefab`)**:
  - Reworked the Lookout Tower with beveled timber posts, stone footings, a pyramidal spire lookout roof, and heraldic heater shields, alongside an upgraded Cartography Station (`Scripts/UpgradePathfinderLodge.cs`, `Assets/Art/Buildings/PathfinderLodge/`).
- **Upgraded Pathfinder Scout 3D Model (`Pathfinder.prefab`)**:
  - Added a distinct Explorer silhouette and palette featuring a wide-brimmed leather explorer hat with faction band & brass compass badge, warm cream-parchment coat with diagonal bandolier, structured leather pack with bedroll & map scrolls, and a taller lantern-and-pennant guide staff (`Scripts/UpgradePathfinderUnit.cs`, `Assets/Art/Units/Pathfinder/`).
- **Editable Prefab Asset Pipeline & Woodcutter Prefab (`BuildingVisualPrefab`, `UnitVisualPrefab`, `Woodcutter.prefab`)**:
  - Added prefab-first loading in `ToyBuildingFactory` and `ToyUnitFactory` (with automatic C# fallback for unbaked types), `isReadable` safety guards in `ProceduralMeshCombiner`, baked `Woodcutter.prefab`, the `AssetWorkbench.unity` + `BuildingWorkbenchWindow` / ProBuilder editing workflow, and `ProceduralVisualIntegrityTests` validation for baked building and unit prefabs across both factions.

### Server (`v0.31.0` — Unchanged)
- Live dedicated server and matchmaking coordinator remain at `v0.31.0` (`minClientVersion: "0.31.0"`) on `https://sunnysettlers.markeyev.ru` and remain fully compatible with `v0.31.1` clients.

## v0.31.0 (2026-12-10)
### Client (`v0.31.0`)
- **Citizen Militia Reserve (`BuildingType.MilitiaGarrison`, Hotkey `[9]`) Replacing Physical Zone Fences**:
  - Removed all physical perimeter wooden fences, gates, and border movement colliders—eliminating border pathfinding deadlocks across zones and bridges forever.
  - Added the **Citizen Militia Reserve** buildable bellhouse (`10 Wood`, `0 Stone`, `1000 HP`, max 1 per owned zone) requiring real resource delivery and construction time before activating zone protection.
  - While standing intact in an enemy zone, an enemy **Militia Reserve** blocks rival **Watchtower** placement until attackers siege and defeat it (`60s` zone rebuild cooldown after siege/defeat).
  - Animated a swinging bronze bell (`BellPivot`) and 4 child Citizen Militia defenders armed with leather caps, linen tunics, bucklers, and spears (`UnitType.Militia`) that patrol in peace, charge and counter-attack besieging soldiers, and fall visibly (`1` per `250 HP` lost) without adding pathfinding or separation obstacles.
  - Updated 3D studio icon (`Assets/Resources/UI/Icons/militia_garrison.png`), Military tab HUD tile/tooltip, Enemy AI strategy & placement, and PvP network replication.
- **Enemy Watchtower Stone Salvage & Lifecycle Reliability (`SettlementDirector`, `AssaultOperation`)**:
  - Destroying an enemy **Watchtower** during zone assault/capture now salvages the stone spent on that tower (`3 Stone` when complete, or delivered stone under construction) back to the conquering faction, preventing late-game stone starvation.
  - Cached enemy tower salvage stone in `AssaultOperation` so stone rewards always grant even when Unity destroys the fallen tower `GameObject` at end-of-frame before the next director tick.

### Server (`v0.31.0`) — Hosted Only (No GitHub Release Binary)
- **Live Dedicated Server & Coordinator (`SunnySettlers v0.31.0`, `ServerCoordinator v0.31.0`)**:
  - Deployed authoritative Citizen Militia Reserve sieges, zone rebuild cooldowns, and Enemy Tower Stone Salvage simulation and updated `https://sunnysettlers.markeyev.ru` (`35.238.83.2`) to `serverVersion: "0.31.0"`, `minClientVersion: "0.31.0"`.

## v0.30.2 (2026-12-10)
### Client (`v0.30.2`)
- **Collision-Ignore Unstuck Failsafe (> 10 Ticks) (`SettlerUnit`, `GameConfig`)**:
  - Added an FPS-independent `StuckCollisionBypassState` tracker (`0.10s` logical ticks; triggers after `> 10` ticks within `0.45m`) so any unit trapped against fences, buildings, bridge abutments, or unit crowds automatically enters collision-bypass mode (`IsIgnoringCollisions`) until clear of obstacles (min `1.2s`, hard cap `6.0s`).
  - Improved river-bridge approach steering when laterally offset near bridge entries (`bridge.Center` alignment) and prevented idle patrol soldiers from chasing targets inside intact enemy palisades.
  - Preserved the anti-exploit guard so units attacking an enemy-fenced zone cannot phase through enemy palisades from outside.

### Server (`v0.30.2`) — Hosted Only (No GitHub Release Binary)
- **Live Dedicated Server & Coordinator (`SunnySettlers v0.30.2`, `ServerCoordinator v0.30.2`)**:
  - Deployed authoritative unit collision-bypass simulation & bridge recovery fixes and updated `https://sunnysettlers.markeyev.ru` (`35.238.83.2`) to `serverVersion: "0.30.2"`, `minClientVersion: "0.30.2"`.

## v0.30.1 (2026-12-10)
### Client (`v0.30.1`)
- **Option B "Floating Glass & Crest" High-Fidelity Visual Polish (`GameShellUI`, `ToyIconGenerator`, `Palette`, `UiIconStudioRenderer`)**:
  - Upgraded UI containers from flat brownish panels to shaded 9-slice frosted cool-navy glass (`#1B283A` → `#0F1824`) with inner top specular sheen, warm gold/slate/crimson rims, soft drop shadows, and a downward speech-bubble caret on hover tooltips.
  - Added custom painted transparent icons (`title_crest`, `wood`, `stone`, `food`, `army_shield`, `folk`, `woodcutter`, `quarry`, `hunter`, `farm`, `fisher`) and studio-rendered 3D diorama icons (`barracks`, `tower`, `scout`, `fence`, `demolish_axe`).
  - Lifted card hover tooltips cleanly above the `ECONOMY` / `MILITARY & DEFENSE` tabs with single-line concise descriptions and enlarged resource/tile icons.
- **Reworked Main Menu & Modal Overlays (`GameShellUI`, `FogOfWarSystem`, `DioramaCameraController`, `ItchResponsive/index.html`)**:
  - Hid Fog-of-War walls on `GameState.Title` and framed the sunlit Town Hall, roads, deer, and river bridges under a painted heraldic crest, glass title banner, and brushed-gold `PLAY VS AI` command deck.
  - Restyled Pause, PvP Lobby, How-to-Play, Desktop Promo, Victory/Defeat overlays, and the WebGL Fullscreen button to match the frosted glass theme with balanced margins.

### Server (`v0.30.0` — Unchanged)
- Live dedicated server and matchmaking coordinator remain at `v0.30.0` (`minClientVersion: "0.30.0"`) on `https://sunnysettlers.markeyev.ru` and remain compatible with `v0.30.1` clients.

## v0.30.0 (2026-12-10)
### Client (`v0.30.0`)
- **Reworked "Floating Glass & Crest" HUD (`GameShellUI`, `ToyIconGenerator`, `Palette`)**:
  - Replaced the wide top and bottom wooden bars with translucent dark-slate glass pills trimmed in warm gold hairlines, leaving ~90% of the island diorama unobstructed.
  - Added top-left Resource & Population pill (`Wood`, `Stone`, `Food` micro fill bars with gold cap highlights, custom Army shield icon with live green/red `Army Fed` indicator dot, and Villager icon), a sleek top-center Territory Crest tug-of-war pill (`Red Army` sub-pill below), and top-right circular controls (`1x`/`2x` Speed, Pause/Menu, Desktop/WebGL Fullscreen).
- **Compact 2-Tab Builder Menu & Hover Popover**:
  - Organized the build bar into **ECONOMY** (`[1]` Lumber, `[2]` Quarry, `[3]` Hunter, `[4]` Farm, `[5]` Fisher) and **MILITARY & DEFENSE** (`[6]` Barracks, `[7]` Tower, `[8]` Scout, `[9]` Palisade Fence), plus a separated red **Demolish (`[X]`)** axe button.
  - Hotkeys `1–9` remain active from either tab and automatically switch tabs cleanly.
  - Removed cramped inline subtitle clutter from build tiles and added a floating dark-glass hover popover showing cost, built cap, and explicit lock reasons (missing Wood/Stone or zone cap reached), plus visual red cost highlights when unaffordable.
  - Restyled the WebGL Fullscreen button (`Assets/WebGLTemplates/ItchResponsive/index.html`) as a matching circular dark-glass icon button in the top-right corner and tightened `VersionBadge` placement.

### Server (`v0.30.0`) — Hosted Only (No GitHub Release Binary)
- **Live Dedicated Server & Coordinator (`SunnySettlers v0.30.0`, `ServerCoordinator v0.30.0`)**:
  - Updated live dedicated server and coordinator on `https://sunnysettlers.markeyev.ru` (`35.238.83.2`) to `serverVersion: "0.30.0"`, `minClientVersion: "0.30.0"`.

## v0.29.3 (2026-12-10)
### Client (`v0.29.3`)
- **Stuck-Unit Fixes (verified by a 17-minute two-AI stress simulation: 0 stalled units, down from 7+)**:
  - Units wedged between a building and the island edge/coast now detect a 4s stall and hop to the nearest free spot with a clear line toward their goal.
  - Walking around a fenced zone now follows the shortest route around the palisade (visibility-graph path over the exterior ring) instead of pushing into the wall; units leaving a fenced zone use the same routing on the inside.
  - Destinations that fall in river water are moved to the bank (fixes scouts stalling at bridge ends).
  - Units that end up within ~1m of their destination but cannot get closer now count it as arrived (fixes farmers/fishermen idling beside their huts).
- **Smarter Builders**: builders pick construction sites that already have all materials first (then towers, then the nearest), re-check every 3s while waiting, and walk back to their work corner instead of waiting far from the site.

### Server (`v0.29.3`) — Hosted Only (No GitHub Release Binary)
- Dedicated server and coordinator updated to `v0.29.3` (`minClientVersion: "0.29.3"`) on `https://sunnysettlers.markeyev.ru`.

## v0.29.2 (2026-12-09)
### Client (`v0.29.2`)
- **Single Gate per Neighbor Border**: Merged collinear coastline-subdivided Voronoi border segments sharing the same neighbor zone and enforced a strict maximum of 1 gate per dry land neighbor border (`0` gates on coastlines), eliminating multi-gate wall spam.
- **Viking Sharpened-Log Palisade Visuals**: Replaced the short square post-and-rail fence with tightly packed round bark timber logs, lighter freshly-carved sharpened conical tips, a mid-height horizontal binding timber, and stout log gateposts topped by timber lintels and faction shields.
- **Zero-Stuck Perimeter & Mid-Walk Fence Navigation**:
  - Routed units smoothly around exterior fence corners via an offset perimeter ring when approaching a gate on another side.
  - Exempted allied gate corridors (`IsInsideOwnedGateCorridor`) from solid-plank pushback so units crossing at angles never snag on gatepost endpoints.
  - Pushed units clear of planks when a fence spawns mid-walk, reset stale idle patrol targets (`NotifyFenceChangedAround`), and sanitized destinations via `ResolvePointOffFence`.

### Server (`v0.29.2`) — Hosted Only (No GitHub Release Binary)
- **Live Dedicated Server & Coordinator Update (`SunnySettlers v0.29.2`, `ServerCoordinator v0.29.2`)**:
  - Deployed updated authoritative simulation (max-1 gate per neighbor side, Viking palisade collision & perimeter routing, mid-walk push recovery) and updated `ServerCoordinator/version.json` to `serverVersion: "0.29.2"`, `minClientVersion: "0.29.2"` on `https://sunnysettlers.markeyev.ru` (`35.238.83.2`).

## v0.29.1 (2026-12-09)
### Client (`v0.29.1`)
- **Fence Navigation, Seamless Adjacent Zones & Gate Routing (`ZoneFenceSystem.cs`, `SettlerUnit.cs`, `GameConfig.cs`)**:
  - **Seamless shared friendly borders**: Fencing two adjacent owned zones now automatically merges the perimeter by removing the redundant interior shared wall & double-gate corridor (and restores them immediately if one zone's fence is later breached).
  - **Outer-rim & corner gate routing fix**: Fixed two pathfinding edge cases where units in the `0.35m` exterior Voronoi rim (`unitZone == targetZone`) skipped gate routing or cut prematurely toward `gateExit` through a solid wall corner (`pastMidGoingExit`). Widened arched gates (`ZoneFenceGateHalfWidth = 2.0f`), tightened owner fence clearance (`0.30f`), and added smooth corner-slide recovery.
- **Short Capped Square Wooden Posts Visuals (`ZoneFenceSystem.cs`)**:
  - Updated fence construction visuals to short, sturdy square brown wooden posts (`0.24m × 0.72m`) with cornice collars and procedural 4-sided pitched/pointed brown pyramid caps, matching short double wooden rails and capped gate pillars.
- **Soldier Combat & Regeneration Rebalance + HP Bar (`SettlerUnit.cs`, `AssaultOperation.cs`, `GameConfig.cs`)**:
  - Eliminated runaway "Terminator" soldier survival: blocked out-of-combat passive regeneration during any active assault or fence siege AND enforced an `8s` post-damage cooldown (`SoldierRegenDamageCooldownSeconds = 8.0f`) so tower arrow fire prevents healing between shots. Lowered idle regen (`5.0 → 2.5 HP/s`), raised tower arrow damage (`15 → 20`), removed free `+25 HP` healing on winning a tower assault, blocked melee swings across solid fence planks, and added a floating damaged-soldier HP bar (`SoldierHpBar`).
- **Automated Verification**:
  - Verified **42/42** EditMode tests (`GateWaypoint_DoesNotCutThroughSolidCornerWhenUnitIsInOuterRimOrBehindWall`, `SoldierRegenAndTowerBalance_ConstantsPreventTerminatorLoops`), **31/31** PlayMode tests (`AdjacentFriendlyFences_MergeSharedBorderWithoutDoubleWallOrTrap`, `SoldierRegen_PausedAfterTowerArrowDamageAndDuringFenceSiege`), live 3-process Ranked E2E (`e2e-live.js`), and live Chromium WebGL playtest (gathered wood, built Zone (0,0) fence, inspected posts/caps/gates with zero console errors).

### Server (`v0.29.1`) — Hosted Only (No GitHub Release Binary)
- **Live Dedicated Server & Coordinator Update (`SunnySettlers v0.29.1`, `ServerCoordinator v0.29.1`)**:
  - Deployed updated authoritative simulation (merged fence borders, updated gate routing, soldier damage-regen cooldown, tower arrow damage `20`) and updated `ServerCoordinator/version.json` to `serverVersion: "0.29.1"`, `minClientVersion: "0.29.1"` on `https://sunnysettlers.markeyev.ru` (`35.238.83.2`).
  - Verified **5/5** coordinator Node tests (`coordinator.test.js`), live HTTPS `/health`, and live Dedicated Server `-port 7796` smoke execution.

## v0.29.0 (2026-12-09)
### Client (`v0.29.0`)
- **Zone Protection — Wooden Fence with Arched Gates (`ZoneFenceSystem.cs`, `TerritorySystem.cs`, `BuildPlacementController.cs`, `GameShellUI.cs`)**:
  - Added the **`[9] FENCE`** dock tool to fortify any owned zone with an instant perimeter palisade (`8–18 Wood`, scaled by Voronoi zone perimeter) featuring automatic dry-land **arched gates**.
  - Only the owning faction's units can traverse a fenced zone, and only through its gates (with segment & gate clearance collision preventing units from walking through fence planks); all enemy units are blocked from the fenced perimeter.
  - Fences block enemy **`[7] Watchtower`** placement until breached. Fences have `8900 HP` and an attack-rate cap (`111.25 DPS` max, taking `~160s` / `8×` cycles for 4 soldiers and at least `80s` / `4×` cycles even for large squads). Enemy attacks start/refresh a `60s` (`3×` cycle) rebuild cooldown persisting after fence destruction.
  - Clicking an explored adjacent enemy fenced zone (either via **`[9] FENCE`** or idle left-click) dispatches available Soldiers to breach the palisade; idle defenders sally to defend besieged fences and towers engage besiegers in range.
- **Building Footprint Collision Avoidance (`SettlerUnit.cs`, `SettlementDirector.cs`, `GameConfig.cs`)**:
  - Settlers now smoothly steer around (`ComputeBuildingAvoidDirection`) and never walk through completed or under-construction building footprints (`GetBuildingCollisionRadius`), while keeping work corners and front entries unobstructed and rejecting wander points inside buildings or enemy fences.
- **Independent Per-Barracks Soldier Training & Cleaner Top HUD (`BuildingInstance.cs`, `SettlementDirector.cs`, `GameShellUI.cs`)**:
  - Every completed Barracks tracks its own independent `20s` Soldier training timer with upfront army-cap slot reservation (no synchronized cycle resets or wasted `2W+4F` when cap slots fill).
  - Removed the global training status bar under `ARMY` in the top HUD bar; per-Barracks training percentages remain on world hover for your own Barracks only.
- **AI Fortification & Siege Integration (`EnemyAIStrategy.cs`, `EnemyAIController.cs`)**:
  - Added `AIActionKind.BuildZoneFence` so AI fortifies threatened home/frontier zones and dispatches Soldiers to breach enemy fences before attempting Watchtower assaults.
- **Online PvP Fence Sync (`PvPNetworkTypes.cs`, `PvPNetworkController.cs`)**:
  - Added `RequestBuildZoneFenceRpc`, `RequestSiegeZoneFenceRpc`, and `SyncZoneFencesRpc` (`PvPZoneFenceSnapshot`) replication across dedicated matches and live E2E.
- **Automated Verification**:
  - Verified **40/40** EditMode tests (`ZoneFenceAndCollisionTests`, `EnemyAIStrategyTests`), **29/29** PlayMode tests (`ZoneFence_*`, `BuildingCollision_*`, `IndependentBarracks_*`, `AI_Fortifies*`, `PathfinderScouting*`), live 3-process Ranked E2E (`e2e-live.js`), and live Chromium WebGL verification (`[9] FENCE` 10-card dock, top HUD cleanup, zero console errors).

### Server (`v0.29.0`) — Hosted Only (No GitHub Release Binary)
- **Live Dedicated Server & Coordinator Update (`SunnySettlers v0.29.0`, `ServerCoordinator v0.29.0`)**:
  - Deployed authoritative v0.29.0 simulation (Zone Fences, Building Collision, Independent Barracks training, Fence RPCs) and updated `ServerCoordinator/version.json` to `serverVersion: "0.29.0"`, `minClientVersion: "0.29.0"` on `https://sunnysettlers.markeyev.ru` (`35.238.83.2`).
  - Verified **5/5** coordinator Node tests (`coordinator.test.js`), live HTTPS `/health`, and live Dedicated Server binary smoke execution.

## v0.28.1 (2026-12-08)
### Client (`v0.28.1`)
- **WebGL Audio Rate Fix (`MedievalMusicSynthesizer.cs`, `ProceduralSfxSynthesizer.cs`)**:
  - Raised synthesized looping music and ambient sample rates (`SampleRate` and `AmbRate`) from `22050 Hz` to `44100 Hz` to match Unity WebGL's JS Web Audio mixer baseline, eliminating the half-speed/slowed playback issue (`rateAfter: 0.5` → `1.0`) confirmed via Chromium Web Audio instrumentation.
- **WebGL Layout & Automated itch.io Butler Installer (`ItchResponsive/index.html`, `publish-itch.ps1`, `SunnySettlersSceneBuilder.cs`)**:
  - Repositioned the HTML `Fullscreen` button to `top: 78px; left: 12px` so it never overlaps the in-game top-right `PAUSE` button.
  - Updated `publish-itch.ps1` with `-InstallButler` automatic download/extraction of official itch.io `butler.exe` (`v15.32.0`) on Windows (`%LOCALAPPDATA%\SunnySettlers\butler\butler.exe`).
- **Automated Verification**:
  - Verified **32/32** EditMode tests (`ProceduralAudio_LoopingMusicAndAmbients_MatchWebGlSampleRate`), **24/24** PlayMode tests, and live Chromium Web Audio instrumentation (`sr: 44100`, `rate: 1`, `rateAfter: 1` across music, ambients, and SFX).

### Server (`v0.28.0` — Unchanged)
- Live dedicated server and coordinator remain on **`v0.28.0`** at `https://sunnysettlers.markeyev.ru` (`35.238.83.2:8080`, `minClientVersion: "0.27.1"`).

## v0.28.0 (2026-12-08)
### Client (`v0.28.0`)
- **itch.io Browser Edition (Solo vs AI WebGL, `ItchResponsive`, `GameShellUI.cs`)**:
  - Added `UNITY_WEBGL` runtime adaptation with Solo-vs-AI browser gameplay, live HTTPS Ranked Leaderboard viewer, `"ONLINE 1v1 (DESKTOP)"` info modal, hidden desktop quit button, responsive fullscreen template (`Assets/WebGLTemplates/ItchResponsive/index.html` with Gzip + decompression fallback), and browser `PlayerPrefs` persistence (`LocalPlatformService.cs`).
- **Domain HTTPS Switch, Identity, Icon, & FTUE (`RankingTypes.cs`, `ProjectSettings.asset`, `GameShellUI.cs`)**:
  - Updated default coordinator URL to `https://sunnysettlers.markeyev.ru` (auto-migrating `127.0.0.1:8080` and `35.238.83.2:8080` settings), set bundle identifier to `com.sunnysettlersstudio.sunnysettlers`, added custom `512x512` toy-diorama app icon (`Assets/Textures/AppIcon.png`), added a **"HOW TO PLAY"** controls & buildings guide modal on Title and Pause screens, and added a live dedicated-server queue/match counter in the Multiplayer lobby (`MatchmakingClient.cs`).
- **itch.io Distribution & Storefront Tooling (`package-release.ps1`, `publish-itch.ps1`, `Deploy/itch/`)**:
  - Extended release packaging with `.itch.toml` manifests for desktop builds, `SunnySettlers-v0.28.0-webgl.zip`, automated `butler` upload script (`publish-itch.ps1`), storefront cover (`630x500`) & banner (`960x240`) artwork, and ready-to-paste copy (`ITCH_STORE_COPY.md`).
- **Automated Verification**:
  - Verified **31/31** EditMode tests, **24/24** PlayMode tests, live 3-process Ranked E2E (`e2e-live.js`), and live headless Chromium/WebView smoke test of the built WebGL bundle (Title Screen + Solo-vs-AI gameplay rendering).

### Server (`v0.28.0`) — Hosted Only (No GitHub Release Binary)
- **HTTPS Reverse Proxy, Static IP & Public Launch Hardening (`Deploy/gcp/`, `server.js`, `store.js`)**:
  - Promoted `35.238.83.2` to Static IP (`sunnysettlers-ip`), opened `tcp:80,443` (`sunnysettlers-coordinator-https`), and configured Caddy automatic TLS for `https://sunnysettlers.markeyev.ru` (while keeping `:8080` open for legacy `v0.27.x` clients).
  - Added `minClientVersion: "0.27.1"` enforcement (`426 UPDATE_REQUIRED` on older clients), `/api/queue/join` per-IP sliding-window rate limiting (`429 RATE_LIMITED`), `minClientVersion` exposure on `/health`, and control-character/whitespace display-name sanitization.
  - Verified **5/5** `ServerCoordinator` Node tests (`coordinator.test.js`) and live Let's Encrypt HTTPS `/health` (`serverVersion: "0.28.0", minClientVersion: "0.27.1"`).

## v0.27.1 (2026-12-08)
### Client (`v0.27.1`)
- **Non-Blocking PvP State Replication (`PvPNetworkTypes.cs`, `PvPNetworkController.cs`, `MainGame.unity`)**:
  - Switched high-frequency state sync RPCs (`SyncUnitsChunkRpc`, periodic `SyncBuildingsChunkRpc`, `SyncResourcesAndWildlifeRpc`, and `SpawnArrowVisualRpc`) to `RpcDelivery.Unreliable`, chunked under single-packet UDP MTU (`<= 32` units / `<= 24` buildings per RPC) with monotonic sequence numbers (`_unitSnapSeq`, `_buildingSnapSeq`, `_resourceSnapSeq`) and full chunk-mask gating so packet loss drops stale frames instead of triggering head-of-line TCP-like stalls.
  - Tuned periodic snapshot rates (`UnitSnapshotRateHz = 10f`, `BuildingSnapshotRateHz = 2f`) and raised `UnityTransport` packet queue capacity (`m_MaxPacketQueueSize: 512`, `m_MaxPayloadSize: 16384`), while keeping building add/remove mutations (`_buildingsDirty`, start/end sync) reliable with per-client Barracks privacy preserved.
- **Connection Interruption Notice (`GameShellUI.cs`)**:
  - Added a subtle top-center non-blocking `NetStallBanner` (`Connection interrupted (Xs) - waiting for server...`) whenever `SecondsSinceLastServerSnapshot` exceeds `2.5s` during an online client match, clearing immediately when snapshots resume.
- **Automated Verification**:
  - Verified **31/31** EditMode tests (`PvPConfig_UnreliableChunking_StaysUnderMtuAndComputesMasks`), **24/24** PlayMode tests, and live 3-process Ranked E2E (`e2e-live.js`).

### Server (`v0.27.1`) — Hosted Only (No GitHub Release Binary)
- **Headless Audio & Environment Hardening (`ToyAudioManager.cs`, `sunnysettlers-coordinator.service`)**:
  - Bypassed procedural `AudioClip.SetData` synthesis, `AudioListener`, `AudioSource` pooling, and ambient audio polling on headless Dedicated Server (`#if UNITY_SERVER && !UNITY_EDITOR` / `-dedicated-server`).
  - Added `HOME=/opt/sunnysettlers` to [sunnysettlers-coordinator.service](Deploy/gcp/sunnysettlers-coordinator.service) to silence repeated Unity Linux `player prefs` directory warnings during match execution.
  - Verified **4/4** `ServerCoordinator` Node tests (`coordinator.test.js` reading expected `serverVersion` dynamically from `version.json`).

## v0.27.0 (2026-12-08)
### Client (`v0.27.0`)
- **Live GCP Coordinator Default & Dual Version Badge (`RankingTypes.cs`, `MatchmakingClient.cs`, `GameShellUI.cs`, `LocalPlatformService.cs`)**:
  - Updated default matchmaking coordinator endpoint to `http://35.238.83.2:8080` (`sunnysettlers-coord` on GCP) with automatic migration from legacy `127.0.0.1:8080` defaults.
  - Added `/health` version probing and match metadata sync (`SyncMatchMetadataRpc`) so the bottom-right version badge shows `v0.27.0` when Client and Server match and `Client vX.Y.Z · Server vA.B.C` whenever they differ.
- **Automated Verification**:
  - Verified **30/30** EditMode tests, **24/24** PlayMode tests (`VersionBadge_ShowsBothVersions_OnlyWhenServerDiffersFromClient`, `DedicatedE2EClientDriver.cs`), and HTTP/coordinator connectivity.

### Server (`v0.27.0`) — Hosted Only (No GitHub Release Binary)
- **Live Always-Free GCP Deployment (`sunnysettlers-coord`, `Deploy/gcp/`, `.github/workflows/deploy-server.yml`)**:
  - Provisioned `e2-micro` (`us-central1-a`, 1 GB RAM + 1 GB swap, `MAX_CONCURRENT_MATCHES=2`) at `35.238.83.2` with firewall rules `tcp:8080` + `udp:7777-7796` and Ubuntu `SunnySettlers.x86_64` Dedicated Server runtime.
  - Added independent server version tracking (`ServerCoordinator/version.json`), server version reporting on `/health` and queue tickets, and automatic GitHub Actions deployment (`deploy-server.yml` on `server-v*` tags and `ServerCoordinator/**` pushes to `main`).
- **Expanded Coordinator & 3-Process E2E Tests (`coordinator.test.js`, `e2e-live.js`)**:
  - Verified **4/4** `ServerCoordinator` tests and full 3-process Ranked lifecycle (Coordinator + Dedicated Server + 2 headless Clients: matchmaking → token auth → Woodcutter build RPC replication → Ranked no-pause → disconnect forfeit → ELO `1016`/`984` leaderboard).

## v0.26.0 (2026-12-08)
### Public & Ranked 1v1 Matchmaking, Dedicated Server & Single-VM Coordinator
- **Headless Dedicated Server Mode (`PvPNetworkController.cs`, `PvPSessionManager.cs`, `DedicatedServerBootstrap.cs`, `RankingTypes.cs`)**:
  - Generalized `PvPNetworkController` from listen-host (`Host == Blue`) to support true headless 0-local-player Dedicated Servers (`MatchMode.DedicatedServer`, `-dedicated-server` CLI args) where both **Blue** and **Red** are remote clients authenticated via per-match tokens (`AuthenticateSlotRpc`).
  - Enforced per-client Barracks training progress privacy (`ShouldExposeBarracksTrainProgress`), immediate disconnect-forfeit resolution, and Ranked no-pause rules (`RequestTogglePauseRpc` blocked + non-freezing `RANKED MENU (LIVE)` for surrender/settings).
- **Public & Ranked 1v1 Lobby + ELO Leaderboard (`MatchmakingClient.cs`, `GameShellUI.cs`, `LocalPlatformService.cs`)**:
  - Updated Title Screen & Multiplayer Hub with three tabs (**Matchmaking**, **Leaderboard**, **Private Room** — keeping existing Host/Join Relay room codes intact).
  - Supports **Ranked (ELO)** (`1000` start, `K=32`, tiers Wood → Crown), **Public Unranked**, persistent player ID/display name/server URL settings, live ELO delta display on match end, and `v0.26.0 · Ranked` version badge.
- **All-in-One Coordinator & GCP Deployment (`ServerCoordinator/`, `Deploy/gcp/`, `SERVER_HOSTING.md`, `NETWORKING.md`)**:
  - Added zero-dependency Node.js Matchmaker + server-authoritative ELO/Leaderboard service + Dedicated Server UDP process pool (`ServerCoordinator/`), along with idempotent GCP Compute Engine `e2-micro` / `e2-small` provisioning and `systemd` deployment scripts (`Deploy/gcp/`).
- **Automated Verification (`MatchmakingAndDedicatedTests.cs`, `GameplayRegressionTests.cs`, `coordinator.test.js`)**:
  - Verified **3/3** `ServerCoordinator` Node tests, **29/29** Unity EditMode tests, and **23/23** Unity PlayMode tests passing (`0` failures), plus live headless Dedicated Server startup & auto-abort smoke test.

## v0.25.0 (2026-12-08)
### Coastal Builder Fix & Pace-Adaptive Home-Securing AI
- **Coastal / Edge Builder Fix (`BuildingInstance.cs`, `SettlerUnit.cs`)**:
  - Clamped `GetWorkCorner` and `GetFrontEntryPoint` strictly inside walkable island & dry-land margins (`1.55m` coast margin) so builders can always reach every corner of coastal or border buildings (eliminating the `Vector3[]` per-corner allocation too).
  - Assigned distinct starting corners per builder (`_unitSeed % 4`) and added proximity/corner stall recovery (`_stuckTimer >= 1.1s`) so builders adjacent to a construction site immediately resume hammering instead of stalling at zone/island edges.
- **Varied, Home-Securing & Pace-Adaptive AI Rival (`EnemyAIStrategy.cs`, `EnemyAIController.cs`)**:
  - Replaced rigid step-by-step build order with a match-seeded utility scorer (`Balanced`, `WoodlandBuilder`, `StoneFortifier`, `VanguardRaider`) that prioritizes using Home Zone resources first before sprawling outward.
  - Prioritizes securing surrounding Home Zone neighbors (and urgent counter-claims/assaults against encroaching opponents) so the AI Town Hall cannot be sniped by a single attack across an unguarded neighbor.
  - Evaluates neutral zone expansion by staged resource needs: early **Wood** → finite **Stone** → **Food** & **Barracks/Soldier** scaling.
  - Adapts think interval, expansion cadence, and assault timing dynamically to the player's pace (slowing down and holding non-security sprawl when far ahead of a slow player while remaining responsive if challenged).
- **Automated Tests (`EnemyAIStrategyTests.cs`, `GameplayRegressionTests.cs`)**:
  - Verified **25/25 EditMode** and **21/21 PlayMode** tests passing (`0` failures), covering coastal builder completion, adaptive pacing, home-perimeter security, resource staging, and personality variety.

## v0.24.0 (2026-12-08)
### Always-Visible Version Badge & Windows Performance Optimizations
- **Always-Visible Game Version Badge (`GameShellUI.cs`)**:
  - Added a subtle, non-blocking (`raycastTarget = false`) bottom-right `v0.24.0` label across Title, PvP Lobby, HUD, Pause, and Victory/Defeat screens (appending ` · PvP Host` / ` · PvP Client` during online matches).
- **Windows Frame Pacing & Pause Settings (`DisplaySettingsService.cs`, `GameManager.cs`, `GameShellUI.cs`, `QualitySettings.asset`)**:
  - Enabled VSync (`vSyncCount = 1`) by default so the GPU no longer spins uncapped and starves the Windows desktop cursor, with a persistent **`FPS CAP`** selector (`VSYNC`, `60 FPS`, `120 FPS`, `144 FPS`) and **`QUALITY`** selector (`LOW`, `MEDIUM`, `HIGH`) in Pause → Settings.
  - Automatically throttles to `30 FPS` (`vSyncCount = 0`) on the Title screen and when the window loses focus while keeping `Application.runInBackground = true` for PvP matches.
- **URP GPU Tuning & Quality Presets (`PC_RPAsset.asset`, `PC_Renderer.asset`, `PC_Low_*`, `PC_High_*`)**:
  - Tuned Medium PC defaults (`1024` main shadow map, `60 m` shadow distance, Low soft shadows, downsampled after-opaque Low SSAO, and unused additional-light shadows / cookies / layers disabled) alongside `Low` and `High` presets.
- **CPU Hot Paths & Zero-GC Cleanup (`SpatialHashGrid.cs`, `AmbientAnimationSystem.cs`, `SettlementDirector.cs`, `BuildPlacementController.cs`, `PvPNetworkController.cs`, `DioramaWorldBuilder.cs`, `SettlerUnit.cs`)**:
  - Added a 4 m `UnitSpatialGrid` (`O(n)` separation and nearest-enemy queries), throttled hover raycasts (`> 2 px` / `0.1 s`) with dedicated `StoneNodes` tracking, centralized fog/visibility-culled ambient animations for trees/wheat/fish, cached `SettlerUnit` fog zones, pooled PvP snapshot and gameplay scratch buffers, cached HUD/shader strings/IDs, and an `F3` runtime FPS/CPU/GPU overlay (`FrameStatsOverlay.cs`).
- **Performance Benchmarks & Tests (`PERFORMANCE.md`, `PerformanceBudgetTests.cs`, `PerformanceAndSettingsTests.cs`)**:
  - Verified **22/22 EditMode** and **19/19 PlayMode** tests passing (`FrameTime` median `2.20 → 1.91 ms`, loop median `1.990 → 1.669 ms`, `GC.Alloc/frame` `23,754 → 17,178 B` total with `0 B` in core hot paths).

## v0.23.1 (2026-12-07)
### 1v1 PvP & Pathfinder Bug Fixes
- **Pathfinder Scout Border Walking & Reveal Feedback (`FogOfWarSystem.cs`, `SettlerUnit.cs`, `PvPNetworkController.cs`)**:
  - Updated `ComputeBorderVantagePoint` to score reachable candidates directly along the shared `[edgeA, edgeB]` border segment (`2.2m–4.8m` inward) and stopped stall recovery from falling back to `GetZoneCenter`, ensuring scouts always walk right up to unexplored cloud borders across all seeds.
  - Added zone-discovery chime and toast feedback when newly explored zones replicate to the PvP Client.
- **Client Barracks Training Progress & Enemy Privacy (`PvPNetworkTypes.cs`, `PvPNetworkController.cs`, `BuildingInstance.cs`, `BuildPlacementController.cs`)**:
  - Added `TrainProgressByte` replication so the PvP Client's own Red Barracks training percentage appears cleanly on both the top Army HUD and Barracks hover tooltip.
  - Hid opponent Barracks training %, soldier counts, fast dummy spin, and opponent Pathfinder Lodge explored counts from hover inspection (`b.Owner != LocalFaction`), and only transmit Red's training progress from Host to Client.
- **PvP Victory / Defeat Screen Resolution (`PvPNetworkController.cs`)**:
  - Reordered `WinnerFaction` ahead of `MatchPhase`, subscribed `WinnerFaction.OnValueChanged`, and added reliable `NotifyMatchEndedRpc` delivery so winners always see **`KINGDOM VICTORY!`** and defeated players see **`KINGDOM FALLEN`**.
- **Automated Tests (`EconomyAndConfigTests.cs`, `GameplayRegressionTests.cs`)**:
  - Added regression coverage for Pathfinder multi-seed scouting (`1229760989` & `2025`), Barracks training sync/privacy, and `TryResolveClientVictory` (`18/18` EditMode, `14/14` PlayMode).

## v0.23.0 (2026-12-07)
### Online 1v1 PvP via Host / Join by Code
- **Online 1v1 PvP (`PvPSessionManager.cs`, `PvPNetworkController.cs`, `PvPNetworkTypes.cs`, `GameShellUI.cs`)**:
  - Private 1v1 online matches powered by Unity Netcode for GameObjects (`2.14.0`) + Unity Multiplayer Services Relay (`2.5.1`).
  - Host plays **Blue** (authoritative simulation) and shares a **6-character Relay room code**; joining friend plays **Red** across Windows and macOS without port forwarding.
- **Faction-Decoupled Gameplay & PvP Match Rules (`GameManager.cs`, `FogOfWarSystem.cs`, `TerritorySystem.cs`, `DioramaCameraController.cs`, `SettlementDirector.cs`, `BuildPlacementController.cs`)**:
  - Independent per-player camera focus, Fog of War, territory borders, economy HUD, and victory/defeat feedback for both Blue and Red.
  - PvP match speed is locked to **`1x`** with mutual pause/resume (`Esc` / Pause button) and clean disconnect/teardown handling.
- **Map Generation Fix (`DioramaWorldBuilder.cs`)**:
  - Fixed Heartland starter-tree placement angle retry loop so starter zones reliably spawn trees on all seeds.
- **Networking Verification & Tests (`NETWORKING.md`, `EconomyAndConfigTests.cs`)**:
  - Added networking architecture/budget spec (`NETWORKING.md`), EditMode snapshot and fog-bitmask tests, and cross-process live Relay verification (`16/16` EditMode, `12/12` PlayMode).

## v0.22.0 (2026-12-06)
### Cross-Platform Responsive Camera Zoom & Dual Windows + macOS Releases
- **Responsive Zoom In / Zoom Out (`DioramaCameraController.cs`)**:
  - Fixed Unity 6 Input System normalized scroll scaling (`NormalizeScrollDelta` + proportional exponential zoom step) so standard mouse wheels, macOS trackpads, and `+` / `-` (or `=` / Numpad `+/-`) keys zoom smoothly and noticeably.
  - Set zoom range to **`9.5m`** close-up (`MinZoomDistance`) through **`68m`** half-map tactical overview (`MaxZoomDistance`) with dynamic pitch adjustment (`28°` close-up to `52°` zoomed out) and automatic terrain clearance (`+2.2m` above ground).
- **Dual Platform Build Support (`package-release.ps1`, `CLAUDE.md`)**:
  - First dual **Windows 64-bit** (`win64`) and **macOS Universal** (`macos-universal`, Apple Silicon + Intel) release with preserved POSIX executable permissions.
- **Automated Tests (`EconomyAndConfigTests.cs`, `GameplayRegressionTests.cs`, `CaptureViews.cs`)**:
  - Added EditMode math tests, PlayMode scroll/clamp/ground-clearance test, and `zoom_in` / `zoom_out` snapshot presets.

## v0.21.0 (2026-12-06)
### Pathfinder Wilderness Foraging After Full Exploration
- **Wilderness Resource Foraging (`SettlerUnit.cs`, `GameConfig.cs`)**:
  - Once all `25` map zones are explored, the Pathfinder scout leaves the lodge every standard deer-respawn cycle (`46s` — centralized alongside `TreeRegrowDuration = 95s` in `GameConfig`), journeys to a random dry wilderness spot across the island, searches (`4.2s`), and has a **50% chance** to find `1` random `Wood`, `Stone`, or `Food` and physically carry it back to deposit at Town Hall.
- **Cleared Obsolete Lodge Exhausted Alert (`SettlementDirector.cs`)**:
  - Removed the `All zones explored — consider [X] Removing` exhausted alert from `PathfinderLodge` so the lodge remains active unless zone control is lost.
- **Automated Tests (`EconomyAndConfigTests.cs`, `GameplayRegressionTests.cs`)**:
  - Added EditMode and PlayMode coverage verifying respawn timing constants, 50% roll math, alert clearing, river-free forage targeting, and Town Hall resource delivery.

## v0.20.0 (2026-12-06)
### Resource Presence Gating, Per-Zone Food Caps & Zone-Center Building Rotation
- **Strict Active-Resource Gating (`TerritorySystem.cs`)**:
  - Blocked placing `Woodcutter` unless active standing trees (`CountStandingTreesInZone`) exist in that zone, `StoneQuarry` unless remaining stone (`CountRemainingStoneInZone`) exists, `HunterLodge` unless active deer (`CountAliveWildlifeInZone`) exist, `Farm` unless fertile fields exist, and `FishermanHut` unless fish shoals exist.
- **Max 1 Farm / Fisherman's Hut Per Zone (`TerritorySystem.cs`, `EnemyAIController.cs`, `GameConfig.cs`, `GameShellUI.cs`)**:
  - Capped both `Farm` and `FishermanHut` at `1` building per resource zone to prevent single-zone food stacking and encourage territorial expansion; updated Red AI selection and UI card hints accordingly.
- **Automatic Zone-Center Front-Door Orientation (`TerritorySystem.cs`, `SettlementDirector.cs`, `BuildPlacementController.cs`, `BuildingInstance.cs`)**:
  - Rotated all newly placed buildings and the live placement ghost preview so every house's front door (`-Z`) turns directly toward its zone centroid (`ComputeFacingZoneCenterRotation`), and rotated `GetFrontEntryPoint()` / `GetWorkCorner()` along building orientation.
- **Automated Test Coverage (`EconomyAndConfigTests.cs`, `GameplayRegressionTests.cs`, `CaptureViews.cs`)**:
  - Added EditMode unit tests, PlayMode regression tests covering active resource gating, depletion lockouts, 1-per-zone food caps, and front-door rotation, plus the `village` visual capture preset.

## v0.19.2 (2026-12-03)
### Natural Terrain-Seated Buildings & Removal of Artificial Foundations
- **Removed All Artificial Foundations, Plinths & Clearing Pads (`ToyBuildingFactory.cs`)**:
  - Removed `AddHillsidePlinth` across all construction and completed building stages so no circular stone or gravel cylinders appear beneath buildings.
  - Removed all artificial flat ground discs (`CobbleClearing`, `EarthClearing`, `QuarryEarthPad`, `FarmEarthYard`, `ShorePad`, `YardPad`, `FloorGuide`) so structures, stairs, posts, and yard props sit directly on the natural grassy island terrain.
- **Lowest-Corner Hillside Embedding (`DioramaWorldBuilder.cs`, `SettlementDirector.cs`, `BuildPlacementController.cs`)**:
  - Added `DioramaWorldBuilder.SampleBuildingBaseHeight` sampling terrain elevation across the center, inner ring, and wall-corner perimeter (`outerR = max(0.85, footprintRadius * 0.58)`) minus a `0.06m` margin so downhill corners rest solidly on ground while uphill walls naturally embed underground into sloped hillsides with zero floating corners.
  - Applied `SampleBuildingBaseHeight` consistently to Town Hall starter placements, player/AI/assault building spawns, and the live placement preview ghost.

## v0.19.1 (2026-12-03)
### Bridge Navigation, River Estuaries & Seamless Blended Island Terrain
- **Fixed Units & Pathfinders Getting Stuck on Bridges (`SettlerUnit.cs`, `DioramaWorldBuilder.cs`, `FogOfWarSystem.cs`)**:
  - Expanded `BridgeInfo` deck/entry bounds (`HalfWidth = 1.80f`, `HalfLength = 3.95f`, `Blue/RedBankEntry = 4.45m`), disabled lateral crowd separation while crossing (`sepWeight = 0f`), clamped crossing settlers onto bridge deck rails until clearing the destination abutment, and added automatic stall recovery (`_stuckTimer` / `_scoutStallTimer`).
  - Updated `FogOfWarSystem.ComputeBorderVantagePoint` to exclude river channels and bridges (`|GetRiverSignedDistance| < 3.4m`) and prefer the scout's current riverbank first so Pathfinders never wedge on bridge approaches.
- **Borderless Natural Riverbanks & Smooth Ocean Estuaries (`DioramaWorldBuilder.cs`, `ToyTerrainMeshFactory.cs`)**:
  - Clipped river geometry strictly to each curved bay/coastline (`[sMin, sMax]`), submerged the riverbed liner cleanly beneath banks, tapered water edges into terrain (`edgeY = -0.02m`), sloped and flared river mouths softly beneath the `-1.04m` ocean surface (`estuaryT`), and kept reeds/cattails/stones inside dry playable shores.
- **Seamless Blended Terrain Albedo & Hill-Hugging Borders (`ToyTerrainMeshFactory.cs`, `DioramaWorldBuilder.cs`, `TerritorySystem.cs`)**:
  - Replaced discrete 3-submesh triangle classification with a single high-resolution sculpted terrain mesh (`gridRes = 112`) textured by a `1024×1024` bilinearly filtered procedural albedo map (`CreateOrganicIslandAlbedoTexture`) smoothly blending wet seabed sand, coastal beach sand, riverbank pebbles/silt, meadow grass, olive highland peaks, steep rock slopes, and micro-grain with zero sawtooth breaks.
  - Subdivided Voronoi border segments every `3.0m` with crest-clamped elevation (`AddVoronoiPolygonBorders`) so territory strips remain cleanly visible across hilly terrain.

## v0.19.0 (2026-12-02)
### Organic 180°-Symmetric Island, Voronoi Zones & 3D Rolling Hills
- **Random 180° Point-Symmetric Organic Coastline (`IslandTopology.cs`, `ToyTerrainMeshFactory.cs`)**:
  - Replaced the flat square plinth island with a seeded organic coastal contour spanning bays and peninsulas (`~50m–80m` radii) around a rotated SW–NE battle axis using even Fourier harmonics so `r(theta + pi) == r(theta)` gives Blue and Red an identical coastline, beach shelf, shoals, and offshore islets.
- **25 Irregular Mirrored Voronoi Polygon Zones (`IslandTopology.cs`, `TerritorySystem.cs`, `FogOfWarSystem.cs`)**:
  - Replaced the `5×5` square grid with `25` irregular Lloyd-relaxed Voronoi cells (`Site[4-x, 4-y] == -Site[x, y]`), guaranteeing exact `180°` Blue/Red parity across polygon areas, neighbor adjacency graphs, and BFS hop distances from both Town Halls (`BlueTownHallPos`, `RedTownHallPos`).
  - Rebuilt zone territory borders as hill-draped polygonal frontier strips/posts (`AddVoronoiPolygonBorders`), and built per-zone polygonal cumulus Fog of War clouds (`CreatePolygonFogTileMesh`) with Voronoi neighbor scouting and shared-edge Pathfinder vantage points.
- **Sculpted 3D Relief, Building Plinths & Grounding (`DioramaWorldBuilder.cs`, `ToyBuildingFactory.cs`, `BuildPlacementController.cs`, `SettlerUnit.cs`, `WildlifeAgent.cs`, `FertileFieldNode.cs`, `SettlementDirector.cs`, `EnemyAIController.cs`, `DioramaCameraController.cs`, `MAP_GENERATION_BALANCE.md`)**:
  - Sculpted 3-submesh 3D rolling hill terrain (meadow grass, highland olive grass, sandy coast/banks) paired with terrain `MeshCollider` picking, curved bridge arches (`SampleWalkHeight`), gentle buildable zone centroid terraces (`25 / 25` buildable zones), `28°` slope validation, and tapered stone/earth hillside plinth skirts so buildings sit naturally on slopes without floating.
  - Preserved strict `180°` Blue/Red resource parity across all rocky highlands, stone deposits, forests, deer, and wheat fields, plus balanced `5` river bridges and full settler/wildlife terrain grounding.

## v0.18.1 (2026-12-01)
### Zone Capture Border & Worker Fixes + Performance Optimization
- **Fixed Stale Red Zone Borders & Triangle Accumulation (`TerritorySystem.cs`)**:
  - Detached and deactivated old `_borderVisualRoot` children immediately before calling `Destroy(...)` in `RebuildBorderMarkers()` so deferred-destroy border meshes from prior frames are never re-merged by `ProceduralMeshCombiner.CombineStaticHierarchy`—ensuring captured zones switch cleanly to Blue borders and total border triangles stay bounded (`3,792` tris across all `25` zones even after `35+` rebuilds).
  - Replaced high-poly border post `Cylinder` and finial `Sphere` primitives with compact low-poly `Cube` posts and rotated diamond finials (~97% fewer border vertices).
- **Fixed Orphaned Enemy Workers on Zone Capture (`SettlementDirector.cs`)**:
  - Extracted `ReleaseSpecialistUnitsForBuilding` and invoked it across both `TryDemolishBuilding` and `CheckTerritoryCaptureAfterTower`, releasing bound enemy specialist workers (`Gatherer`, `Hunter`, `Farmer`, `Fisherman`, `Pathfinder`) with a smoke puff and clearing any unfinished enemy buildings/blueprints inside newly captured zones.
- **Rendering & CPU Optimizations (`FogOfWarSystem.cs`, `DioramaWorldBuilder.cs`, `BuildPlacementController.cs`, `SettlerUnit.cs`, `BuildingInstance.cs`)**:
  - Tuned `CreateFogCloudTileMesh` (`n = 13`, `13` cumulus puffs, `4 × 8` dome resolution) and replaced high-poly sphere primitives on meadow flower blooms and shrub berries with rotated faceted cubes.
  - Cached UI `PointerEventData` / `RaycastResult` lists and replaced `Physics.RaycastAll` with `Physics.RaycastNonAlloc` in `BuildPlacementController`, disabled `ToyUnitAnimator` updates on fog-hidden units (`SettlerUnit.SetFogVisible`), and short-circuited `BuildingInstance.Update()` for fogged buildings.

## v0.18.0 (2026-12-01)
### Siege Defender Lock, Two-Tier Building Alerts & Late-Game Economy Balance
- **Locked Assault Defender Rosters (`AssaultOperation.cs`, `SettlementDirector.cs`, `SettlerUnit.cs`)**:
  - Snapshotted the defending kingdom's garrison strictly at the moment an `AssaultOperation` launches; newly trained Barracks soldiers no longer reinforce active sieges mid-fight or pull attackers off Enemy Tower demolition.
  - Updated idle/post-assault soldier targeting and guard-post selection (`HasActiveAssaultInZone`) so fresh recruits rally at peaceful posts rather than wandering into besieged zones.
- **Two-Tier Building Status Badges (`GameTypes.cs`, `Palette.cs`, `TerritorySystem.cs`, `BuildingInstance.cs`, `SettlementDirector.cs`, `BuildPlacementController.cs`)**:
  - Added `BuildingAlertKind` (`None`, `Exhausted`, `WaitingRespawn`): **Pathfinder's Lodge** displays the red-gold **`!`** alert badge once all `25 / 25` map zones are explored (`Consider [X] Removing`).
  - Added a cerulean-blue & golden-sand **Hourglass medallion (`WaitingRespawn`)** floating gently above **Woodcutters** waiting for chopped trees to regrow and **Hunter's Lodges** waiting for deer to respawn, with matching `[Waiting]` hover inspection text and `CountStandingTreesInZone` / `CountAliveWildlifeInZone` helpers.
- **Food & Wood Economy Rebalance, Upkeep & Storage Cap (`GameConfig.cs`, `ResourceNode.cs`, `WildlifeAgent.cs`, `SettlerUnit.cs`, `SettlementDirector.cs`, `GameShellUI.cs`, `EnemyAIController.cs`, `MAP_GENERATION_BALANCE.md`)**:
  - Balanced resource yields and regeneration: `2` logs per tree (`95s` regrow, `5.2s` chop), `1 Food` per trip from Hunters (`46s` base deer respawn), Farmers (`10.5s` harvest), and Fishermen (`9.5s` wait), plus capped `5×5` river fish zones at `2`.
  - Tuned Wood sinks (`StoneQuarry 3W`, `HunterLodge 3W`, `FishermanHut 3W`, `Farm 4W`, `Barracks 4W/2S`, `DefenseTower 4W/3S`, Soldiers `4F + 2W`), added `30s` standing-army Food upkeep (`ceil(soldiers * 0.5)`, pausing passive healing when unfed), added a territory-scaled storage cap (`min(80, 20 + 5 * occupiedZones)`), and updated top-bar HUD chips to show `stored/cap`.

## v0.17.0 (2026-12-01)
### Fog of War, Pathfinder's Lodge, Frontier Border Scouting & Occupied-Zone Building Caps
- **Per-Faction Fog of War (`FogOfWarSystem.cs`, `TerritorySystem.cs`, `BuildingInstance.cs`, `SettlerUnit.cs`, `FloatingFeedback.cs`, `ToyAudioManager.cs`, `BuildPlacementController.cs`, `SceneBootstrap.cs`)**:
  - Both kingdoms begin with only their Heartland zone explored (`1 / 25` zones); all other zones start hidden under undulating, scalloped cumulus cloud blankets (`CreateFogCloudTileMesh`).
  - Enemy buildings, units, territory border colors, floating popups, bursts, and 3D sounds inside unexplored zones are concealed from Blue until explored, and hover inspection masks unexplored tiles until scouted.
  - Neither kingdom may place buildings or launch assaults inside unexplored fogged zones; Defense Tower completion also lifts fog on its zone.
- **Pathfinder's Lodge & Border-Scouting Pathfinder (`GameTypes.cs`, `GameConfig.cs`, `ToyBuildingFactory.cs`, `ToyUnitFactory.cs`, `ToyUnitAnimator.cs`, `ToyIconGenerator.cs`, `SettlerUnit.cs`)**:
  - Added `[8] Pathfinder's Lodge` (`2W / 0S`, `6s` build time, wooden lookout tower, ladder, cartographer map table, waypost, lantern) — 100% timber structure capped strictly at `1` per kingdom.
  - Completing the Lodge deploys an autonomous **Pathfinder** scout (moss cloak, feathered bycocket hat, parchment pack, walking staff, brass spyglass) who hikes to explored border edges (`3.4m` inside clear meadow), performs the border-investigation spyglass animation (`UnitActionAnim.ScoutInvestigate`, `6.5s`), and lifts Fog of War zone by zone (`PlayZoneDiscovered` chime + reveal dissipation).
- **Per-Building-Type Global Cap & AI Parity (`GameConfig.cs`, `TerritorySystem.cs`, `SettlementDirector.cs`, `GameShellUI.cs`, `EnemyAIController.cs`, `MAP_GENERATION_BALANCE.md`)**:
  - `Pathfinder's Lodge` is capped globally at `1` regardless of expansion; every other buildable building type (`Woodcutter`, `StoneQuarry`, `HunterLodge`, `Farm`, `FishermanHut`, `Barracks`, `DefenseTower`) is capped per kingdom at its current occupied zone count (`Heartland + controlled Defense Tower zones`).
  - Widened the Build Dock to 9 cards with live `built/cap` counters and dimming when capped, and upgraded `EnemyAIController` to obey exact Fog of War and building-cap parity while building a Pathfinder's Lodge early.

## v0.16.0 (2026-11-29)
### Performance Optimization, Prop Fix, Resource Scarcity Formula, Rare Bridge Fish & Fair Competitive AI
- **Major Rendering & CPU Optimization (`ProceduralMeshCombiner.cs`, `ToyBuildingFactory.cs`, `ToyUnitFactory.cs`, `DioramaWorldBuilder.cs`, `ResourceNode.cs`, `WildlifeAgent.cs`, `TerritorySystem.cs`, `FertileFieldNode.cs`, `PC_RPAsset.asset`, `GameShellUI.cs`, `BuildPlacementController.cs`)**:
  - Built static mesh batching (`ProceduralMeshCombiner`) merging static child renderers sharing identical material & shadow state into tracked runtime meshes across all building stages (excluding animated pivots & particle systems), unit joints/tools/cargo, coastal islets, river/bridge/road/cliff/forest decor, territory borders, fields, trees, stone outcrops, and deer — cutting per-building `Stage3Complete` renderers from `87–206` down to `12–22` (~88–90% reduction), cutting unit renderers by ~45–50%, achieving `InvalidMeshes = 0`, `ChildColliders = 0`, and `~226 FPS` (`4.42 ms` frame time) in Play Mode.
  - Turned off unnecessary shadow casting on ground pads, road ribbons, organic clearings, terrain knolls, flowers, tiny eye/strap/rope details, and borders; reduced URP shadow cascades (`4 -> 2`), shadow distance (`120 -> 95`), soft shadow quality (`High -> Medium`), and disabled redundant depth/opaque render textures.
  - Quantized tree/rock variation seeds (`% 8`) for high `MeshCache` reuse, disabled `Update()` on static Stone outcrops, eliminated per-frame HUD `.text` allocations via dirty checking, and replaced `Physics.RaycastAll` with `Physics.RaycastNonAlloc`.
- **Fixed Blinking Town Hall Crate & Prop Coplanar Overlaps (`ToyBuildingFactory.cs`)**:
  - Adjusted `AddCrate` trim bands (`±0.165`) and proud `CrateLid` (`+0.229`) to eliminate coplanar Z-fighting on the wooden crate beside the Town Hall, and resolved coplanar overlaps on `AddWoodenSupplyCart`, window mullions, belfry corner trim, and blueprint/framing beams.
- **Rare Bridge Fish & Map-Size-Driven Resource Scarcity Formula (`GameConfig.cs`, `DioramaWorldBuilder.cs`, `MAP_GENERATION_BALANCE.md`)**:
  - Added `GameConfig.ComputeMapResourceBudget(gridCount)` scaling total Stone, Trees, Deer, Fish Shoals, and Fertile Wheat Fields from total map zone count (`Z = 25`), cutting total Stone by ~57% (`108–118` across `7` rocky zones, with only `10` Stone & `4` starter trees in each Heartland) and tuning wood (`~60` trees, `65s` regrow), wildlife (`34s` base respawn), and fertile fields (`1` mirrored pair) so territory expansion and frontier/center control (`24–26` Stone in `(2,2)`) decide matches.
  - Updated `BuildFishShoals` to prioritize calm unbridged river zones (`BridgeFishRareChance = 0.15`), keeping bridge-debuffed fish shoals genuinely rare (`3/20` seeds, `3/43` shoals in 20-seed audit).
- **Equalized Armies & Competitive Enemy AI (`GameConfig.cs`, `EnemyAIController.cs`)**:
  - Removed all artificial Red AI handicaps (`MaxRedSoldiers = 8`, `RedSoldierTrainDuration = 20s`, `RedMaxAssaultSquadSize = 8`) for exact military parity with Blue.
  - Upgraded `EnemyAIController` to score zones by craft bonuses (dense woods, open-sun farms, calm unbridged fishing, highest remaining stone), scale to 2 Barracks and full `8`-soldier armies, expand proactively toward Stone/Unlimited Food/Center, and launch decisive multi-soldier frontier assaults.

## v0.15.0 (2026-11-29)
### Architecture, Material Truth & Character Polish — Ancient Shapes, Door Fix & Charming Medieval Units
- **Fixed Town Hall & Portal Z-Fighting (`ToyBuildingFactory.cs`)**:
  - Updated `AddSculptedArchedPortal` and `AddMedievalWindow` with strictly offset depth layers (arch surround, shadow doorway backing, oak plank door, wrought-iron straps, brass ring handle) completely eliminating wood/stone doorway flickering on the Town Hall and all other buildings.
- **Material-Aligned, Organic Ancient Building Designs (`ToyBuildingFactory.cs`, `MedievalBuildingMeshFactory.cs`, `Palette.cs`)**:
  - Replaced uniform rectangular grey stone slabs across buildings with organic packed-earth / cobblestone clearings (`CreateOrganicDirtPadMesh`) so structures blend naturally into meadow grass with compact, non-boxy footprints.
  - **0 Stone Buildings (`Woodcutter` 2W, `StoneQuarry` 2W)**: Built **100% from Wood** with zero stone foundations, walls, or stone chimneys — featuring rough log cabins, wooden ridge smoke louvers, curved woodshed lean-tos, open oak quarry carpenter pavilions (`"rough_boards"`), wooden skids holding raw/cut output stones, spoked crane treadwheels, woven `"wattle_fence"` pens, and wooden `Stage1`/`Stage2` construction models.
  - **1 Stone Cottages (`HunterLodge` 2W 1S, `FishermanHut` 2W 1S, `Farm` 3W 1S)**: Built primarily of wattle-and-daub plaster, oak framing, thick **organically rounded golden reed-thatch** (`CreateRoundedThatchRoofMesh`), or weathered plank stilt decks (`FishermanHut`), using only modest fieldstone hearths, cobbles, or corner footing rocks.
  - **2 Stone Keep (`Barracks` 3W 2S)** & **3 Stone Keep (`DefenseTower` 2W 3S)**: Balanced ashlar lower keep + overhanging timber guard loft on `Barracks`, and rebuilt `DefenseTower` as an **authentic round/decagonal battered stone tower** (`CreateRoundTowerShaftMesh`) topped with a **2-Wood overhanging timber hoarding gallery** (`CreateWoodenHoardingGalleryMesh`) and bell-cast conical terracotta spire (`CreateConicalTurretRoofMesh`).
  - **Asymmetrical Ancient Guildhall (`TownHall`)**: Redesigned with an asymmetrical L-shaped courtyard silhouette pairing the half-timbered guildhall & octagonal belfry with a **round corner stone stair-turret** (`CreateRoundTowerShaftMesh` + `CreateConicalTurretRoofMesh`).
- **Genuine Cute-Yet-Realistic Medieval Units (`MedievalUnitMeshFactory.cs`, `ToyUnitFactory.cs`, `ToyUnitAnimator.cs`, `Palette.cs`)**:
  - Replaced boxy footwear and straight cylindrical arms with **smooth Z-lofted rounded medieval turnshoe boots**, **organically curved natural arms** (`CreateArmSleeveMesh`), tailored neck collars/scarves (`CreateNeckCowlCollarMesh`), floppy wool carpenter beret (`CreateCraftsmanBeretMesh`), steel Knight gorget, warm dual-catchlight eyes, and subtle smiles (`CreateSmileMesh`).
  - Replaced bright plastic paint with natural linen/wool/leather fabrics (`WoolCream`, `WoolBrown`, `LinenUnbleached`, `WoolForest`) paired with royal medieval heraldry (`HeraldicBlue`, `HeraldicRed`).

## v0.14.0 (2026-11-29)
### Art & Models — Complete Medieval Architectural & Character Visual Overhaul
- **Procedural Architectural Mesh Library (`MedievalBuildingMeshFactory.cs`, `Palette.cs`)**:
  - Upgraded procedural PBR pattern textures from `128x128` to **`256x256`** and added medieval architectural, armor, and textile patterns (`timber_beam`, `plaster`, `terracotta_tiles`, `slate_shingles`, `thatch`, `cedar_shakes`, `chainmail`, `leather`, `wicker`, `wrought_iron`) alongside warm medieval oak, lime plaster, slate, bronze, and wool tones.
  - Built sculpted procedural architectural meshes: battered stone plinths, bell-cast pitched gable roofs with eaves soffits, flush triangular gable walls, crossed oak bargeboards, ceramic/timber ridge caps, 4- and 8-sided bell-cast spires, arched stone portals with individual voussoir stones & keystones, recessed oak plank doors, carved jetty & battlement corbels, tapered stone hearth chimneys, staved oak barrels, spoked wagon wheels, clinker river skiffs, waving double-sided swallowtail banners, bowed heater shields, a bronze town bell, tied hourglass wheat sheaves, forged blacksmith anvils, cast-iron cauldrons, and wicker fish traps.
- **Rebuilt All 8 Medieval Buildings, Construction Stages & Assault Sites (`ToyBuildingFactory.cs`)**:
  - **Town Hall**: Two-story half-timbered Tudor guildhall on battered ashlar stonework with grand arched portal, lanterned steps, corbel-supported jetty, four roof dormers, vertical heraldic banners, octagonal belfry with suspended bronze bell, stepped hearth chimney, spoked supply cart, barrels, crates, and waving pennant.
  - **Woodcutter**: Interlocking round-log forester's cabin with cedar-shake gable roof, covered cordwood woodshed, sawhorse with beam, and chopping block with embedded bearded felling axe.
  - **Stone Quarry**: Ashlar stone workshop with corner quoins, arched doorway, dark slate roof, forge chimney, raw granite boulder, dressed beveled blocks, and animated timber swivel crane with spoked windlass wheel hoisting a cut block.
  - **Hunter's Lodge**: Half-timbered cottage with moss-touched cedar roof, stag-head & forked-antler trophy above an arched oak door, straw archery butt with stuck arrows, leather tanning rack, and cobble hearth cauldron.
  - **Farm**: Half-timbered threshing barn with arched carriage doors, thick golden reed-thatch roof, hayloft pulley hoisting a wheat sheaf, open wagon lean-to with stacked sheaves, and two-wheeled wooden grain cart.
  - **Fisherman's Hut**: Timber-piling plank pier cottage with teal-slate roof, porch lantern, planked river skiff on cradles with oars, drying rack with sculpted river trout, wicker fish traps, and salt barrels.
  - **Barracks**: Fortified ashlar keep with arched portcullis gatehouse, wall heater shields, jettied slate guard loft & dormer, striped training awning, blacksmith anvil, broadsword weapon rack, and armored kettle-helmed training dummy.
  - **Defense Tower**: Battered keep with 4 tapered corner buttresses, corner quoins, arrow slits, heraldic wall shields, 12 carved machicolation corbels, beveled stone merlons, timber turret posts, and flared 4-sided terracotta watch spire.
  - Upgraded **Stage0–Stage2 construction** (chamfered survey stakes, battered stone footings with dressed stone & rough logs, full A-frame timber roof trusses with knee braces and ladder) and **Assault Site** (rock cairn planted with two crossed arming broadswords).
- **Rebuilt All 7 Unit Types / 8 Visual Roles (`MedievalUnitMeshFactory.cs`, `ToyUnitFactory.cs`)**:
  - Replaced wooden peg-doll primitives with sculpted stylized medieval humanoid proportions (`~1.30–1.38m`): tapered faces with sculpted nose bridge & expressive catchlight eyes, distinct hairstyles & beards, belted flared medieval tunics, rolled-cuff sleeves, sculpted hands, dark hose legs, and cuffed leather turnshoe boots.
  - Tailored distinct headgear, attire, cargo, and sculpted tools for every vocation: **Carrier** (cloth hood, capelet, wicker pack-basket, lashed log bundles / ashlar blocks / wicker food baskets), **Builder** (linen-and-ochre craftsman cap, leather apron, forged hammer & wooden bow saw), **Woodcutter** (burgundy wool hood, full beard, bearded felling axe), **Stonemason** (iron quarry skullcap with brass badge, full beard, twin-point pickaxe), **Hunter** (forest cloak, feathered bycocket hat, back quiver with arrows, yew recurve bow), **Farmer** (drooping straw harvest hat with faction ribbon, linen apron, crescent steel scythe, carried wheat sheaf), **Fisherman** (yellow oilskin hat, silver beard, wicker creel, curved hazelwood fishing rod & bobber, carried trout), and **Soldier** (kettle helmet with team crest plume, steel breastplate & layered pauldrons over chainmail sleeves, bowed heater shield, and diamond-section arming broadsword).

## v0.13.0 (2026-11-28)
### Audio — Complete Activity Foley, Distance Attenuation, Nature Ambience & Combat-Silent Medieval Music
- **Calm D Dorian Medieval Music & Combat Silence (`MedievalMusicSynthesizer.cs`, `ToyAudioManager.cs`, `SettlementDirector.cs`)**:
  - Added a seamless 16-bar (`~43.6s`) D Dorian composition synthesized with ancient period instruments: plucked **Medieval Lute/Harp** arpeggios, expressive **Wooden Recorder/Flute** melody, and soft bowed **Vielle** open-fifth drone with circular hall reverb.
  - Added real-time combat tracking (`IsCombatActive`, `CombatCenter`, `ActiveFighterCount`): whenever any fight or siege is active, medieval music swiftly fades to **complete silence (`0.0000`)**, resuming gently only after battle ends.
- **Complete 3D Activity & Combat Foley (`ProceduralSfxSynthesizer.cs`, `SettlerUnit.cs`, `BuildingInstance.cs`, `ResourceNode.cs`, `WildlifeAgent.cs`)**:
  - Combat cues: 3 steel **sword clash** variations, **shield parry**, 3 vocal formant-synthesized **war screams**, **soldier defeat**, **siege impact**, **building collapse**, and a spatially anchored **battle skirmish ambiance** loop during multi-soldier fights.
  - Craft & Gathering cues: **builder hammer** (2 variations), **wood saw**, **woodcutter axe chop**, **tree falling** creak & thud, **pickaxe mining**, **stone crumble** on depletion, **hunting bow twang** & **arrow hit**, **farmer scythe-and-wheat swish**, **fishing cast** rod-whip & bobber plop, **fishing reel** river splash, and **carrier delivery** cues.
- **Peaceful Nature Soundscape & Camera Distance Attenuation (`ToyAudioManager.cs`, `DioramaWorldBuilder.cs`, `DioramaCameraController.cs`)**:
  - Anchored seamless 3D **flowing river** (`RiverAmbientSource`) and density-scaled **wind in tree leaves** (`ForestWindSource`) loops to the river point and forest closest to camera focus, alongside peaceful woodland **bird chirps** (robin, finch trill, thrush).
  - Configured all `21` 3D spatial sources with `spatialBlend = 1.0` and a custom distance rolloff curve (`minDistance = 10m`, `maxDistance = 85m`): `1.00` right above a source (`<= 22m`), `~0.85` at default height (`32m`), `0.03` far across the island (`78m`), and culled beyond `85m`.

## v0.12.0 (2026-11-28)
### Gameplay, Ecology & Visuals — Fish Shoals, Fertile Fields, Farms, Fishermen & Realistic Deer
- **Sparse Deer, Rare Fish Shoals & Rare Fertile Wheat Fields (`DioramaWorldBuilder.cs`, `MAP_GENERATION_BALANCE.md`)**:
  - Kept `2` starter Deer in each Heartland (`(0,0)` & `(4,4)`) while limiting wild Deer across the island to `2–4` random neutral zones (`BlueSideDeer == RedSideDeer`).
  - Added `2–4` rare unlimited **River Fish Shoals** (`FishShoalNode.cs`) with animated swimming & leaping silver/gold fish and surface ripples along river channels.
  - Added `2–4` rare unlimited **Fertile Wheat Fields** (`FertileFieldNode.cs`) in `180°`-mirrored riverless, stoneless zones featuring plowed dark loam, split-rail fences, and swaying wheat rows.
- **New Buildings, Workers, Animations & Gathering Modifiers (`GameConfig.cs`, `GameTypes.cs`, `SettlerUnit.cs`, `ToyBuildingFactory.cs`, `ToyUnitFactory.cs`, `ToyUnitAnimator.cs`, `ToyAudioManager.cs`)**:
  - `[4] Farm` (`3W 1S`): Trains an autonomous **Farmer** (straw hat + scythe + crop-sweeping harvest animation + Farm swish SFX + wheat cargo) tending unlimited crops; speed scales inversely with zone trees (`+40% Open Sun` at `0` trees down to `-40% Overgrown` at `>= 10` trees).
  - `[5] Fisherman's Hut` (`2W 1S`): Trains an autonomous **Fisherman** (oilskin hat + creel + fishing rod & animated bobber line + `FishCast -> FishWait -> FishReel` sequence + river splash SFX + fish cargo) catching unlimited river fish from dry banks; zones containing a bridge apply a `-30% Bridge Debuff` (`0.70x`).
  - Updated hotkeys (`[6] Barracks`, `[7] Defense Tower`), expanded the bottom Build Dock to 8 balanced cards (`GameShellUI.cs`, `ToyIconGenerator.cs`), updated AI expansion/food logic (`EnemyAIController.cs`), and added hover inspection tooltips & `!` alert checks (`BuildPlacementController.cs`, `SettlementDirector.cs`).
- **Upgraded Wildlife & River Visuals (`WildlifeAgent.cs`, `ToyTerrainMeshFactory.cs`, `Palette.cs`)**:
  - Rebuilt Deer into sculpted anatomical stags (curved forked antlers) and sleek does with elongated muzzles, cupped twitching ears, dorsal coat shading, white rump patches, and slim jointed hooves.
  - Built fusiform fish meshes with dorsal/pectoral fins, animated forked tail fins, and glare-free river surface shimmer.

## v0.11.0 (2026-11-28)
### Gameplay & UI — Forest Density Modifiers, World Hover Inspector & Resource Alerts
- **Forest Density Speed Buff/Debuff (`GameConfig.cs`, `SettlerUnit.cs`, `WildlifeAgent.cs`, `SettlementDirector.cs`)**:
  - Woodcutting speed, Hunter speed, and wildlife respawn speed now scale with each zone's forest density (`-35% Sparse` `<= 2` trees, `-15% Light` `3–4`, `1.0x Normal` `5–6`, `+20% Lush` `7–9`, `+40% Dense` `>= 10` trees).
  - Build previews (`Woodcutter`, `Hunter's Lodge`, `Defense Tower`) now display each zone's live forest speed modifier before placing.
- **Mouse-Hover World Inspector (`BuildPlacementController.cs`, `GameShellUI.cs`, `ResourceNode.cs`)**:
  - Hovering over any **Stone Deposit** shows remaining Stone in that specific deposit and the zone total.
  - Hovering over any **Blueprint or Under-Construction building** displays its faction, building type, construction stage, delivered Wood/Stone materials, and build completion percentage.
  - Hovering over completed buildings shows live zone resources, active forest speed bonuses, Barracks training progress, HP, or active alert reasons.
- **Unreachable Resource `!` Alert Badge (`BuildingInstance.cs`, `SettlementDirector.cs`)**:
  - Completed `Stone Quarry`, `Woodcutter`, and `Hunter's Lodge` buildings now display a floating, animated gold-and-crimson **`!`** diamond overhead whenever their zone's resources are depleted or unreachable.

## v0.10.0 (2026-11-28)
### World Generation, Balance & Visuals — Procedural Maps, 3D Grass & Harmonized Water
- **Balanced Procedural Map Generation (`DioramaWorldBuilder.cs`, `MAP_GENERATION_BALANCE.md`)**:
  - Added documented generation invariants (`B1`–`B7`) and unique per-match seeds (`DioramaWorldBuilder.CurrentSeed`), automatically rolling a new distinct layout on every match launch or restart while clearing cached meshes/materials (`GameManager.cs`).
  - Randomized river meander direction (`±`), curvature amplitude/frequency/phase (`SampleRiverLat`), all `5` bridge positions within corridor bounds, dynamic road splines (always clamped onto dry land via `KeepOnSideOfRiver`), mirrored rocky highland zones across 4 strategic distance tiers, and `180°` mirrored forests and deer glades.
  - Strictly preserves `24` starter stone per Heartland, exact `BlueSideStone == RedSideStone` parity (`260–272` total map stone), exact `6/6` Heartland trees and `1:1` mirrored forest groves, symmetric deer glades (`0` wet deer), `5/5` navigable bridges, `0` wet road points, and `25/25` unobstructed zone centers.
- **Realistic Meadow Turf, 3D Batched Grass & Harmonized Water (`Palette.cs`, `ToyTerrainMeshFactory.cs`, `DioramaWorldBuilder.cs`)**:
  - Updated meadow colors to natural pastoral sunlit greens (`MeadowGrass`, `MeadowAlt`, `MeadowHighlight`, `HighlandGrass`), refined the `128×128` `"grass"` texture, and added `"grass_blade"` root-to-tip shading.
  - Added `CreateBatchedGrassFieldMesh` rendering ~`1,180` multi-blade double-sided 3D grass tufts (`59,000` vertices across 3 color-tiered draw calls) swaying organically in drifts across open meadows and clear of roads, rivers, plazas, and cliffs.
  - Harmonized river and coastal ocean water hues toward natural alpine-teal (`RiverTurquoise`, `RiverWaterClear`, `OceanShallowClear`, `OceanDeepRich`) to blend seamlessly with stonework, terrain, and foliage.

## v0.9.0 (2026-11-28)
### Visual Overhaul — Sculpted Multi-Species Trees & Translucent Animated Water
- **Sculpted Multi-Species Trees, Shrubs & River Flora (`ResourceNode.cs`, `ToyTerrainMeshFactory.cs`, `Palette.cs`)**:
  - Added dedicated procedural bark (`"bark"`), multi-tone dappled leaf clusters (`"foliage"`), and diagonal evergreen needle spray (`"needles"`) textures plus rooted, tapered curved tree trunks with buttress root flares (`CreateTaperedTrunkMesh`).
  - Replaced cylinder/sphere pines with 4-tier sculpted drooping-bough alpine spruces (`CreatePineBoughTierMesh`), and replaced sphere broadleaf trees with branching oaks and autumn maples/birches featuring 3 angled wooden boughs (`CreateBranchMesh`) and 5 faceted foliage clusters (`CreateCanopyClusterMesh`), complete with subtle live wind sway.
  - Upgraded offshore islet trees to sculpted coastal pine duos, replaced single-sphere `ToyBush` props with multi-cluster `BerryShrub` foliage, and replaced cylinder river sticks with arched 3D reed clumps (`CreateReedClumpMesh`) and cattails along the banks.
- **Translucent, Animated River & Coastal Ocean Water (`DioramaWorldBuilder.cs`, `Palette.cs`)**:
  - Replaced blocky opaque `Stream_*`/`Bank_*` river cubes with a sculpted sandy/pebble channel riverbed (`CreateRiverChannelMesh`) beneath dual-layer translucent scrolling river water (`CreateRiverWaterMesh` `"river_surface"` + `"water_surface"` caustic shimmer) with frothy current edges.
  - Replaced flat opaque `ShallowWater`/`OceanWater` slabs with a deep cobalt seabed, shallow coastal sandy shoal for turquoise shoreline lagoons, dual-layer animated ocean surface + specular caustic shimmer (`CreateWaterPlaneMesh`), and organic lacy coastal & islet surf foam (`CreateCoastalFoamMesh`, `"water_foam"`).

## v0.8.0 (2026-11-28)
### Visual Overhaul — Realistic Stone Structures, Continuous Roads & Organic Foundations
- **Realistic Ashlar Masonry & Fortified Stone Architecture (`ToyBuildingFactory.cs`, `Palette.cs`)**:
  - Upgraded `DefenseTower`, `TownHall`, `Barracks`, `StoneQuarry`, and `HunterLodge` with multi-course dressed stone plinths, staggered corner stone quoins, arched stone doorways with keystones, buttresses, machicolation corbels, crenellated stone merlons, recessed arrow-slit embrasures, stepped stone chimneys, and high-detail procedural ashlar & granite surface textures.
  - Replaced stacked-block Defense Tower turret roofs with a clean 4-sided pyramidal shingle spire, replaced the Hunter's Lodge flat round campfire disc with a sculpted cobble-stone hearth ring, and replaced the solid round Assault Site disc with a sculpted stone cairn and crisp hollow tactical ring.
- **Sculpted Faceted Granite Rocks & Cliffs (`ToyTerrainMeshFactory.cs`, `ResourceNode.cs`, `DioramaWorldBuilder.cs`)**:
  - Created a dedicated procedural static mesh builder generating flat-shaded faceted granite rock formations, feathered organic ground patches, and continuous spline roads with zero colliders and zero extra `MonoBehaviour` scripts.
  - Replaced all stacked cylinder `RockyCliff` formations (`CliffTier1`/`CliffTier2`) with multi-peak craggy granite cliffs and scattered talus scree boulders.
  - Overhauled finite `StoneOutcrop` deposits: removed the round `RubbleBase` cylinder in favor of an irregular gravel quarry floor, angular scree wedges, and 6 interlocking sculpted granite crags that break away progressively as stone is mined down to `0`.
- **Continuous Spline-Extruded Routes & Upgraded Bridges (`DioramaWorldBuilder.cs`)**:
  - Replaced all disconnected stepping-stone oval cylinders (`MainTrail_*`, `BranchTrail`) with continuous Catmull-Rom cambered **cobblestone highways** and **worn country dirt cart tracks** featuring wheel ruts, curbs, and feathered grassy verges connecting both settlements cleanly into the river bridges.
  - Added stone crossroads milestones, wooden signposts, Town Hall cobblestone plazas, upgraded bridge masonry wing-walls and bollards, natural gravel/sand riverbanks, and organic tapered terrain patches eliminating every sharp circular cylinder foundation on highland aprons, limestone shelves, meadows, coastal coves, and islets.

## v0.7.0 (2026-11-28)
### Balance — Competitive Red AI & Center-Map Contests
- **Fair Starting Parity & Stronger AI Army**: Symmetrized both kingdoms (`10 Wood / 9 Stone / 6 Food`, `2` starting Soldiers), raised Red AI cap from `4` to `6` Soldiers (`24s` training vs player `20s`), and increased Red assault squad size from `3` to `5` Soldiers.
- **Strategic, Bridge-Crossing Red AI**:
  - AI reacts cleanly on a `4.5s` cadence, actively expands toward the center ridge (`(2,2)` Heartstone Peak), rocky highlands, and Blue frontier across the river bridges (up to `10` zones).
  - AI scales up to `2` Woodcutters, `2` Hunter's Lodges (when deer zones are held), and `2` Stone Quarries, automatically demolishes depleted quarries, and targets valuable Blue frontier zones.
- **Siege Logistics & Morale Boost**: Sped up Carriers (`6.0`) and Defense Tower construction (`7.5s`) across the `5 × 5` map, and granted victorious assaulting soldiers a `+25 HP` morale heal upon destroying an enemy Defense Tower.

## v0.6.0 (2026-11-28)
### Bug Fixes & Economy Balance
- **Guaranteed Full Stone & Resource Collection**: Fixed an issue where mined Stone sat queued inside the quarry instead of entering your stockpile (and could be permanently lost if you removed a depleted quarry). Gatherers and Hunters now credit Stone, Wood, and Food directly to your kingdom upon returning to their hut, while Carriers still haul construction materials and run visual village errands.
- **100% Stone Refund on Building Removal**: Demolishing any house or Defense Tower (`[X] REMOVE`) now returns **100% of all Stone** invested plus integer half (`50%`) of Wood (`50%W · 100%S`), eliminating soft-locks when Stone runs scarce.
- **Strict Home-Zone-Only Workers**: Each Woodcutter, Stone Quarry, and Hunter's Lodge operates strictly inside the single zone where it was built (`Home zone only`), preventing cross-zone harvesting and validating placement against the zone's live trees, stone, and deer.
- **Balanced Map Resources**: Upgraded Heartland stone (`24` each) and Rocky Highland zones (`20–30` stone each, `0` in meadow/forest zones), added a 2nd starter deer in each Heartland with faster deer respawns (`26s`), and sped up Carriers (`5.2`) across the `5 × 5` map.

## v0.5.0 (2026-11-28)
### Gameplay — River Bridges, Own-Zone Resources & Building Removal
- **Dry-Land Pathing & 5 Wooden Arch Bridges**: Settlers and deer can no longer walk on river water; cross-river marches automatically route over the nearest wooden arch bridge (`5` bridges along the river) and smoothly walk over the bridge arch.
- **Strict Own-Zone-Only Harvesting & Hunting**: Woodcutters, Stonemasons, and Hunters can now only gather trees, finite stone deposits, and deer inside zones your kingdom actually controls — making territory expansion and Defense Tower conquest essential for resources.
- **Remove Buildings & Towers (`[X] REMOVE`) with 50% Integer Refund**: Added a `[X] REMOVE` dock button (`X` or `Delete` hotkey) to demolish any of your houses or Defense Towers (excluding Town Hall), returning integer half (`cost / 2`) of Wood and Stone, cleaning up bound workers (such as Stonemasons on depleted quarries), and releasing removed Defense Tower zones back to Neutral.

## v0.4.0 (2026-11-28)
### Major World & Resource Overhaul
- **3× Bigger Map (`5 × 5 = 25 Zones`, `130m × 130m` playable plateau)**: Expanded island size cleanly from `3 × 3` to `5 × 5` zones (`26m × 26m` each), with zoomed camera bounds (`14m–82m`) and tuned atmospheric haze for wide strategic overviews.
- **Handcrafted Toy Diorama Biomes & Landmarks**:
  - **Winding Turquoise River & 3 Wooden Arch Bridges**: Flows diagonally across the island with foam ripples, sandy banks, reeds, stone abutments, and 3 arched timber bridges.
  - **Rocky Highland Zones**: Distinct highland grass tint, limestone shelves, and stepped granite cliff peaks marking stone-bearing territory.
  - **Forest Glades & Meadow Details**: Clustered pines, round oaks, autumn-gold trees, multi-color wildflowers, hay bales, mossy fallen logs, berry bushes, red-capped toy mushrooms, and branching country trails.
  - **Coastal Scenery**: Sandy coves, rocky outcrops, 4 offshore toy islets (including a glowing Lighthouse Islet), and 3 animated sailboats cruising around the island.
- **Finite, Non-Respawning Strategic Stone (`16–30` per stone zone)**:
  - Stone now exists only in both Heartlands (`18` stone each) and `9` Rocky Highland zones (`16–30` stone each; central Heartstone Peak has `30`). The other `14` meadow/forest zones contain `0` stone.
  - Stone outcrops never respawn once depleted: 6 progressive granite blocks chip away cleanly down to a permanent excavated rubble pad.
  - Stonemasons only harvest stone inside zones your kingdom owns, and building tooltips show exact remaining stone (`N Stone left`) before placing a quarry or claiming a neutral highland zone.

## v0.3.0 (2026-11-28)
### Highlights — Combat Balance, Tower Defense & Fair Pacing
- **Defense Tower & Town Hall Arrow Defense**: Completed Defense Towers (`16m` range) and Town Halls (`17.5m` range) now actively fire arrows (`15` damage every `2.0s`) at invading enemy soldiers inside their zone, giving defenders a meaningful home-turf advantage.
- **No More Hidden Food Starvation**: Town Hall carrier/builder auto-replenishment no longer drains Food needed by Barracks (`Food >= 6` required for extra workers; lost starter carriers `< 2` or builders `< 1` replenish for free).
- **Symmetric Starting Resources & Army**:
  - Added a roaming starter deer inside Blue Heartland Zone `(0,0)` to match Red Zone `(2,2)`.
  - Player begins with `12 Wood / 9 Stone / 6 Food` and `3 Soldiers` (`20s` training time, `8` Soldier cap), while Red begins with `10 Wood / 8 Stone / 5 Food` and `2 Soldiers` (`32s` training time, `4` Soldier cap).
- **Cohesive Defense & Siege Polish**:
  - Map-wide defender rally brings all idle friendly soldiers to defend any invaded zone.
  - Soldiers naturally stage at the frontier Defense Tower and regenerate `+5 HP/s` out of combat while inside friendly zones.
  - Unguarded assault sites are now cleanly canceled and unspent reserved resources refunded if all attacking soldiers fall before the tower finishes.
- **Calmer Red AI & Strategic HUD Readout**:
  - Red waits `20s` before building, builds only `1` Hunter's Lodge, expands calmly up to `3` zones max, waits at least `180s` before attacking, and raids with max `3` soldiers at a time.
  - Top HUD now displays both zone count and live Red army size (`ZONES XvY | RED ARMY: N`).

## v0.2.0 (2026-11-28)
### Features — 9-Zone Map, Tower Sieges & Army Rules
- Divided the island into a `3 × 3` grid of `9` discrete zones (`24m × 24m` each) with visible territory fence borders and max `1 Defense Tower` per zone.
- Restricted expansion to orthogonally adjacent zones.
- Implemented multi-stage enemy zone conquest: soldiers fight defenders -> soldiers destroy the enemy Defense Tower -> Builder raises our Defense Tower -> counter-capture demolition & rebuild if our guards fall before completion.
- Restricted Hunters to hunting only in owned or unowned neutral zones (never enemy zones).
- Updated Barracks soldier training (`3 Food + 1 Wood`, progressive status readout in HUD).

## v0.1.0 (2026-11-28)
### Initial Playable Release
- Handcrafted wooden-toy diorama world in Unity `6000.6.11f1` (URP 3D) with Town Hall + 5 buildable houses (`Woodcutter`, `Stone Quarry`, `Hunter's Lodge`, `Barracks`, `Defense Tower`) and 5 autonomous animated settler types (`Carrier`, `Builder`, `Gatherer`, `Hunter`, `Soldier`).
- Procedural wood/stone UI shell, runtime PCM audio synth, tabletop camera controls, and local Windows 64-bit standalone build (`StandaloneWindows64`).
