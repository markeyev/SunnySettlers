# Procedural Map Generation — Balance Requirements & Invariants

Every match in **Sunny Settlers** generates a fresh procedural map (`DioramaWorldBuilder.CurrentSeed`) across the `5 × 5` (`25`-zone, `130m × 130m`) island while enforcing strict competitive fairness between the **Blue (Player)** and **Red (AI)** kingdoms.

---

## Core Seed & Replayability
- **Unique Seed Per Match**: Each new session, `RestartMatch()`, or `ReturnToTitle()` draws a non-repeating `CurrentSeed` (guaranteed different from the previous match seed). `BuildWorld(int? overrideSeed)` accepts an explicit seed for deterministic multi-seed auditing.

---

## Mandatory Balance Invariants (`B1` – `B7`)

### B1. Heartland Economy & Territory Parity
- **Equal Finite Stone**: Blue Heartland `(0,0)` and Red Heartland `(4,4)` each start with **24 finite Stone** (`{8, 8, 8}` outcrops).
- **Equal Starter Timber**: Each Heartland receives **6 guaranteed starter trees** at mirrored positions, providing reliable early wood without cross-zone expansion.
- **Equal Starter Wildlife**: Each Heartland spawns **2 dry-land deer** for initial `Hunter's Lodge` food production.
- **Town Hall Clearance**: All resource nodes, cliffs, and river channels remain clear of Town Hall footprints (`>= 7.8m` clearance around `(-52, -52)` and `(+52, +52)`).

### B2. 180° Mirrored Neutral Highland & Stone Parity
- Besides both Heartlands (`2` zones) and Center Peak `(2,2)`, **4 mirrored neutral pairs** (`8` zones, mirrored via `z' = (4 - x, 4 - y)`) are selected dynamically across 4 strategic distance tiers:
  1. **Inner Frontier Pair**: `{(1,0), (3,4)}` or `{(0,1), (4,3)}` (`20` or `22` Stone each)
  2. **Mid-Flank Pair**: `{(0,2), (4,2)}`, `{(2,0), (2,4)}`, or `{(1,1), (3,3)}` (`22` or `24` Stone each)
  3. **River-Contest Pair**: `{(2,1), (2,3)}` or `{(1,2), (3,2)}` (`22` or `24` Stone each)
  4. **Outer-Flank Pair**: `{(0,4), (4,0)}`, `{(0,3), (4,1)}`, or `{(1,4), (3,0)}` (`26` or `28` Stone each)
  - **Center Zone `(2,2)`**: Always a rocky peak with `28` or `30` Stone.
- **Strict Parity Invariant**: `BlueSideStone == RedSideStone` (exact symmetry across all non-center zones), `TotalStoneZones == 11`, `14` meadow/forest zones contain `0` Stone, and total island stone stays within `[240, 290]`. Every planned stone node is guaranteed to spawn (with ring fallback placement if a default offset hits river or cliff).

### B3. Randomized Winding River & 5 Fair Bridges
- **Analytic River Curve (`SampleRiverLat(s)`)**:
  - Each seed randomizes which diagonal side (`±1`) the river offsets toward (`_riverSideSign`), its baseline lateral offset (`[7.4, 9.6]`), and dual-harmonic meander frequencies/phases, clamped to `[6.0, 12.2]` from the `u = 0` diagonal.
  - Because `Mathf.Abs(SampleRiverLat(s)) >= 6.0f`, **every zone center stays cleanly on dry land (`>= 5.8m` from river water)**.
- **5 Wooden Arch Bridges**:
  - Spawned at jittered positions along `s` (`-52 ± 4`, `-26 ± 4`, `0 ± 5`, `+26 ± 4`, `+52 ± 4`) with `>= 16m` spacing so units always have direct cross-river routes across all flanks and center.

### B4. Dynamic Road Network
- **King's Cobblestone Highway** connects Blue Town Hall -> Center Bridge -> Red Town Hall cleanly on dry land.
- **4 Country Dirt Roads** dynamically route from each Town Hall through randomized side-of-river waypoints toward outer & flank bridges (`Bridges[1]` and `Bridges[3]`), entering bridge abutments perpendicularly with **`0` wet road points inside the river**.

### B5. Balanced Forests (Wood) & Diverse Food Ecology (Deer, Fish & Fields)
- **Mirrored Forest Groves**: `12` randomized grove centers on the Blue half are mirrored `180°` onto the Red half (with varied pine, broadleaf oak, and autumn maple distributions), keeping Blue-half vs Red-half tree counts closely balanced (`|BlueSideTrees - RedSideTrees| <= 8`).
- **Sparse Balanced Deer**: Both Heartlands keep `2` starter deer (`B1`), while only `2–4` random neutral zones contain wild deer (`BlueSideDeer == RedSideDeer`), clamped cleanly out of river water.
- **Rare Unlimited River Fish Shoals (`2–4` Zones)**: Spawned strictly along navigable river channels (including at least one calm unbridged zone and one bridged zone for strategic trade-offs—bridges apply a `-30%` catch-speed debuff) with dry riverbank fishing spots.
- **Rare Unlimited Fertile Wheat Fields (`2–4` Zones)**: Spawned in `180°`-mirrored pairs (`BlueSideFields == RedSideFields`) exclusively inside riverless, stoneless zones (`Farm` speed scales inversely with zone tree density: `+40%` in treeless open sun down to `-40%` in overgrown woods).

### B6. Guaranteed Buildable Zone Centers & Safe Cliffs
- All **`25 / 25` zone centers** are kept clear (`>= 3.4m`) of river water, cliffs, trees, and stone deposits so `Defense Tower` placement never fails on any zone center.
- Rocky cliff formations pick a corner inside each rocky zone at least `5.5m` from the river and `4.5m` from road corridors.

### B7. Procedural Coastal Scenery
- Coastal sand coves, offshore pine/rock islets (`|coord| >= 88m`), and animated sailboats randomize per seed outside playable territory (`PlayableHalfExtent = 65m`).
