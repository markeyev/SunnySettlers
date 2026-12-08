# Sunny Settlers Networking Decision Record

## Installed Versions
- **Unity Editor**: `6000.6.11f1` (`34837772f4f8`) — `ProjectSettings/ProjectVersion.txt`
- **Netcode for GameObjects (`com.unity.netcode.gameobjects`)**: `2.14.0` — `Packages/manifest.json` & `Packages/packages-lock.json` (`Unity.Netcode.Runtime`)
- **Unity Transport (`com.unity.transport`)**: `6.6.0` (builtin) — `Packages/packages-lock.json`
- **Multiplayer Services (`com.unity.services.multiplayer`)**: `2.5.1` — `Packages/manifest.json` & `Packages/packages-lock.json`
- **Services Core (`com.unity.services.core`)**: `1.19.1` — `Packages/packages-lock.json`
- **Services Authentication (`com.unity.services.authentication`)**: `3.9.1` — `Packages/packages-lock.json`
- **Multiplayer Play Mode (`com.unity.multiplayer.playmode`)**: `3.0.0` (builtin) — `Packages/manifest.json`
- **Unity Cloud Project**: `d6ab2cd1-8a1a-4b99-96aa-474063552705` (Organization `8140ec90-5f41-49e2-0000-074008b47ca6`) — `ProjectSettings/ProjectSettings.asset`
- **Run In Background**: `runInBackground: 1` — `ProjectSettings/ProjectSettings.asset`

## Architecture Decision
- **Netcode Stack**: **Netcode for GameObjects (`com.unity.netcode.gameobjects`)**
- **Two Supported Topologies**:
  1. **Private Room (Client-Hosted Listen Server)**: `Host = Faction.Blue`, `Client = Faction.Red` using **Unity Multiplayer Services Sessions + Relay (`WithRelayNetwork`)** for Host / Join by Code across home networks.
  2. **Public & Ranked Matchmaking (Headless Dedicated Server)**: `MatchMode.DedicatedServer` (`0` local players; both `BlueClientId` and `RedClientId` remote clients over `UnityTransport` UDP), paired by the single-VM `ServerCoordinator/` service (`http` matchmaking + ELO store + child process UDP pool) documented in `SERVER_HOSTING.md`.
- **Deciding Requirements**:
  1. Ranked play requires a trusted dedicated server (`IsRankedMatch`) so neither player controls simulation or submits client-reported ELO updates.
  2. Existing `MonoBehaviour` / procedural `GameObject` architecture (`SettlementDirector`, `SettlerUnit`, `BuildingInstance`, `DioramaWorldBuilder`).
  3. Slow-paced RTS command model: ~50–150 ms server confirmation delay for placing/demolishing buildings is acceptable, so rollback-and-replay prediction (`com.unity.netcode`) is not required.
  4. Online PvP locks simulation speed to **1x** (`GameManager.IsOnlinePvP`) and disables `EnemyAIController`; Ranked mode additionally disables match pause (`RequestTogglePauseRpc` rejected; `Esc`/`MENU` opens live non-freezing settings/surrender overlay).

## Networking Budgets (`PvPConfig`)
All budgets are declared as constants in `Assets/Scripts/Networking/PvPNetworkTypes.cs` and verified by EditMode tests:
1. **Players**: `PvPConfig.MaxPlayers = 2` (Blue Host + Red Client)
2. **Relevant Networked Entities**: `PvPConfig.MaxRelevantObjects = 160` max (~`20–40` buildings, ~`30–60` settlers, plus synced resource/wildlife updates; terrain, foliage/buildings geometry, and UI stay procedural/local from `WorldSeed`).
3. **Sync / Tick Rates**:
   - Settler snapshots: `PvPConfig.UnitSnapshotRateHz = 15f` (~66.7 ms)
   - Building snapshots: `PvPConfig.BuildingSnapshotRateHz = 5f` (plus immediate dirty push on build/demolish)
   - Resource/wildlife snapshots: `PvPConfig.ResourceSnapshotRateHz = 2f`
4. **Target Per-Client Bandwidth**: `PvPConfig.TargetMaxBandwidthKBps = 40f` (<= 40 KB/s peak)

## Replication Contract (`PvPNetworkController`)
| State | Authority / Writer | Mechanism | Client Presentation |
|---|---|---|---|
| `WorldSeed`, `MatchPhase`, `WinnerFaction`, `BlueClientId`, `RedClientId`, `IsDedicatedServerMatch`, `IsRankedMatch` | Host / Dedicated Server | `NetworkVariable<int>` / `<byte>` / `<ulong>` / `<bool>` | Clients generate identical island from `WorldSeed` (`DioramaWorldBuilder.BuildWorld`) with assigned `LocalFaction` (`Blue` or `Red`) |
| `BlueEconomy`, `RedEconomy`, `Blue/Red FogBitmask`, `MatchElapsed` | Host / Server | `NetworkVariable<PvPEconomySnapshot>` (`INetworkSerializeByMemcpy`) | HUD animates counters; `FogOfWarSystem` reveals explored cloud blanket locally |
| Slot Authentication & Metadata | Client -> Dedicated Server | `AuthenticateSlotRpc(joinToken)` / `SyncMatchMetadataRpc` | Server maps Blue & Red tokens to separate remote `ClientId`s |
| Build & Demolish Commands | Client Request -> Server Validates | `RequestPlaceBuildingRpc` / `RequestDemolishBuildingRpc` (`[Rpc(SendTo.Server)]`) | Server executes `TryPlaceBuilding` / `TryDemolishBuilding` as sender's faction (`Blue` or `Red`) and replies via `CommandFeedbackRpc` |
| Pause Toggle (Private / Casual) | Either Player -> Server Decides | `RequestTogglePauseRpc` (`[Rpc(SendTo.Server)]`) | Server rejects in `IsRankedMatch`; otherwise toggles `MatchPhase` (`Playing <-> Paused`) |
| Buildings, Units, Trees/Stone/Deer | Server (`SettlementDirector`) | Targeted `SyncBuildingsRpc` (`SpecifiedInParams` — Barracks training % visible only to owning client), `SyncUnitsRpc`, `SyncResourcesAndWildlifeRpc` | Client spawns/updates `IsNetworkReplica` entities, interpolates unit & deer positions locally, derives animations/FX/SFX locally |
| Tower/Hall Arrow & Ranked Outcome | Server | `SpawnArrowVisualRpc` / `NotifyRankedResultRpc` | Visual arrow when explored; authoritative ELO delta summary on End screen |

## Lifecycle & Disconnect Policy
- **Slot Assignment**: Listen-Host assigns `Host -> Blue` and client -> `Red`. Dedicated Server validates `BlueToken`/`RedToken` via `AuthenticateSlotRpc`, binds both remote `ClientId`s, and enforces 2-player cap.
- **Disconnect Mid-Match**: Server immediately resolves opponent forfeit victory (`CompleteAuthoritativeMatch(opponent, "forfeit")`), updates Ranked ELO if `IsRankedMatch`, notifies remaining client, and exits cleanly (`ServerCoordinator` reclaims UDP port).

## Verification Evidence

### 1. Cross-Process Live Relay Host + Client Verification (`RelayUnityTransport`)
Verified across **two separate OS processes** — Host in Main Unity Editor (`6000.6.11f1`) and Client in standalone Windows build (`SunnySettlers.exe`), connected via live Unity Multiplayer Services Sessions + Relay room code `NFGD6B`:

- **Host (Main Editor via `script eval`)**:
  ```text
  code=NFGD6B
  HOST|isHost=True|clients=2|redId=1|seed=1229760989|phase=1|state=Playing|faction=Blue|buildings=3|units=14|redWood=10|blueWood=12|proto=RelayUnityTransport|rttMs=75
  ```
- **Client (External `SunnySettlers.exe` Player)**:
  ```text
  START|code=NFGD6B
  INITIAL|isConnectedClient=True|isHost=False|localClientId=1|redClientId=1|seed=1229760989|phase=1|faction=Red|buildings=2|units=14|redWood=12|blueWood=12|proto=RelayUnityTransport|rttMs=2150
  CMD_PLACE_WOODCUTTER|found=True|zone=4,4
  POST_BUILD|buildings=3|redWood=10|blueWood=12|units=14|rttMs=127
  POST_PAUSE|state=Paused|phase=2
  POST_RESUME|state=Playing|phase=1|rttMs=50
  DONE
  ```
- Confirmed: matching `WorldSeed` (`1229760989`), Red `RequestPlaceBuildingRpc` validated on Host (`buildings: 2 -> 3`, `redWood: 12 -> 10`, `blueWood: 12`), mutual pause/resume via `RequestTogglePauseRpc` (`Paused -> Playing`), and `0` Editor console errors under real Relay RTT (`50–127 ms`).

### 2. Automated Test Suites
- **EditMode (`unity command test run --mode editmode`)**: `16/16` passed (including `PvPConfig_BudgetsAndSnapshotSize_MatchNetworkingDecisionRecord` and `FogOfWar_BitmaskPackUnpack_CoversAll25Zones`).
- **PlayMode (`unity command test run --mode playmode`)**: `12/12` passed cleanly with `NetworkManager` + `PvPSessionManager` + `PvPNetworkController.prefab` active in `MainGame.unity`.

