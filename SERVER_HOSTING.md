# Sunny Settlers — Dedicated Server & Ranked Hosting Guide

This guide covers local headless testing and single-VM Google Cloud (`e2-micro` Always Free / `e2-small`) deployment for **Public (Unranked)** and **Ranked (ELO)** 1v1 matchmaking.

## Architecture Overview
1. **Coordinator (`ServerCoordinator/`)**: Zero-dependency Node.js (`>=20`) HTTP + process manager handling:
   - Matchmaking queues (`ranked` with expanding ELO window, `casual` FIFO).
   - Server-authoritative ELO settlement (`1000` start, `K=32`, floor `100`) and persistent leaderboard (`data/rankings.json`).
   - Dedicated Game Server port pool (`UDP_PORT_START=7777`, `MAX_CONCURRENT_MATCHES=4`).
2. **Dedicated Game Server (`SunnySettlers` with `-dedicated-server`)**:
   - Headless Unity Netcode (`StartServer()`) simulation with 0 local players (`BlueClientId` + `RedClientId` both remote).
   - Validates per-player `joinToken` (`AuthenticateSlotRpc`), assigns Blue/Red randomly per match, hides each side's Barracks training % from the opponent, locks simulation speed to `1x`, blocks pause in Ranked, settles disconnects as forfeit wins, and posts final match outcome to `/internal/matches/:id/result` authenticated with `X-Server-Secret`.
3. **Private Room PvP (Unchanged)**:
   - Listen-host 1v1 over Unity Gaming Services Sessions + Relay Join Code (`PRIVATE ROOM` tab).

---

## Running Locally on Windows (2 Clients + 1 Headless Dedicated Server)

1. Build or locate `Builds/Windows/SunnySettlers.exe`.
2. Start the Coordinator pointing `GAME_SERVER_BIN` at your executable:
   ```powershell
   cd ServerCoordinator
   $env:GAME_SERVER_BIN = "..\Builds\Windows\SunnySettlers.exe"
   $env:PUBLIC_HOST = "127.0.0.1"
   $env:PORT = "8080"
   node server.js
   ```
3. Launch two `SunnySettlers.exe` client windows (or one in Unity Editor and one build), open **RANKED / PUBLIC 1v1**, set Server URL to `http://127.0.0.1:8080`, and click **FIND RANKED (ELO)** or **FIND PUBLIC MATCH** on both.
   - Or override the default URL without editing settings: `SunnySettlers.exe -matchmaking-url http://YOUR_SERVER_IP:8080` or env `SUNNY_MATCHMAKER_URL`.

---

## Building the Linux Dedicated Server (for GCP VM)

1. In Unity Hub for Editor `6000.6.11f1`, install **Linux Build Support (Dedicated Server)** (`StandaloneLinux64` / `DedicatedServer` subtarget).
2. Build headlessly:
   ```powershell
   unity build . --target StandaloneLinux64 --subtarget DedicatedServer --output Builds/Server/SunnySettlers.x86_64
   ```
   (In Unity 6 Editor GUI: `File -> Build Profiles -> Dedicated Server -> Linux`.)

---

## Deploying to the Live GCP Compute Engine VM (`e2-micro` Always Free)

- **Provisioned VM**: `sunnysettlers-coord` (`sunny-settlers`, `us-central1-a`, `e2-micro` + 1 GB swapfile, `30GB pd-standard`, External IP `35.238.83.2`).
- **Firewall rules (`sunnysettlers-server` tag)**: `tcp:8080` (Coordinator HTTP) + `udp:7777-7796` (Dedicated Game Server UTP UDP).
- **Separate Versioning**:
  - Client version lives in `ProjectSettings/ProjectSettings.asset` (`bundleVersion`).
  - Server version lives in `ServerCoordinator/version.json` (`serverVersion`). When they differ, the bottom-right HUD badge automatically shows `Client vX.Y.Z · Server vA.B.C`.

### Deploy Coordinator Updates Automatically (GitHub Actions)
`.github/workflows/deploy-server.yml` tests `ServerCoordinator/` and deploys updates automatically to the VM on `server-v*` tags or pushes modifying `ServerCoordinator/**` / `Deploy/gcp/**` (using repo secrets `GCP_VM_HOST`, `GCP_VM_USER`, `GCP_VM_SSH_KEY`).

### Build & Deploy Full Coordinator + Linux Dedicated Server from Windows
```powershell
pwsh -File Scripts/deploy-server.ps1
```

### Run Live 3-Process E2E Verification Locally
```powershell
cd ServerCoordinator
npm test
npm run test:e2e
```
