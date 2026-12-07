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
- **Topology & Authority**: **Client-Hosted Listen Server (`Host = Faction.Blue`, `Client = Faction.Red`)** using **Unity Multiplayer Services Sessions + Relay (`WithRelayNetwork`)** for Host / Join by Code across home networks.
- **Deciding Requirements**:
  1. Private 1v1 PvP matches between friends via **Host / Join by Code** (trusted desktop session, zero dedicated server hosting bills).
  2. Existing `MonoBehaviour` / procedural `GameObject` architecture (`SettlementDirector`, `SettlerUnit`, `BuildingInstance`, `DioramaWorldBuilder`).
  3. Slow-paced RTS command model: ~50–150 ms server confirmation delay for placing/demolishing buildings is acceptable, so rollback-and-replay prediction (`com.unity.netcode`) is not required.
  4. Online PvP locks simulation speed to **1x** (`GameManager.IsOnlinePvP`) and disables `EnemyAIController`.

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
| `WorldSeed`, `MatchPhase`, `WinnerFaction`, `RedClientId` | Host (Server) | `NetworkVariable<int>` / `NetworkVariable<byte>` / `NetworkVariable<ulong>` | Client generates identical island from `WorldSeed` (`DioramaWorldBuilder.BuildWorld`) with `LocalFaction = Faction.Red` |
| `BlueEconomy`, `RedEconomy`, `Blue/Red FogBitmask`, `MatchElapsed` | Host (Server) | `NetworkVariable<PvPEconomySnapshot>` (`INetworkSerializeByMemcpy`) | HUD animates counters; `FogOfWarSystem` reveals explored cloud blanket locally |
| Build & Demolish Commands | Client Request -> Host Validates | `RequestPlaceBuildingRpc` / `RequestDemolishBuildingRpc` (`[Rpc(SendTo.Server)]`) | Server executes `TryPlaceBuilding` / `TryDemolishBuilding` as sender's faction (`Blue` or `Red`) and replies via `CommandFeedbackRpc` |
| Pause Toggle | Either Player -> Host Decides | `RequestTogglePauseRpc` (`[Rpc(SendTo.Server)]`) | Host transitions `MatchPhase` (`Playing <-> Paused`) and both peers call `GameManager.ApplyNetworkPause` |
| Buildings, Units, Trees/Stone/Deer | Host (`SettlementDirector`) | Batched RPC snapshots (`SyncBuildingsRpc`, `SyncUnitsRpc`, `SyncResourcesAndWildlifeRpc`, `[Rpc(SendTo.NotServer)]`) | Client spawns/updates `IsNetworkReplica` entities, interpolates unit & deer positions locally, derives animations/FX/SFX locally |
| Tower/Hall Arrow Projectiles | Host | `SpawnArrowVisualRpc` (`[Rpc(SendTo.NotServer)]`) | Visual-only `ArrowProjectile.Spawn` when explored by `LocalFaction` |

## Lifecycle & Disconnect Policy
- **Slot Assignment**: Server assigns `Host -> Faction.Blue` and first connecting client (`RedClientId`) -> `Faction.Red`. Rejects > 2 players / no client-chosen faction spoofing.
- **Host Leave / Timeout**: Listen-server ends; client detects disconnect cleanly via `NetworkManager.OnClientDisconnectCallback`, shuts down `NetworkManager` & session, and returns to Title with status message.
- **Client Disconnect Mid-Match**: Host treats opponent departure as a forfeit victory (`WinnerFaction = Faction.Blue`) and transitions cleanly.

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

