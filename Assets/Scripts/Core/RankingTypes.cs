using System;
using System.Globalization;

namespace SunnySettlers.Core
{
    public enum MatchQueueType
    {
        Casual = 0,
        Ranked = 1,
        Public3P = 2,
        Public4PTeams2v2 = 3,
        Public4PFreeForAll = 4
    }

    public static class MatchQueueUtility
    {
        public static string ToWireName(MatchQueueType queue)
        {
            switch (queue)
            {
                case MatchQueueType.Ranked: return "ranked";
                case MatchQueueType.Public3P: return "public_3p";
                case MatchQueueType.Public4PTeams2v2: return "public_4p_2v2";
                case MatchQueueType.Public4PFreeForAll: return "public_4p_ffa";
                default: return "casual";
            }
        }

        public static MatchQueueType ParseWireName(string raw)
        {
            switch ((raw ?? "").Trim().ToLowerInvariant())
            {
                case "ranked": return MatchQueueType.Ranked;
                case "public_3p": return MatchQueueType.Public3P;
                case "public_4p_2v2": return MatchQueueType.Public4PTeams2v2;
                case "public_4p_ffa": return MatchQueueType.Public4PFreeForAll;
                default: return MatchQueueType.Casual;
            }
        }

        public static string ToDisplayName(MatchQueueType queue)
        {
            switch (queue)
            {
                case MatchQueueType.Ranked: return "Ranked 1v1";
                case MatchQueueType.Public3P: return "3-Player Free-for-All";
                case MatchQueueType.Public4PTeams2v2: return "2v2 Teams";
                case MatchQueueType.Public4PFreeForAll: return "4-Player Free-for-All";
                default: return "Casual 1v1";
            }
        }

        public static string FormatToDisplayName(MatchFormat format)
        {
            switch (format)
            {
                case MatchFormat.FreeForAll3P: return "3-Player Free-for-All";
                case MatchFormat.Teams2v2: return "2v2 Teams";
                case MatchFormat.FreeForAll4P: return "4-Player Free-for-All";
                default: return "1v1 Duel";
            }
        }

        public static MatchFormat GetFormat(MatchQueueType queue)
        {
            switch (queue)
            {
                case MatchQueueType.Public3P: return MatchFormat.FreeForAll3P;
                case MatchQueueType.Public4PTeams2v2: return MatchFormat.Teams2v2;
                case MatchQueueType.Public4PFreeForAll: return MatchFormat.FreeForAll4P;
                default: return MatchFormat.Duel1v1;
            }
        }

        public static int GetPlayerCount(MatchQueueType queue)
        {
            switch (queue)
            {
                case MatchQueueType.Public3P: return 3;
                case MatchQueueType.Public4PTeams2v2:
                case MatchQueueType.Public4PFreeForAll: return 4;
                default: return 2;
            }
        }

        public static bool IsRanked(MatchQueueType queue) => queue == MatchQueueType.Ranked;

        public static string FormatToWireName(MatchFormat format)
        {
            switch (format)
            {
                case MatchFormat.FreeForAll3P: return "ffa3p";
                case MatchFormat.Teams2v2: return "teams2v2";
                case MatchFormat.FreeForAll4P: return "ffa4p";
                default: return "duel1v1";
            }
        }

        public static MatchFormat ParseFormatWireName(string raw)
        {
            switch ((raw ?? "").Trim().ToLowerInvariant())
            {
                case "ffa3p":
                case "3p":
                case "freeforall3p": return MatchFormat.FreeForAll3P;
                case "teams2v2":
                case "4p_2v2":
                case "2v2": return MatchFormat.Teams2v2;
                case "ffa4p":
                case "4p":
                case "freeforall4p": return MatchFormat.FreeForAll4P;
                default: return MatchFormat.Duel1v1;
            }
        }

        public static MatchConfig CreateMatchConfigForFormat(MatchFormat format, Faction localFaction, bool allHumanSeats = true)
        {
            bool fillAi = !allHumanSeats;
            switch (format)
            {
                case MatchFormat.FreeForAll3P:
                    return MatchConfig.Create3PFreeForAll(localFaction, fillAi);
                case MatchFormat.Teams2v2:
                    return MatchConfig.Create4PTeams2v2(localFaction, fillAi);
                case MatchFormat.FreeForAll4P:
                    return MatchConfig.Create4PFreeForAll(localFaction, fillAi);
                default:
                    return MatchConfig.Create1v1(localFaction, fillAi);
            }
        }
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
        public MatchFormat Format = MatchFormat.Duel1v1;
        public int PlayerCount = 2;
        public int Seed;
        public string BlueToken = "";
        public string RedToken = "";
        public string GoldToken = "";
        public string PurpleToken = "";
        public string BlueName = "Blue";
        public string RedName = "Red";
        public string GoldName = "Gold";
        public string PurpleName = "Purple";
        public int BlueElo = MatchmakingRatingUtility.StartingElo;
        public int RedElo = MatchmakingRatingUtility.StartingElo;
        public int GoldElo = MatchmakingRatingUtility.StartingElo;
        public int PurpleElo = MatchmakingRatingUtility.StartingElo;
        public string CoordinatorUrl = "";
        public string ServerSecret = "";
        public float NoShowTimeoutSeconds = 45f;
        public int TargetTickRate = 30;
        public string ServerVersion = "";

        public bool HasAnyToken =>
            !string.IsNullOrEmpty(BlueToken) ||
            !string.IsNullOrEmpty(RedToken) ||
            !string.IsNullOrEmpty(GoldToken) ||
            !string.IsNullOrEmpty(PurpleToken);

        public string GetToken(Faction faction)
        {
            switch (faction)
            {
                case Faction.Blue: return BlueToken;
                case Faction.Red: return RedToken;
                case Faction.Gold: return GoldToken;
                case Faction.Purple: return PurpleToken;
                default: return "";
            }
        }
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
                cfg.Queue = MatchQueueUtility.ParseWireName(queueStr);
            }
            cfg.Format = MatchQueueUtility.GetFormat(cfg.Queue);
            cfg.PlayerCount = MatchQueueUtility.GetPlayerCount(cfg.Queue);

            if (TryGetCliArgValue(args, "-format", out string formatStr))
            {
                cfg.Format = MatchQueueUtility.ParseFormatWireName(formatStr);
                cfg.PlayerCount = cfg.Format == MatchFormat.Duel1v1 ? 2 : (cfg.Format == MatchFormat.FreeForAll3P ? 3 : 4);
            }

            if (TryGetCliArgValue(args, "-player-count", out string pcStr) &&
                int.TryParse(pcStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pc))
            {
                cfg.PlayerCount = Math.Max(2, Math.Min(4, pc));
            }

            if (TryGetCliArgValue(args, "-seed", out string seedStr) &&
                int.TryParse(seedStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) &&
                seed > 0)
            {
                cfg.Seed = seed;
            }

            if (TryGetCliArgValue(args, "-blue-token", out string blueTok)) cfg.BlueToken = blueTok.Trim();
            if (TryGetCliArgValue(args, "-red-token", out string redTok)) cfg.RedToken = redTok.Trim();
            if (TryGetCliArgValue(args, "-gold-token", out string goldTok)) cfg.GoldToken = goldTok.Trim();
            if (TryGetCliArgValue(args, "-purple-token", out string purpleTok)) cfg.PurpleToken = purpleTok.Trim();
            if (TryGetCliArgValue(args, "-blue-name", out string blueName) && !string.IsNullOrWhiteSpace(blueName))
            {
                cfg.BlueName = MatchmakingRatingUtility.SanitizeDisplayName(blueName);
            }
            if (TryGetCliArgValue(args, "-red-name", out string redName) && !string.IsNullOrWhiteSpace(redName))
            {
                cfg.RedName = MatchmakingRatingUtility.SanitizeDisplayName(redName);
            }
            if (TryGetCliArgValue(args, "-gold-name", out string goldName) && !string.IsNullOrWhiteSpace(goldName))
            {
                cfg.GoldName = MatchmakingRatingUtility.SanitizeDisplayName(goldName);
            }
            if (TryGetCliArgValue(args, "-purple-name", out string purpleName) && !string.IsNullOrWhiteSpace(purpleName))
            {
                cfg.PurpleName = MatchmakingRatingUtility.SanitizeDisplayName(purpleName);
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

            if (TryGetCliArgValue(args, "-gold-elo", out string goldEloStr) &&
                int.TryParse(goldEloStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int goldElo))
            {
                cfg.GoldElo = Math.Max(MatchmakingRatingUtility.MinElo, goldElo);
            }

            if (TryGetCliArgValue(args, "-purple-elo", out string purpleEloStr) &&
                int.TryParse(purpleEloStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int purpleElo))
            {
                cfg.PurpleElo = Math.Max(MatchmakingRatingUtility.MinElo, purpleElo);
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
