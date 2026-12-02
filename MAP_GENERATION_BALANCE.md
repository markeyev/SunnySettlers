# Procedural Map Generation — Balance Requirements & Invariants

Every match in **Sunny Settlers** generates a fresh procedural map (`DioramaWorldBuilder.CurrentSeed`) across the `5 × 5` (`Z = 25` zones, `130m × 130m`) island using a **map-size-driven scarcity budget (`GameConfig.ComputeMapResourceBudget`)** designed so neither kingdom can sit passively in its Heartland—players must expand outward, guard river crossings, and fight for rich frontier & center zones.

---

## Core Seed & Replayability
- **Unique Seed Per Match**: Each new session, `RestartMatch()`, or `ReturnToTitle()` draws a non-repeating `CurrentSeed` (guaranteed different from the previous match seed). `BuildWorld(int? overrideSeed)` accepts an explicit seed for deterministic multi-seed auditing.

---

## Map-Size Resource Budget Formula (`Z = gridCount²`, Default `Z = 25`)
Computed cleanly in `GameConfig.ComputeMapResourceBudget(int gridCount = ZoneGridCount)`:

| Resource | Formula (`Z = gridCount²`) | Value on `5 × 5` (`Z = 25`) | Strategic Purpose |
|---|---|---|---|
| **Starting Treasury** | Fixed symmetrical start | `12W / 6S / 8F` each | Supports initial builders & upkeep without bypassing Stone expansion |
| **Heartland Stone** | `10` per Heartland (`{5, 5}`) | `10` Blue / `10` Red (`20` total) | Covers ~3–4 early structures, forcing early quarry expansion |
| **Neutral Rocky Pairs** | `clamp(round((Z * 0.28 - 3) / 2), 1, 4)` | `2` mirrored pairs + Center Peak `(2,2)` (`7` stone zones total) | Concentrates finite Stone into contested frontier & center highlands |
| **Total Island Stone** | `2*Heartland + 2*Flank(14..16) + 2*Frontier(18..20) + Center(24..26)` | **`108 – 118` Stone** (symmetric halves + `(2,2)`) | Cut by ~57% vs `v0.15`; every Stone node is strategic |
| **Heartland Trees** | `4` mirrored trees per Heartland | `4` Blue / `4` Red (`-15% Light`) | Gives early Wood while rewarding lush frontier forests (`+20% / +40%`) |
| **Target Total Trees** | `clamp(round(Z * 2.4), 24, 160)` (`~6` grove pairs) | **`~44 – 72` Trees** (`|Blue - Red| <= 6`, `2` logs/tree) | Tighter woods (`95s` regrow) create genuine Woodcutter idle windows |
| **Heartland Deer** | `2` dry-land deer per Heartland | `2` Blue / `2` Red (`46s` base respawn) | Steady starter Food (`1` Food/hunt) without flooding late game |
| **Neutral Deer Zones** | `clamp(round(Z * 0.08), 2, 4)` | `2` mirrored zones (`4` wild deer) | Bonus hunting grounds |
| **River Fish Shoals** | `clamp(round(Z * 0.08), 2, max(2, Z / 12))` | `2` zones (quiet river first; bridge fish **`~15%`** rare) | Prized unlimited Food (`1` Food/catch); bridge-debuffed shoals stay rare |
| **Fertile Wheat Fields** | `clamp(round(Z / 25), 1, 2)` mirrored pairs | **`1` pair (`2` open-field zones)** | High-value unlimited Food reward (`1` Food/harvest, `+25% / +40%` open sun) |

---

## Mandatory Balance Invariants (`B1` – `B9`)

### B1. Heartland Economy & Territory Parity
- **Equal Scarce Stone & Starter Resources**: Blue Heartland `(0,0)` and Red Heartland `(4,4)` start with **`10` finite Stone (`{5, 5}`)**, **`12W / 6S / 8F`** stockpile, **`4` guaranteed starter trees**, and **`2` dry-land deer**.
- **Town Hall Clearance**: All resource nodes, cliffs, and river channels remain clear of Town Hall footprints (`>= 7.8m` clearance around `(-52, -52)` and `(+52, +52)`).

### B2. 180° Mirrored Neutral Highland & Stone Parity
- Besides both Heartlands (`2` zones) and Center Peak `(2,2)`, **`2` mirrored neutral pairs** (`4` zones, mirrored via `z' = (4 - x, 4 - y)`) are selected dynamically across 2 strategic tiers:
  1. **Inner/Mid-Flank Pair**: chosen from `{(1,1), (0,2), (2,0), (1,0), (0,1)}` (`14` or `16` Stone each)
  2. **Contested River-Frontier Pair**: chosen from `{(2,1), (1,2), (0,3), (3,0)}` (`18` or `20` Stone each)
  - **Center Zone `(2,2)`**: Always a rocky peak holding **`24` or `26` Stone**—making `(2,2)` the decisive mid-map prize.
- **Strict Parity Invariant**: `BlueSideStone == RedSideStone` (exact symmetry across all non-center zones), `TotalStoneZones == 7`, `18` non-rocky zones contain `0` Stone, and total island stone stays within `[108, 118]`.

### B3. Randomized Winding River & 5 Fair Bridges
- **Analytic River Curve (`SampleRiverLat(s)`)**:
  - Randomizes side (`±1`), baseline lateral offset (`[7.5, 9.6]`), and dual-harmonic meanders, keeping **every zone center on dry land (`>= 5.8m` from water)**.
- **5 Wooden Arch Bridges**:
  - Spawned along `s = {-52, -26, 0, +26, +52}` with jitter and `>= 16m` spacing so armies and workers always have fair cross-river paths.

### B4. Dynamic Road Network
- **King's Cobblestone Highway** links Blue Town Hall -> Center Bridge -> Red Town Hall cleanly on dry land.
- **4 Country Dirt Roads** dynamically route from each Town Hall toward flank bridges with `0` wet road waypoints inside the river.

### B5. Balanced Forests (Wood) & Diverse Food Ecology (Deer, Rare Bridge Fish & Fields)
- **Mirrored Forest Groves**: `6` mirrored grove pairs (`4–6` dense pairs + `3–5` sparser pairs), keeping `|BlueSideTrees - RedSideTrees| <= 6`.
- **Scarce Mirrored Deer**: Both Heartlands keep `2` starter deer (`46s` base respawn), plus `2` mirrored neutral zones (`4` deer, `BlueSideDeer == RedSideDeer`).
- **Rare Bridge Fish Rule (`GameConfig.BridgeFishRareChance = 0.15`)**: Fish Shoal selection prioritizes calm unbridged river zones (`halfInner = ZoneSize * 0.5f - 2.2f`); at most `1` bridge-debuffed (`-30%`) fish zone appears on rare (`~15%`) seeds unless fallback is required.
- **Symmetric Fertile Wheat Fields**: `1` mirrored pair (`2` zones) inside riverless, stoneless zones (`BlueSideFields == RedSideFields`).

### B6. Guaranteed Buildable Zone Centers & Safe Cliffs
- All **`25 / 25` zone centers** stay clear (`>= 3.4m`) of river water, cliffs, trees, and stone deposits.

### B7. Equal Armies & Fair AI Competition
- Blue and Red share identical military limits & training speeds (`MaxSoldiers = 8`, `TrainDuration = 20s`, full up-to-`8` assault squads), with zero artificial AI handicaps.

### B8. Fog of War, Pathfinder Exploration & Per-Building-Type Caps
- **Initial Exploration Parity (`1 / 25` zones)**: Both Blue `(0,0)` and Red `(4,4)` begin with **only their Heartland explored** (`IsZoneExplored == true`); the remaining `24` zones are hidden under cloud fog until scouted.
- **Pathfinder's Lodge (`Max 1` per faction, `2W / 0S`, `6s`)**: Strictly capped at `1` lodge per kingdom regardless of territory size. Completing a lodge spawns an autonomous **Pathfinder** scout who stands on explored frontier borders investigating outward (`6.5s` per zone) to lift fog zone by zone.
- **Zero-Fog Construction & Invasion**: Neither player nor the Red AI may place structures or launch assaults inside unexplored fogged zones; Red uses the exact same Fog of War gates as Blue.
- **Occupied-Zone Building Cap**: Every other buildable building type (`Woodcutter`, `StoneQuarry`, `HunterLodge`, `Farm`, `FishermanHut`, `Barracks`, `DefenseTower`) is capped per faction at that faction's **occupied zone count** (Heartland + owned Defense Tower zones, e.g., `4` occupied zones -> up to `4` of each building type).

### B9. Late-Game Economy Balance & Locked Assault Defenders (`v0.18.0`)
- **Rebalanced Food & Wood Flow**:
  - Woodcutters carry `2` logs/tree at `5.2s` chop duration and `95s` tree regrow; Hunters, Farmers, and Fishermen yield `1 Food` per trip (`46s` base deer respawn, `10.5s` farm cycle, `9.5s` fish wait).
  - Higher-tier Wood sinks (`StoneQuarry 3W`, `HunterLodge 3W`, `FishermanHut 3W`, `Farm 4W`, `Barracks 4W/2S`, `DefenseTower 4W/3S`, Soldiers `4F + 2W`) prevent late-game resource flooding.
  - **Standing Army Food Upkeep (`30s`)**: Each kingdom pays `ceil(soldiers * 0.5)` Food every `30s` (`1F`–`4F`); unfed armies lose passive friendly-zone HP regeneration (`Low Food!`).
  - **Kingdom Storage Cap**: Per-resource capacity scales with territory via `min(80, 20 + 5 * occupiedZones)` (`25` at start -> max `80`).
- **Locked Siege Defender Roster**: When an assault begins on an enemy zone, the defending roster is strictly snapshotted from soldiers already in service at launch—freshly trained Barracks recruits never reinforce active sieges.

### B10. Organic Point-Symmetric Island, Voronoi Zones & 3D Hills (v0.19.0)
- **180° Point-Symmetric Organic Coastline (`r(theta + pi) == r(theta)`)**:
  - Replaces the flat `130x130` square island with an even-harmonic Fourier radial contour spanning roughly `50m–80m` around a rotated SW–NE battle axis (`r(theta) = r0 + sum cos(2k*theta) / sin(2k*theta)`).
  - Even harmonics guarantee exact `180°` point reflection about `(0, 0)`, giving Blue and Red identical bays, peninsulas, coastal shelves, and offshore islets.
- **25 Mirrored Voronoi Polygon Zones (`Site[4-x, 4-y] == -Site[x, y]`)**:
  - `5x5` logical grid indices are seeded along rotated diagonal lattice sites, jittered deterministically in point-symmetric pairs, Lloyd-relaxed with symmetric coast clipping (`5` iterations), and partitioned into irregular convex Voronoi polygons (`IslandTopology`).
  - Mirroring every seed ensures exact `180°` Blue/Red equality across **polygon areas**, **neighbor adjacency topology**, and **BFS hop distances** from each kingdom's Heartland centroid (`BlueTownHallPos` vs `RedTownHallPos`).
  - Zone borders, Fog of War cloud meshes, Pathfinder border vantage spots, and AI/player build gates operate directly on these Voronoi polygons and shared edges.
- **Symmetric 3D Rolling Hills & Terrain Grounding (`f(-x, -z) == f(x, z)`)**:
  - Elevates the island (`~0.15m–4.8m`) using phase-locked even-cosine Fourier hills plus smoothed plateau flattening around mirrored Heartland/zone centroids, paired with a carved river valley (`SampleHeight` / `SampleWalkHeight`) and curved bridge arches.
  - Builds are gated at `slope <= 28 deg`, anchored with tapered stone/earth hillside plinth skirts to avoid floating corners, and terrain rays intersect the sculpted ground `MeshCollider`.
