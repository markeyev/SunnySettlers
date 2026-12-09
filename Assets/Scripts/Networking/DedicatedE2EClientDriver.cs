using System;
using System.Collections;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.UI;
using UnityEngine;

namespace SunnySettlers.Networking
{
    /// <summary>
    /// Headless E2E verification driver (-e2e-client) exercising real HTTP matchmaking,
    /// UDP token authentication, NGO snapshot replication, build RPCs, Ranked no-pause rules,
    /// disconnect-forfeit settlement, and serverVersion sync against a live Coordinator + Dedicated Server.
    /// Completely inert unless -e2e-client is passed on the command line.
    /// </summary>
    public class DedicatedE2EClientDriver : MonoBehaviour
    {
        private bool _active;
        private string _playerId = "";
        private string _displayName = "";
        private MatchQueueType _queue = MatchQueueType.Ranked;
        private string _role = "builder";

        private void Awake()
        {
            string[] args = DedicatedServerArgsParser.SafeGetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-e2e-client", StringComparison.OrdinalIgnoreCase))
                {
                    _active = true;
                    break;
                }
            }

            if (!_active)
            {
                enabled = false;
                return;
            }

            if (DedicatedServerArgsParser.TryGetCliArgValue(args, "-e2e-player-id", out string pid)) _playerId = pid.Trim();
            if (string.IsNullOrEmpty(_playerId)) _playerId = Guid.NewGuid().ToString("N");

            if (DedicatedServerArgsParser.TryGetCliArgValue(args, "-e2e-name", out string pname))
            {
                _displayName = MatchmakingRatingUtility.SanitizeDisplayName(pname);
            }
            if (string.IsNullOrEmpty(_displayName)) _displayName = "E2EClient";

            if (DedicatedServerArgsParser.TryGetCliArgValue(args, "-e2e-queue", out string qStr) &&
                string.Equals(qStr.Trim(), "casual", StringComparison.OrdinalIgnoreCase))
            {
                _queue = MatchQueueType.Casual;
            }

            if (DedicatedServerArgsParser.TryGetCliArgValue(args, "-e2e-role", out string roleStr) &&
                !string.IsNullOrWhiteSpace(roleStr))
            {
                _role = roleStr.Trim().ToLowerInvariant();
            }
        }

        private void Start()
        {
            if (!_active) return;

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            AudioListener.volume = 0f;
            if (Camera.main != null) Camera.main.enabled = false;
            if (GameShellUI.Instance != null) GameShellUI.Instance.gameObject.SetActive(false);

            StartCoroutine(WatchdogCoroutine(45f));
            StartCoroutine(RunE2ERoutine());
        }

        private IEnumerator WatchdogCoroutine(float maxSeconds)
        {
            yield return new WaitForSecondsRealtime(maxSeconds);
            Debug.LogError($"E2E_CLIENT_FAIL|role={_role}|reason=Watchdog timeout ({maxSeconds}s)");
#if !UNITY_EDITOR
            Application.Quit(1);
#endif
        }

        private IEnumerator RunE2ERoutine()
        {
            yield return new WaitForSecondsRealtime(0.25f);

            var mm = MatchmakingClient.Instance;
            var gm = GameManager.Instance;
            if (mm == null || gm == null)
            {
                FailAndQuit("Missing MatchmakingClient or GameManager");
                yield break;
            }

            string serverUrl = MatchmakingClient.ResolveConfiguredServerUrl();
            Debug.Log($"[E2EClient] Joining {_queue} at {serverUrl} as {_playerId} ({_role})");
            mm.JoinQueue(_queue, serverUrl, _playerId, _displayName);

            float waitMatchDeadline = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < waitMatchDeadline)
            {
                var director = SettlementDirector.Instance;
                var netCtrl = PvPNetworkController.Instance;
                if (gm.State == GameState.Playing &&
                    netCtrl != null &&
                    netCtrl.IsSpawned &&
                    netCtrl.WorldSeed.Value != 0 &&
                    director != null &&
                    director.Buildings.Count >= 2)
                {
                    break;
                }
                yield return null;
            }

            var sim = SettlementDirector.Instance;
            if (gm.State != GameState.Playing || sim == null || sim.Buildings.Count < 2)
            {
                FailAndQuit($"Match did not enter Playing state cleanly (state={gm.State})");
                yield break;
            }

            yield return new WaitForSecondsRealtime(0.5f);

            Faction localFaction = gm.LocalFaction;
            if (localFaction != Faction.Blue && localFaction != Faction.Red)
            {
                FailAndQuit($"Invalid LocalFaction={localFaction}");
                yield break;
            }

            Debug.Log($"[E2EClient] Playing | role={_role} | faction={localFaction} | buildings={sim.Buildings.Count} | serverVersion={mm.RemoteServerVersion}");

            if (_role == "builder")
            {
                if (!TryFindBuildSpot(sim, localFaction, BuildingType.Woodcutter, out Vector3 buildSpot))
                {
                    FailAndQuit($"Could not find Woodcutter spot in {localFaction} home zone");
                    yield break;
                }

                FactionEconomy econ = sim.GetEconomy(localFaction);
                int woodBefore = econ != null ? econ.Wood : 0;
                PvPNetworkController.Instance.RequestPlaceBuildingRpc((byte)BuildingType.Woodcutter, buildSpot);

                float buildDeadline = Time.realtimeSinceStartup + 15f;
                while (Time.realtimeSinceStartup < buildDeadline)
                {
                    int woodNow = econ != null ? econ.Wood : 0;
                    if (sim.Buildings.Count >= 3 && woodNow < woodBefore)
                    {
                        break;
                    }
                    yield return null;
                }

                if (sim.Buildings.Count < 3)
                {
                    FailAndQuit($"Build RPC did not replicate (buildings={sim.Buildings.Count})");
                    yield break;
                }

                // Exercise Zone Fence RPC replication when affordable on builder home zone
                if (sim.Fences != null && econ != null)
                {
                    Vector2Int homeZone = sim.Territory != null
                        ? sim.Territory.WorldToZone(localFaction == Faction.Blue ? sim.World.BlueTownHallPos : sim.World.RedTownHallPos)
                        : Vector2Int.zero;
                    int fenceCost = sim.Fences.GetZoneFenceWoodCost(homeZone);
                    if (econ.Wood >= fenceCost)
                    {
                        PvPNetworkController.Instance.RequestBuildZoneFenceRpc((byte)homeZone.x, (byte)homeZone.y);
                        float fenceDeadline = Time.realtimeSinceStartup + 6f;
                        while (Time.realtimeSinceStartup < fenceDeadline)
                        {
                            if (sim.Fences.HasFence(homeZone)) break;
                            yield return null;
                        }
                        if (!sim.Fences.HasFence(homeZone))
                        {
                            FailAndQuit($"Zone Fence RPC did not replicate on zone {homeZone}");
                            yield break;
                        }
                    }
                }

                if (_queue == MatchQueueType.Ranked)
                {
                    // Local toggle should open live menu without freezing Time.timeScale
                    gm.TogglePause();
                    yield return null;
                    if (gm.State != GameState.Playing || !Mathf.Approximately(Time.timeScale, 1f))
                    {
                        FailAndQuit($"Ranked local menu paused simulation (state={gm.State}, scale={Time.timeScale})");
                        yield break;
                    }
                    gm.TogglePause();

                    // Server RPC toggle pause must NEVER enter Paused (Ended due to opponent forfeit is valid)
                    PvPNetworkController.Instance.RequestTogglePauseRpc();
                    yield return new WaitForSecondsRealtime(0.4f);
                    byte phaseAfterRpc = PvPNetworkController.Instance.MatchPhase.Value;
                    if (phaseAfterRpc == (byte)PvPMatchPhase.Paused)
                    {
                        FailAndQuit($"Ranked server entered Paused phase: {phaseAfterRpc}");
                        yield break;
                    }
                }

                float forfeitDeadline = Time.realtimeSinceStartup + 25f;
                while (Time.realtimeSinceStartup < forfeitDeadline)
                {
                    if ((gm.State == GameState.Victory || gm.State == GameState.Defeat) &&
                        PvPSessionManager.Instance != null &&
                        PvPSessionManager.Instance.LastRankedResult.HasValue)
                    {
                        break;
                    }
                    yield return null;
                }

                if (gm.State != GameState.Victory || PvPSessionManager.Instance == null || !PvPSessionManager.Instance.LastRankedResult.HasValue)
                {
                    FailAndQuit($"Builder did not receive Victory + RankedResult (state={gm.State}, hasResult={PvPSessionManager.Instance?.LastRankedResult.HasValue})");
                    yield break;
                }

                RankedResultSummary res = PvPSessionManager.Instance.LastRankedResult.Value;
                int eloAfter = localFaction == Faction.Blue ? res.BlueAfter : res.RedAfter;
                Debug.Log($"E2E_CLIENT_PASS|role=builder|faction={localFaction}|winner={(Faction)res.WinnerFaction}|eloAfter={eloAfter}|reason={res.Reason}|serverVersion={mm.RemoteServerVersion}");
                yield return new WaitForSecondsRealtime(0.25f);
#if !UNITY_EDITOR
                Application.Quit(0);
#endif
                yield break;
            }
            else
            {
                float syncDeadline = Time.realtimeSinceStartup + 18f;
                while (Time.realtimeSinceStartup < syncDeadline)
                {
                    if (sim.Buildings.Count >= 3)
                    {
                        break;
                    }
                    yield return null;
                }

                if (sim.Buildings.Count < 3)
                {
                    FailAndQuit($"Forfeiter did not observe opponent Woodcutter (buildings={sim.Buildings.Count})");
                    yield break;
                }

                Debug.Log($"E2E_CLIENT_FORFEITING|role=forfeiter|faction={localFaction}|buildings={sim.Buildings.Count}|serverVersion={mm.RemoteServerVersion}");
                PvPSessionManager.Instance?.ShutdownImmediate();
                yield return new WaitForSecondsRealtime(0.6f);
#if !UNITY_EDITOR
                Application.Quit(0);
#endif
            }
        }

        private static bool TryFindBuildSpot(SettlementDirector director, Faction faction, BuildingType type, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (director == null || director.Territory == null || director.World == null) return false;
            Vector2Int homeZone = faction == Faction.Red
                ? new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1)
                : Vector2Int.zero;
            Vector3 center = director.Territory.GetZoneCenter(homeZone);

            BuildingSpec spec = GameConfig.GetSpec(type);
            for (float r = 4f; r <= 24f; r += 2.5f)
            {
                for (int angleDeg = 0; angleDeg < 360; angleDeg += 20)
                {
                    float rad = angleDeg * Mathf.Deg2Rad;
                    float x = center.x + Mathf.Cos(rad) * r;
                    float z = center.z + Mathf.Sin(rad) * r;
                    float y = director.World.SampleBuildingBaseHeight(x, z, spec.FootprintRadius);
                    Vector3 cand = new Vector3(x, y, z);
                    if (director.Territory.IsValidBuildSpot(type, faction, cand, director.Buildings, director.ActiveAssaults, out _, out _))
                    {
                        spot = cand;
                        return true;
                    }
                }
            }
            return false;
        }

        private void FailAndQuit(string reason)
        {
            Debug.LogError($"E2E_CLIENT_FAIL|role={_role}|reason={reason}");
#if !UNITY_EDITOR
            Application.Quit(1);
#endif
        }
    }
}
