using System;
using System.Globalization;

namespace SunnySettlers.Core
{
    public enum MatchQueueType
    {
        Casual = 0,
        Ranked = 1
    }

    public struct EloMatchDelta
    {
        public int WinnerBefore;
        public int WinnerAfter;
        public int WinnerDelta;
        public int LoserBefore;
        public int LoserAfter;
        public int LoserDelta;
    }

    /// <summary>
    /// Pure EditMode-testable ELO rating math, tier naming, and per-client visibility helpers.
    /// </summary>
    public static class MatchmakingRatingUtility
    {
        public const int StartingElo = 1000;
        public const int DefaultKFactor = 32;
        public const int MinElo = 100;

        public static EloMatchDelta ComputeEloUpdate(int winnerElo, int loserElo, int kFactor = DefaultKFactor)
        {
            double expectedWinner = 1.0 / (1.0 + Math.Pow(10.0, (loserElo - winnerElo) / 400.0));
            int delta = Math.Max(1, (int)Math.Round(kFactor * (1.0 - expectedWinner), MidpointRounding.AwayFromZero));

            int winnerAfter = winnerElo + delta;
            int loserAfter = Math.Max(MinElo, loserElo - delta);

            return new EloMatchDelta
            {
                WinnerBefore = winnerElo,
                WinnerAfter = winnerAfter,
                WinnerDelta = winnerAfter - winnerElo,
                LoserBefore = loserElo,
                LoserAfter = loserAfter,
                LoserDelta = loserAfter - loserElo
            };
        }

        public static string GetRankTier(int elo)
        {
            if (elo < 900) return "Wood";
            if (elo < 1100) return "Bronze";
            if (elo < 1300) return "Silver";
            if (elo < 1500) return "Gold";
            if (elo < 1700) return "Platinum";
            return "Crown";
        }

        public static string FormatDelta(int delta)
        {
            return delta > 0 ? $"+{delta}" : delta.ToString(CultureInfo.InvariantCulture);
        }

        public static string FormatVersionBadge(string clientVersion, string serverVersion, MatchMode mode, bool isRanked)
        {
            string cleanClient = string.IsNullOrWhiteSpace(clientVersion) ? "0.0.0" : clientVersion.Trim();
            string cleanServer = string.IsNullOrWhiteSpace(serverVersion) ? "" : serverVersion.Trim();

            string baseText = (!string.IsNullOrEmpty(cleanServer) &&
                               !string.Equals(cleanClient, cleanServer, StringComparison.OrdinalIgnoreCase))
                ? $"Client v{cleanClient} · Server v{cleanServer}"
                : $"v{cleanClient}";

            if (mode == MatchMode.OnlinePvPHost)
            {
                return $"{baseText} · PvP Host";
            }
            if (mode == MatchMode.OnlinePvPClient)
            {
                return isRanked ? $"{baseText} · Ranked" : $"{baseText} · PvP Client";
            }
            return baseText;
        }

        public static bool ShouldExposeBarracksTrainProgress(Faction buildingOwner, Faction viewerFaction)
        {
            return viewerFaction != Faction.None && buildingOwner == viewerFaction;
        }

        public static string SanitizeDisplayName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Settler";
            string trimmed = raw.Trim();
            if (trimmed.Length > 18) trimmed = trimmed.Substring(0, 18);
            return string.IsNullOrEmpty(trimmed) ? "Settler" : trimmed;
        }
    }

    public sealed class DedicatedServerLaunchConfig
    {
        public bool IsDedicatedServer;
        public int Port = 7777;
        public string MatchId = "";
        public MatchQueueType Queue = MatchQueueType.Casual;
        public int Seed;
        public string BlueToken = "";
        public string RedToken = "";
        public string BlueName = "Blue";
        public string RedName = "Red";
        public int BlueElo = MatchmakingRatingUtility.StartingElo;
        public int RedElo = MatchmakingRatingUtility.StartingElo;
        public string CoordinatorUrl = "";
        public string ServerSecret = "";
        public float NoShowTimeoutSeconds = 45f;
        public int TargetTickRate = 30;
        public string ServerVersion = "";
    }

    /// <summary>
    /// Parses dedicated server launch flags and matchmaking endpoint overrides without Unity Netcode dependencies.
    /// </summary>
    public static class DedicatedServerArgsParser
    {
        public const string DefaultMatchmakingServerUrl = "https://sunnysettlers.markeyev.ru";

        public static string[] SafeGetCommandLineArgs()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Array.Empty<string>();
#else
            try
            {
                return Environment.GetCommandLineArgs() ?? Array.Empty<string>();
            }
            catch
            {
                return Array.Empty<string>();
            }
#endif
        }

        public static string SafeGetEnvVar(string name)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return "";
#else
            try
            {
                return Environment.GetEnvironmentVariable(name) ?? "";
            }
            catch
            {
                return "";
            }
#endif
        }

        public static DedicatedServerLaunchConfig Parse(string[] args)
        {
            var cfg = new DedicatedServerLaunchConfig();
            if (args == null) return cfg;

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-dedicated-server", StringComparison.OrdinalIgnoreCase))
                {
                    cfg.IsDedicatedServer = true;
                    break;
                }
            }

            if (TryGetCliArgValue(args, "-port", out string portStr) &&
                int.TryParse(portStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) &&
                port > 0 && port <= 65535)
            {
                cfg.Port = port;
            }

            if (TryGetCliArgValue(args, "-match-id", out string matchId))
            {
                cfg.MatchId = matchId.Trim();
            }

            if (TryGetCliArgValue(args, "-queue", out string queueStr))
            {
                cfg.Queue = string.Equals(queueStr.Trim(), "ranked", StringComparison.OrdinalIgnoreCase)
                    ? MatchQueueType.Ranked
                    : MatchQueueType.Casual;
            }

            if (TryGetCliArgValue(args, "-seed", out string seedStr) &&
                int.TryParse(seedStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) &&
                seed > 0)
            {
                cfg.Seed = seed;
            }

            if (TryGetCliArgValue(args, "-blue-token", out string blueTok)) cfg.BlueToken = blueTok.Trim();
            if (TryGetCliArgValue(args, "-red-token", out string redTok)) cfg.RedToken = redTok.Trim();
            if (TryGetCliArgValue(args, "-blue-name", out string blueName) && !string.IsNullOrWhiteSpace(blueName))
            {
                cfg.BlueName = MatchmakingRatingUtility.SanitizeDisplayName(blueName);
            }
            if (TryGetCliArgValue(args, "-red-name", out string redName) && !string.IsNullOrWhiteSpace(redName))
            {
                cfg.RedName = MatchmakingRatingUtility.SanitizeDisplayName(redName);
            }

            if (TryGetCliArgValue(args, "-blue-elo", out string blueEloStr) &&
                int.TryParse(blueEloStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int blueElo))
            {
                cfg.BlueElo = Math.Max(MatchmakingRatingUtility.MinElo, blueElo);
            }

            if (TryGetCliArgValue(args, "-red-elo", out string redEloStr) &&
                int.TryParse(redEloStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int redElo))
            {
                cfg.RedElo = Math.Max(MatchmakingRatingUtility.MinElo, redElo);
            }

            if (TryGetCliArgValue(args, "-coordinator-url", out string coordUrl))
            {
                cfg.CoordinatorUrl = coordUrl.Trim().TrimEnd('/');
            }

            if (TryGetCliArgValue(args, "-server-secret", out string secret))
            {
                cfg.ServerSecret = secret.Trim();
            }

            if (TryGetCliArgValue(args, "-noshow-timeout", out string timeoutStr) &&
                float.TryParse(timeoutStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float timeoutSec) &&
                timeoutSec >= 1f)
            {
                cfg.NoShowTimeoutSeconds = timeoutSec;
            }

            if (TryGetCliArgValue(args, "-server-version", out string serverVer))
            {
                cfg.ServerVersion = serverVer.Trim();
            }

            return cfg;
        }

        public static bool TryGetCliArgValue(string[] args, string flag, out string value)
        {
            value = "";
            if (args == null || string.IsNullOrEmpty(flag)) return false;

            string prefixEq = flag + "=";
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.IsNullOrEmpty(arg)) continue;

                if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length && args[i + 1] != null)
                    {
                        value = args[i + 1];
                        return true;
                    }
                    return false;
                }

                if (arg.StartsWith(prefixEq, StringComparison.OrdinalIgnoreCase))
                {
                    value = arg.Substring(prefixEq.Length);
                    return true;
                }
            }
            return false;
        }

        public static string ResolveMatchmakingServerUrl(string savedUrl, string[] args, string envUrl)
        {
            if (TryGetCliArgValue(args, "-matchmaking-url", out string cliUrl) && !string.IsNullOrWhiteSpace(cliUrl))
            {
                return NormalizeUrl(cliUrl);
            }
            if (!string.IsNullOrWhiteSpace(envUrl))
            {
                return NormalizeUrl(envUrl);
            }
            if (!string.IsNullOrWhiteSpace(savedUrl))
            {
                return NormalizeUrl(savedUrl);
            }
            return DefaultMatchmakingServerUrl;
        }

        public static string NormalizeUrl(string url)
        {
            return string.IsNullOrWhiteSpace(url) ? DefaultMatchmakingServerUrl : url.Trim().TrimEnd('/');
        }
    }
}
