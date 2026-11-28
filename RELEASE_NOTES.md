# Sunny Settlers — Release Notes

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
