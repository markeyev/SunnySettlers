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

## Deploying to a Single GCP Compute Engine VM (~$0–$16/mo)

- **`e2-micro` Always Free** (in `us-central1`, `us-west1`, or `us-east1` with `30GB pd-standard` boot disk): **\$0/mo compute/disk** (note external IPv4 + >1 GB egress rates apply per GCP Free Tier terms); `MAX_CONCURRENT_MATCHES=2` recommended for 1 GB RAM.
- **`e2-small`** (~2 GB RAM, `MAX_CONCURRENT_MATCHES=4–8`): paid tier (~\$13–\$16/mo).

### 1. Provision VM & Firewall Rules (`tcp:8080`, `udp:7777-7796`)
```bash
bash Deploy/gcp/provision-vm.sh YOUR_GCP_PROJECT_ID us-central1-a e2-micro
```

### 2. Upload Coordinator + Linux Dedicated Server & Start `systemd`
```bash
bash Deploy/gcp/deploy-release.sh YOUR_GCP_PROJECT_ID us-central1-a Builds/Server
```

### 3. Connect Clients
Open **RANKED / PUBLIC 1v1**, paste `http://<EXTERNAL_IP>:8080` into **COORDINATOR URL**, click **SYNC**, and queue up!
