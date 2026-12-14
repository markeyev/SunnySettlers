using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Networking
{
    /// <summary>
    /// Manages 1v1 PvP room creation and joining via Unity Multiplayer Services Sessions + Relay,
    /// plus clean Direct IP start/join for local cross-process testing and symmetric teardown.
    /// </summary>
    public class PvPSessionManager : MonoBehaviour
    {
        public static PvPSessionManager Instance { get; private set; }

        [SerializeField] private GameObject pvpControllerPrefab;

        public string CurrentJoinCode { get; private set; } = "";
        public string PendingJoinToken { get; private set; } = "";
        public string ActiveMatchId { get; private set; } = "";
        public bool ActiveMatchIsRanked { get; set; }
        public MatchConfig PendingMatchConfig { get; private set; } = MatchConfig.Create1v1();
        public RankedResultSummary? LastRankedResult { get; set; }
        public bool IsBusy { get; private set; }
        public bool IsInSession => _activeSession != null || (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening);

        public event Action<string> OnLobbyStatusChanged;
        public event Action<string> OnJoinCodeReady;
        public event Action<string> OnLobbyError;
        public event Action<string> OnSessionClosed;

        private ISession _activeSession;
        private PvPNetworkController _spawnedController;
        private bool _servicesInitialized;
        private bool _intentionalLeave;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnhookNetworkCallbacks();
        }

        public void SetControllerPrefab(GameObject prefab)
        {
            pvpControllerPrefab = prefab;
        }

        public async Task EnsureSignedInAsync()
        {
            if (!_servicesInitialized)
            {
                await UnityServices.InitializeAsync();
                _servicesInitialized = true;
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        public async void StartHostRelayFromUI(MatchConfig matchConfig = null)
        {
            await HostRelayMatchAsync(matchConfig);
        }

        public async void StartJoinRelayFromUI(string joinCode)
        {
            await JoinRelayMatchAsync(joinCode);
        }

        public async Task<string> HostRelayMatchAsync(MatchConfig matchConfig = null)
        {
            if (IsBusy) return "";
            IsBusy = true;
            _intentionalLeave = false;
            CurrentJoinCode = "";
            PendingMatchConfig = matchConfig != null
                ? matchConfig.Clone()
                : MatchQueueUtility.CreateMatchConfigForFormat(MatchFormat.Duel1v1, Faction.Blue, allHumanSeats: true);

            try
            {
                OnLobbyStatusChanged?.Invoke("Connecting to Unity Services...");
                await EnsureSignedInAsync();

                OnLobbyStatusChanged?.Invoke("Creating Relay room...");
                var options = new SessionOptions
                {
                    MaxPlayers = Mathf.Clamp(PendingMatchConfig.PlayerCount, 2, PvPConfig.MaxPlayers)
                }.WithRelayNetwork();

                IHostSession hostSession = await MultiplayerService.Instance.CreateSessionAsync(options);
                _activeSession = hostSession;
                CurrentJoinCode = hostSession.Code ?? "";

                HookNetworkCallbacks();
                SpawnNetworkControllerIfHost();

                OnJoinCodeReady?.Invoke(CurrentJoinCode);
                string waitLabel = PendingMatchConfig.PlayerCount > 2
                    ? $"Waiting for players ({PendingMatchConfig.PlayerCount}P {PendingMatchConfig.Format})..."
                    : "Waiting for Red opponent...";
                OnLobbyStatusChanged?.Invoke($"Room Ready! Code: {CurrentJoinCode} — {waitLabel}");
                return CurrentJoinCode;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PvPSessionManager] Host failed: {ex.Message}");
                OnLobbyError?.Invoke($"Could not create room: {ex.Message}");
                await LeaveSessionAsync();
                return "";
            }
            finally
            {
                IsBusy = false;
            }
        }

        public async Task<bool> JoinRelayMatchAsync(string joinCode)
        {
            if (IsBusy) return false;

            string sanitized = string.IsNullOrEmpty(joinCode) ? "" : joinCode.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(sanitized))
            {
                OnLobbyError?.Invoke("Please enter a room code.");
                return false;
            }

            IsBusy = true;
            _intentionalLeave = false;

            try
            {
                OnLobbyStatusChanged?.Invoke("Connecting to Unity Services...");
                await EnsureSignedInAsync();

                OnLobbyStatusChanged?.Invoke($"Joining room {sanitized}...");
                _activeSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(sanitized);
                CurrentJoinCode = sanitized;

                HookNetworkCallbacks();
                OnLobbyStatusChanged?.Invoke("Connected! Starting 1v1 PvP match...");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PvPSessionManager] Join failed: {ex.Message}");
                OnLobbyError?.Invoke($"Could not join room: {ex.Message}");
                await LeaveSessionAsync();
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        public bool HostDirectMatch(string listenAddress = "127.0.0.1", ushort port = 7777, MatchConfig matchConfig = null)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null)
            {
                OnLobbyError?.Invoke("NetworkManager missing in scene.");
                return false;
            }

            var utp = nm.GetComponent<UnityTransport>();
            if (utp != null)
            {
                utp.SetConnectionData(listenAddress, port, listenAddress);
            }

            _intentionalLeave = false;
            CurrentJoinCode = "";
            PendingJoinToken = "";
            ActiveMatchId = "";
            ActiveMatchIsRanked = false;
            PendingMatchConfig = matchConfig != null
                ? matchConfig.Clone()
                : MatchQueueUtility.CreateMatchConfigForFormat(MatchFormat.Duel1v1, Faction.Blue, allHumanSeats: true);
            LastRankedResult = null;
            if (!nm.StartHost())
            {
                OnLobbyError?.Invoke("Failed to start Direct Host.");
                return false;
            }

            HookNetworkCallbacks();
            SpawnNetworkControllerIfHost();
            OnLobbyStatusChanged?.Invoke($"Direct Host listening on {listenAddress}:{port}");
            return true;
        }

        public bool StartPrivateMatchNowWithAI()
        {
            if (_spawnedController == null || !_spawnedController.IsSpawned) return false;
            return _spawnedController.StartPrivateMatchWithAIFill();
        }

        public bool StartDedicatedServer(DedicatedServerLaunchConfig config)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null)
            {
                Debug.LogError("[DedicatedServer] NetworkManager missing in scene.");
                return false;
            }

            config ??= new DedicatedServerLaunchConfig { IsDedicatedServer = true };
            var utp = nm.GetComponent<UnityTransport>();
            if (utp != null)
            {
                utp.SetConnectionData("0.0.0.0", (ushort)config.Port, "0.0.0.0");
            }

            _intentionalLeave = false;
            CurrentJoinCode = "";
            PendingJoinToken = "";
            ActiveMatchId = config.MatchId ?? "";
            ActiveMatchIsRanked = config.Queue == MatchQueueType.Ranked;
            LastRankedResult = null;

            if (!nm.StartServer())
            {
                Debug.LogError($"[DedicatedServer] Failed to start server on 0.0.0.0:{config.Port}");
                return false;
            }

            HookNetworkCallbacks();
            SpawnNetworkControllerIfHost(config);
            Debug.Log($"[DedicatedServer] Listening on 0.0.0.0:{config.Port} | match={ActiveMatchId} | queue={config.Queue}");
            return true;
        }

        public bool JoinDirectMatch(string serverAddress = "127.0.0.1", ushort port = 7777)
        {
            return JoinDedicatedMatch(serverAddress, port, "", false, "");
        }

        public bool JoinDedicatedMatch(string serverHost, ushort port, string joinToken, bool isRanked, string matchId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null)
            {
                OnLobbyError?.Invoke("NetworkManager missing in scene.");
                return false;
            }

            var utp = nm.GetComponent<UnityTransport>();
            if (utp != null)
            {
                utp.SetConnectionData(serverHost, port);
            }

            _intentionalLeave = false;
            CurrentJoinCode = "";
            PendingJoinToken = joinToken ?? "";
            ActiveMatchId = matchId ?? "";
            ActiveMatchIsRanked = isRanked;
            LastRankedResult = null;

            if (!nm.StartClient())
            {
                OnLobbyError?.Invoke("Failed to connect to dedicated match server.");
                return false;
            }

            HookNetworkCallbacks();
            OnLobbyStatusChanged?.Invoke($"Connecting to match server {serverHost}:{port}...");
            return true;
        }

        private void SpawnNetworkControllerIfHost(DedicatedServerLaunchConfig dedicatedConfig = null)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || pvpControllerPrefab == null) return;
            if (_spawnedController != null && _spawnedController.IsSpawned) return;

            GameObject go = Instantiate(pvpControllerPrefab);
            var netObj = go.GetComponent<NetworkObject>();
            _spawnedController = go.GetComponent<PvPNetworkController>();
            if (_spawnedController != null)
            {
                if (dedicatedConfig != null)
                {
                    _spawnedController.ConfigureDedicatedServer(dedicatedConfig);
                }
                else
                {
                    _spawnedController.ConfigureMatchFormat(PendingMatchConfig);
                }
            }
            if (netObj != null && !netObj.IsSpawned)
            {
                netObj.Spawn(destroyWithScene: true);
            }
        }

        private void HookNetworkCallbacks()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnMatchExitCleanup -= ShutdownImmediate;
                GameManager.Instance.OnMatchExitCleanup += ShutdownImmediate;
            }
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;
            nm.OnClientDisconnectCallback -= HandleLocalClientDisconnected;
            nm.OnClientDisconnectCallback += HandleLocalClientDisconnected;
        }

        private void UnhookNetworkCallbacks()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnMatchExitCleanup -= ShutdownImmediate;
            }
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;
            nm.OnClientDisconnectCallback -= HandleLocalClientDisconnected;
        }

        private void HandleLocalClientDisconnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            if (!nm.IsServer && clientId == nm.LocalClientId && !_intentionalLeave)
            {
                GameState gmState = GameManager.Instance != null ? GameManager.Instance.State : GameState.Title;
                if (gmState == GameState.Victory || gmState == GameState.Defeat)
                {
                    ShutdownImmediate();
                    return;
                }

                string reason = !string.IsNullOrEmpty(nm.DisconnectReason)
                    ? nm.DisconnectReason
                    : "Server disconnected.";
                ShutdownImmediate();
                OnSessionClosed?.Invoke(reason);
                GameManager.Instance?.ReturnToTitle();
            }
        }

        public void ShutdownImmediate()
        {
            _intentionalLeave = true;
            UnhookNetworkCallbacks();

            ISession sessionToClose = _activeSession;
            _activeSession = null;
            CurrentJoinCode = "";
            PendingJoinToken = "";
            ActiveMatchId = "";
            ActiveMatchIsRanked = false;

            MatchmakingClient.Instance?.CancelQueueSilently();

            if (sessionToClose != null)
            {
                _ = CloseSessionSilentlyAsync(sessionToClose);
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                nm.Shutdown();
            }

            if (_spawnedController != null)
            {
                Destroy(_spawnedController.gameObject);
                _spawnedController = null;
            }
        }

        public async Task LeaveSessionAsync()
        {
            _intentionalLeave = true;
            UnhookNetworkCallbacks();

            ISession sessionToClose = _activeSession;
            _activeSession = null;
            CurrentJoinCode = "";

            if (sessionToClose != null)
            {
                await CloseSessionSilentlyAsync(sessionToClose);
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                nm.Shutdown();
            }
        }

        private static async Task CloseSessionSilentlyAsync(ISession session)
        {
            try
            {
                if (session.IsHost)
                {
                    IHostSession host = session.AsHost();
                    await host.DeleteAsync();
                }
                else
                {
                    await session.LeaveAsync();
                }
            }
            catch
            {
                // Session may already be closed
            }
        }
    }
}
