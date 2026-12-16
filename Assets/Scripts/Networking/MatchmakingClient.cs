using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using SunnySettlers.Core;

namespace SunnySettlers.Networking
{
    [Serializable]
    public struct PlayerProfileDto
    {
        public string playerId;
        public string displayName;
        public int elo;
        public string tier;
        public int rankedWins;
        public int rankedLosses;
        public int casualWins;
        public int casualLosses;
    }

    [Serializable]
    public struct LeaderboardEntryDto
    {
        public int rank;
        public string playerId;
        public string displayName;
        public int elo;
        public string tier;
        public int rankedWins;
        public int rankedLosses;
    }

    [Serializable]
    public struct LeaderboardResponseDto
    {
        public LeaderboardEntryDto[] entries;
    }

    [Serializable]
    public struct MatchAssignmentDto
    {
        public string matchId;
        public string queue;
        public string format;
        public int playerCount;
        public string serverHost;
        public int serverPort;
        public string joinToken;
        public string faction;
        public int teamId;
        public string opponentName;
        public int opponentElo;
        public int seed;
        public string serverVersion;
    }

    [Serializable]
    public struct HealthResponseDto
    {
        public bool ok;
        public string serverVersion;
        public string minClientVersion;
        public int activeMatches;
        public int maxConcurrentMatches;
        public int rankedQueueSize;
        public int casualQueueSize;
        public int public3pQueueSize;
        public int public4p2v2QueueSize;
        public int public4pFfaQueueSize;
    }

    /// <summary>
    /// UnityWebRequest client for the Sunny Settlers Coordinator:
    /// handles Ranked/Public queue join & polling, cancellation, player profile, and Top-10 leaderboard.
    /// </summary>
    public class MatchmakingClient : MonoBehaviour
    {
        public static MatchmakingClient Instance { get; private set; }

        [Serializable]
        private struct QueueJoinRequestDto
        {
            public string playerId;
            public string displayName;
            public string queue;
            public string clientVersion;
        }

        [Serializable]
        private struct QueueJoinResponseDto
        {
            public string ticketId;
            public string status;
            public int elo;
            public string tier;
            public string serverVersion;
            public string error;
        }

        [Serializable]
        private struct QueueStatusResponseDto
        {
            public string ticketId;
            public string status;
            public int queueSize;
            public int requiredPlayers;
            public int searchWindowElo;
            public string matchId;
            public string queue;
            public string format;
            public int playerCount;
            public string serverHost;
            public int serverPort;
            public string joinToken;
            public string faction;
            public int teamId;
            public string opponentName;
            public int opponentElo;
            public int seed;
            public string serverVersion;
            public string error;
        }

        public bool IsSearching { get; private set; }
        public MatchQueueType ActiveQueue { get; private set; }
        public string ActiveTicketId { get; private set; } = "";
        public string ActiveServerUrl { get; private set; } = DedicatedServerArgsParser.DefaultMatchmakingServerUrl;
        public string RemoteServerVersion { get; private set; } = "";
        public bool HasHealth { get; private set; }
        public HealthResponseDto LastHealth { get; private set; }

        public event Action<string, bool> OnQueueStatusUpdated;
        public event Action<PlayerProfileDto> OnProfileUpdated;
        public event Action<LeaderboardEntryDto[]> OnLeaderboardUpdated;
        public event Action<MatchAssignmentDto> OnMatchFound;
        public event Action<string> OnServerVersionUpdated;
        public event Action<HealthResponseDto> OnHealthUpdated;
        public event Action<string> OnMatchmakingError;

        private Coroutine _pollCoroutine;
        private float _searchStartTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (!Application.isBatchMode &&
                !DedicatedServerArgsParser.Parse(DedicatedServerArgsParser.SafeGetCommandLineArgs()).IsDedicatedServer)
            {
                FetchHealth(ResolveConfiguredServerUrl());
            }
        }

        public void SetRemoteServerVersion(string version)
        {
            string clean = string.IsNullOrWhiteSpace(version) ? "" : version.Trim();
            if (string.Equals(RemoteServerVersion, clean, StringComparison.Ordinal)) return;
            RemoteServerVersion = clean;
            OnServerVersionUpdated?.Invoke(RemoteServerVersion);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static string ResolveConfiguredServerUrl()
        {
            var settings = GameManager.Instance != null && GameManager.Instance.Platform != null
                ? GameManager.Instance.Platform.LoadSettings()
                : null;
            return DedicatedServerArgsParser.ResolveMatchmakingServerUrl(
                settings != null ? settings.MatchmakingServerUrl : null,
                DedicatedServerArgsParser.SafeGetCommandLineArgs(),
                DedicatedServerArgsParser.SafeGetEnvVar("SUNNY_MATCHMAKER_URL"));
        }

        public void JoinQueue(MatchQueueType queue, string serverUrl, string playerId, string displayName)
        {
            CancelQueueSilently();
            ActiveServerUrl = DedicatedServerArgsParser.NormalizeUrl(serverUrl);
            ActiveQueue = queue;
            IsSearching = true;
            _searchStartTime = Time.realtimeSinceStartup;
            _pollCoroutine = StartCoroutine(JoinAndPollCoroutine(queue, ActiveServerUrl, playerId, displayName));
        }

        public void CancelQueue()
        {
            CancelQueueSilently();
            OnQueueStatusUpdated?.Invoke("Matchmaking cancelled.", false);
        }

        public void CancelQueueSilently()
        {
            string ticketToDelete = ActiveTicketId;
            string url = ActiveServerUrl;

            if (_pollCoroutine != null)
            {
                StopCoroutine(_pollCoroutine);
                _pollCoroutine = null;
            }

            IsSearching = false;
            ActiveTicketId = "";

            if (!string.IsNullOrEmpty(ticketToDelete) && !string.IsNullOrEmpty(url))
            {
                StartCoroutine(DeleteTicketCoroutine(url, ticketToDelete));
            }
        }

        public void FetchProfile(string serverUrl, string playerId, Action<PlayerProfileDto> onDone = null, Action<string> onError = null)
        {
            string cleanUrl = DedicatedServerArgsParser.NormalizeUrl(serverUrl);
            StartCoroutine(FetchProfileCoroutine(cleanUrl, playerId, onDone, onError));
        }

        public void FetchLeaderboard(string serverUrl, int limit = 10, Action<LeaderboardResponseDto> onDone = null, Action<string> onError = null)
        {
            string cleanUrl = DedicatedServerArgsParser.NormalizeUrl(serverUrl);
            StartCoroutine(FetchLeaderboardCoroutine(cleanUrl, limit, onDone, onError));
        }

        public void FetchHealth(string serverUrl, Action<HealthResponseDto> onDone = null, Action<string> onError = null)
        {
            string cleanUrl = DedicatedServerArgsParser.NormalizeUrl(serverUrl);
            StartCoroutine(FetchHealthCoroutine(cleanUrl, onDone, onError));
        }

        private IEnumerator JoinAndPollCoroutine(MatchQueueType queue, string serverUrl, string playerId, string displayName)
        {
            string queueLabel = MatchQueueUtility.ToDisplayName(queue);
            OnQueueStatusUpdated?.Invoke($"Connecting to {queueLabel} queue...", true);

            string reqJson = JsonUtility.ToJson(new QueueJoinRequestDto
            {
                playerId = string.IsNullOrEmpty(playerId) ? Guid.NewGuid().ToString("N") : playerId,
                displayName = MatchmakingRatingUtility.SanitizeDisplayName(displayName),
                queue = MatchQueueUtility.ToWireName(queue),
                clientVersion = Application.version
            });

            byte[] bodyBytes = Encoding.UTF8.GetBytes(reqJson);
            using (var req = new UnityWebRequest($"{serverUrl}/api/queue/join", UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(bodyBytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 8;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    IsSearching = false;
                    _pollCoroutine = null;
                    string serverMsg = "";
                    try
                    {
                        if (req.downloadHandler != null && !string.IsNullOrEmpty(req.downloadHandler.text))
                        {
                            var errDto = JsonUtility.FromJson<QueueJoinResponseDto>(req.downloadHandler.text);
                            if (!string.IsNullOrEmpty(errDto.error)) serverMsg = errDto.error;
                        }
                    }
                    catch
                    {
                        serverMsg = "";
                    }
                    string err = !string.IsNullOrEmpty(serverMsg)
                        ? serverMsg
                        : $"Matchmaker unreachable ({serverUrl}): {req.error}";
                    OnQueueStatusUpdated?.Invoke(err, false);
                    OnMatchmakingError?.Invoke(err);
                    yield break;
                }

                QueueJoinResponseDto resp;
                try
                {
                    resp = JsonUtility.FromJson<QueueJoinResponseDto>(req.downloadHandler.text);
                }
                catch (Exception ex)
                {
                    IsSearching = false;
                    _pollCoroutine = null;
                    string err = $"Invalid matchmaker response: {ex.Message}";
                    OnQueueStatusUpdated?.Invoke(err, false);
                    OnMatchmakingError?.Invoke(err);
                    yield break;
                }

                if (string.IsNullOrEmpty(resp.ticketId))
                {
                    IsSearching = false;
                    _pollCoroutine = null;
                    string err = !string.IsNullOrEmpty(resp.error) ? resp.error : "Failed to join matchmaking queue.";
                    OnQueueStatusUpdated?.Invoke(err, false);
                    OnMatchmakingError?.Invoke(err);
                    yield break;
                }

                ActiveTicketId = resp.ticketId;
                if (!string.IsNullOrEmpty(resp.serverVersion)) SetRemoteServerVersion(resp.serverVersion);
                OnQueueStatusUpdated?.Invoke($"Searching {queueLabel} (Rating {resp.elo} · {resp.tier})...", true);
            }

            while (IsSearching && !string.IsNullOrEmpty(ActiveTicketId))
            {
                using (var poll = UnityWebRequest.Get($"{serverUrl}/api/queue/status/{ActiveTicketId}"))
                {
                    poll.timeout = 8;
                    yield return poll.SendWebRequest();

                    if (poll.result != UnityWebRequest.Result.Success)
                    {
                        IsSearching = false;
                        ActiveTicketId = "";
                        _pollCoroutine = null;
                        string err = $"Lost connection to matchmaker: {poll.error}";
                        OnQueueStatusUpdated?.Invoke(err, false);
                        OnMatchmakingError?.Invoke(err);
                        yield break;
                    }

                    QueueStatusResponseDto statusDto = default;
                    bool parseOk = false;
                    try
                    {
                        statusDto = JsonUtility.FromJson<QueueStatusResponseDto>(poll.downloadHandler.text);
                        parseOk = true;
                    }
                    catch
                    {
                        parseOk = false;
                    }
                    if (!parseOk)
                    {
                        yield return new WaitForSecondsRealtime(1.5f);
                        continue;
                    }

                    if (string.Equals(statusDto.status, "matched", StringComparison.OrdinalIgnoreCase))
                    {
                        IsSearching = false;
                        ActiveTicketId = "";
                        _pollCoroutine = null;

                        string host = string.IsNullOrEmpty(statusDto.serverHost)
                            ? ExtractHostFromUrl(serverUrl)
                            : statusDto.serverHost;

                        var assignment = new MatchAssignmentDto
                        {
                            matchId = statusDto.matchId,
                            queue = statusDto.queue,
                            format = !string.IsNullOrEmpty(statusDto.format) ? statusDto.format : MatchQueueUtility.FormatToWireName(MatchQueueUtility.GetFormat(queue)),
                            playerCount = statusDto.playerCount > 0 ? statusDto.playerCount : MatchQueueUtility.GetPlayerCount(queue),
                            serverHost = host,
                            serverPort = statusDto.serverPort > 0 ? statusDto.serverPort : 7777,
                            joinToken = statusDto.joinToken,
                            faction = statusDto.faction,
                            teamId = statusDto.teamId,
                            opponentName = statusDto.opponentName,
                            opponentElo = statusDto.opponentElo,
                            seed = statusDto.seed,
                            serverVersion = statusDto.serverVersion
                        };
                        if (!string.IsNullOrEmpty(statusDto.serverVersion)) SetRemoteServerVersion(statusDto.serverVersion);

                        string matchSummary = assignment.playerCount >= 3
                            ? $"{assignment.playerCount}P Match found ({assignment.faction})! Connecting..."
                            : $"Match found vs {assignment.opponentName} ({assignment.opponentElo})! Connecting...";
                        OnQueueStatusUpdated?.Invoke(matchSummary, false);
                        OnMatchFound?.Invoke(assignment);

                        bool isRanked = string.Equals(assignment.queue, "ranked", StringComparison.OrdinalIgnoreCase);
                        PvPSessionManager.Instance?.JoinDedicatedMatch(
                            assignment.serverHost,
                            (ushort)assignment.serverPort,
                            assignment.joinToken,
                            isRanked,
                            assignment.matchId);
                        yield break;
                    }

                    if (string.Equals(statusDto.status, "error", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(statusDto.status, "expired", StringComparison.OrdinalIgnoreCase))
                    {
                        IsSearching = false;
                        ActiveTicketId = "";
                        _pollCoroutine = null;
                        string err = !string.IsNullOrEmpty(statusDto.error) ? statusDto.error : $"Ticket {statusDto.status}.";
                        OnQueueStatusUpdated?.Invoke(err, false);
                        OnMatchmakingError?.Invoke(err);
                        yield break;
                    }

                    int elapsedSec = Mathf.RoundToInt(Time.realtimeSinceStartup - _searchStartTime);
                    int reqPlayers = statusDto.requiredPlayers > 0 ? statusDto.requiredPlayers : MatchQueueUtility.GetPlayerCount(queue);
                    string windowTxt = queue == MatchQueueType.Ranked
                        ? (statusDto.searchWindowElo > 0 ? $" ±{statusDto.searchWindowElo} Rating" : " (any Rating)")
                        : "";
                    string countTxt = reqPlayers >= 3
                        ? $"{Mathf.Max(1, statusDto.queueSize)}/{reqPlayers} players"
                        : $"{Mathf.Max(1, statusDto.queueSize)} in queue";
                    OnQueueStatusUpdated?.Invoke(
                        $"Searching {queueLabel}{windowTxt}... {elapsedSec}s | {countTxt}",
                        true);
                }

                yield return new WaitForSecondsRealtime(1.5f);
            }
        }

        private IEnumerator DeleteTicketCoroutine(string serverUrl, string ticketId)
        {
            using var req = UnityWebRequest.Delete($"{serverUrl}/api/queue/{ticketId}");
            req.timeout = 4;
            yield return req.SendWebRequest();
        }

        private IEnumerator FetchProfileCoroutine(string serverUrl, string playerId, Action<PlayerProfileDto> onDone, Action<string> onError)
        {
            string url = $"{serverUrl}/api/profile/{UnityWebRequest.EscapeURL(playerId ?? "")}";
            using var req = UnityWebRequest.Get(url);
            req.timeout = 6;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(req.error);
                yield break;
            }

            try
            {
                var dto = JsonUtility.FromJson<PlayerProfileDto>(req.downloadHandler.text);
                OnProfileUpdated?.Invoke(dto);
                onDone?.Invoke(dto);
            }
            catch (Exception ex)
            {
                onError?.Invoke(ex.Message);
            }
        }

        private IEnumerator FetchHealthCoroutine(string serverUrl, Action<HealthResponseDto> onDone, Action<string> onError)
        {
            string url = $"{serverUrl}/health";
            using var req = UnityWebRequest.Get(url);
            req.timeout = 4;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(req.error);
                yield break;
            }

            try
            {
                var dto = JsonUtility.FromJson<HealthResponseDto>(req.downloadHandler.text);
                HasHealth = dto.ok;
                LastHealth = dto;
                if (!string.IsNullOrEmpty(dto.serverVersion))
                {
                    SetRemoteServerVersion(dto.serverVersion);
                }
                OnHealthUpdated?.Invoke(dto);
                onDone?.Invoke(dto);
            }
            catch (Exception ex)
            {
                onError?.Invoke(ex.Message);
            }
        }

        private IEnumerator FetchLeaderboardCoroutine(string serverUrl, int limit, Action<LeaderboardResponseDto> onDone, Action<string> onError)
        {
            string url = $"{serverUrl}/api/leaderboard?limit={Mathf.Clamp(limit, 1, 50)}";
            using var req = UnityWebRequest.Get(url);
            req.timeout = 6;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(req.error);
                yield break;
            }

            try
            {
                var dto = JsonUtility.FromJson<LeaderboardResponseDto>(req.downloadHandler.text);
                OnLeaderboardUpdated?.Invoke(dto.entries ?? Array.Empty<LeaderboardEntryDto>());
                onDone?.Invoke(dto);
            }
            catch (Exception ex)
            {
                onError?.Invoke(ex.Message);
            }
        }

        private static string ExtractHostFromUrl(string serverUrl)
        {
            try
            {
                var uri = new Uri(serverUrl);
                return string.IsNullOrEmpty(uri.Host) ? "127.0.0.1" : uri.Host;
            }
            catch
            {
                return "127.0.0.1";
            }
        }
    }
}
