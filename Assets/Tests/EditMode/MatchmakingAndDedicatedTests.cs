using NUnit.Framework;
using SunnySettlers.Audio;
using SunnySettlers.Core;
using SunnySettlers.Networking;

namespace SunnySettlers.Tests.EditMode
{
    public class MatchmakingAndDedicatedTests
    {
        [Test]
        public void ComputeEloUpdate_HandlesEqualUpsetAndFloor()
        {
            Assert.AreEqual(1000, MatchmakingRatingUtility.StartingElo);
            Assert.AreEqual(32, MatchmakingRatingUtility.DefaultKFactor);

            EloMatchDelta equal = MatchmakingRatingUtility.ComputeEloUpdate(1000, 1000);
            Assert.AreEqual(16, equal.WinnerDelta);
            Assert.AreEqual(-16, equal.LoserDelta);
            Assert.AreEqual(1016, equal.WinnerAfter);
            Assert.AreEqual(984, equal.LoserAfter);

            EloMatchDelta upset = MatchmakingRatingUtility.ComputeEloUpdate(900, 1200);
            EloMatchDelta expected = MatchmakingRatingUtility.ComputeEloUpdate(1200, 900);
            Assert.Greater(upset.WinnerDelta, expected.WinnerDelta);
            Assert.GreaterOrEqual(expected.WinnerDelta, 1);

            EloMatchDelta floored = MatchmakingRatingUtility.ComputeEloUpdate(100, 101);
            Assert.AreEqual(100, floored.LoserAfter);
            Assert.AreEqual(-1, floored.LoserDelta);
        }

        [Test]
        public void RankTiers_AndDeltaFormatting_MatchThresholds()
        {
            Assert.AreEqual("Wood", MatchmakingRatingUtility.GetRankTier(850));
            Assert.AreEqual("Bronze", MatchmakingRatingUtility.GetRankTier(1000));
            Assert.AreEqual("Silver", MatchmakingRatingUtility.GetRankTier(1150));
            Assert.AreEqual("Gold", MatchmakingRatingUtility.GetRankTier(1350));
            Assert.AreEqual("Platinum", MatchmakingRatingUtility.GetRankTier(1550));
            Assert.AreEqual("Crown", MatchmakingRatingUtility.GetRankTier(1750));

            Assert.AreEqual("+16", MatchmakingRatingUtility.FormatDelta(16));
            Assert.AreEqual("0", MatchmakingRatingUtility.FormatDelta(0));
            Assert.AreEqual("-16", MatchmakingRatingUtility.FormatDelta(-16));
        }

        [Test]
        public void DedicatedServerArgsParser_ParsesFlagsAndUrlPrecedence()
        {
            var args = new[]
            {
                "-batchmode",
                "-nographics",
                "-dedicated-server",
                "-port", "7788",
                "-match-id", "m_abc123",
                "-queue", "ranked",
                "-seed", "4242",
                "-blue-token", "btok",
                "-red-token", "rtok",
                "-blue-name", "Alice",
                "-red-name", "Bob",
                "-blue-elo", "1050",
                "-red-elo", "990",
                "-coordinator-url", "http://127.0.0.1:8080/",
                "-server-secret", "sec999",
                "-noshow-timeout=25",
                "-server-version", "0.27.5"
            };

            DedicatedServerLaunchConfig cfg = DedicatedServerArgsParser.Parse(args);
            Assert.IsTrue(cfg.IsDedicatedServer);
            Assert.AreEqual(7788, cfg.Port);
            Assert.AreEqual("m_abc123", cfg.MatchId);
            Assert.AreEqual(MatchQueueType.Ranked, cfg.Queue);
            Assert.AreEqual(4242, cfg.Seed);
            Assert.AreEqual("btok", cfg.BlueToken);
            Assert.AreEqual("rtok", cfg.RedToken);
            Assert.AreEqual("Alice", cfg.BlueName);
            Assert.AreEqual("Bob", cfg.RedName);
            Assert.AreEqual(1050, cfg.BlueElo);
            Assert.AreEqual(990, cfg.RedElo);
            Assert.AreEqual("http://127.0.0.1:8080", cfg.CoordinatorUrl);
            Assert.AreEqual("sec999", cfg.ServerSecret);
            Assert.AreEqual(25f, cfg.NoShowTimeoutSeconds, 0.01f);
            Assert.AreEqual("0.27.5", cfg.ServerVersion);

            string cliWin = DedicatedServerArgsParser.ResolveMatchmakingServerUrl(
                "http://saved:8080",
                new[] { "-matchmaking-url", "http://cli:9090/" },
                "http://env:8080");
            Assert.AreEqual("http://cli:9090", cliWin);

            string envWin = DedicatedServerArgsParser.ResolveMatchmakingServerUrl(
                "http://saved:8080",
                new string[0],
                "http://env:8081/");
            Assert.AreEqual("http://env:8081", envWin);

            string savedWin = DedicatedServerArgsParser.ResolveMatchmakingServerUrl(
                "http://saved:8082/",
                null,
                "");
            Assert.AreEqual("http://saved:8082", savedWin);
        }

        [Test]
        public void FormatVersionBadge_HidesServerWhenEqualOrEmpty_ShowsBothWhenDifferent()
        {
            Assert.AreEqual("v0.27.0", MatchmakingRatingUtility.FormatVersionBadge("0.27.0", "", MatchMode.SinglePlayerVsAI, false));
            Assert.AreEqual("v0.27.0", MatchmakingRatingUtility.FormatVersionBadge("0.27.0", "0.27.0", MatchMode.SinglePlayerVsAI, false));
            Assert.AreEqual("v0.27.0 · Ranked", MatchmakingRatingUtility.FormatVersionBadge("0.27.0", "0.27.0", MatchMode.OnlinePvPClient, true));

            Assert.AreEqual("Client v0.27.0 · Server v0.26.0", MatchmakingRatingUtility.FormatVersionBadge("0.27.0", "0.26.0", MatchMode.SinglePlayerVsAI, false));
            Assert.AreEqual("Client v0.27.0 · Server v0.28.0 · Ranked", MatchmakingRatingUtility.FormatVersionBadge("0.27.0", "0.28.0", MatchMode.OnlinePvPClient, true));
            Assert.AreEqual("Client v0.27.0 · Server v0.28.0 · PvP Client", MatchmakingRatingUtility.FormatVersionBadge("0.27.0", "0.28.0", MatchMode.OnlinePvPClient, false));
        }

        [Test]
        public void ShouldExposeBarracksTrainProgress_EnforcesPerClientPrivacy()
        {
            Assert.IsTrue(MatchmakingRatingUtility.ShouldExposeBarracksTrainProgress(Faction.Blue, Faction.Blue));
            Assert.IsFalse(MatchmakingRatingUtility.ShouldExposeBarracksTrainProgress(Faction.Red, Faction.Blue));

            Assert.IsTrue(MatchmakingRatingUtility.ShouldExposeBarracksTrainProgress(Faction.Red, Faction.Red));
            Assert.IsFalse(MatchmakingRatingUtility.ShouldExposeBarracksTrainProgress(Faction.Blue, Faction.Red));

            Assert.IsFalse(MatchmakingRatingUtility.ShouldExposeBarracksTrainProgress(Faction.Blue, Faction.None));
            Assert.IsFalse(MatchmakingRatingUtility.ShouldExposeBarracksTrainProgress(Faction.Red, Faction.None));
        }

        [Test]
        public void PvPConfig_UnreliableChunking_StaysUnderMtuAndComputesMasks()
        {
            Assert.LessOrEqual(PvPConfig.MaxUnitsPerUnreliableChunk * 29, 1200);
            Assert.LessOrEqual(PvPConfig.MaxBuildingsPerUnreliableChunk * 39, 1200);
            Assert.AreEqual(10f, PvPConfig.UnitSnapshotRateHz, 0.01f);
            Assert.AreEqual(2f, PvPConfig.BuildingSnapshotRateHz, 0.01f);
            Assert.AreEqual(2.5f, PvPConfig.ServerSnapshotStallWarningSeconds, 0.01f);

            Assert.AreEqual(1, PvPConfig.ComputeChunkCount(0, 32));
            Assert.AreEqual(1, PvPConfig.ComputeChunkCount(32, 32));
            Assert.AreEqual(2, PvPConfig.ComputeChunkCount(33, 32));
            Assert.AreEqual(2, PvPConfig.ComputeChunkCount(64, 32));
            Assert.AreEqual(3, PvPConfig.ComputeChunkCount(65, 32));

            Assert.AreEqual(1u, PvPConfig.FullChunkMask(1));
            Assert.AreEqual(7u, PvPConfig.FullChunkMask(3));
            Assert.AreEqual(uint.MaxValue, PvPConfig.FullChunkMask(32));

            Assert.AreEqual("https://sunnysettlers.markeyev.ru", DedicatedServerArgsParser.DefaultMatchmakingServerUrl);
        }

        [Test]
        public void ProceduralAudio_LoopingMusicAndAmbients_MatchWebGlSampleRate()
        {
            var music = MedievalMusicSynthesizer.CreateMedievalPeaceTrack();
            var river = ProceduralSfxSynthesizer.CreateRiverFlowLoop(1f);
            var wind = ProceduralSfxSynthesizer.CreateForestWindLoop(1f);
            var battle = ProceduralSfxSynthesizer.CreateBattleAmbianceLoop(1f);
            try
            {
                Assert.AreEqual(44100, music.frequency);
                Assert.AreEqual(44100, river.frequency);
                Assert.AreEqual(44100, wind.frequency);
                Assert.AreEqual(44100, battle.frequency);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(music);
                UnityEngine.Object.DestroyImmediate(river);
                UnityEngine.Object.DestroyImmediate(wind);
                UnityEngine.Object.DestroyImmediate(battle);
            }
        }

        [Test]
        public void ImportedAudioAssets_MusicAmbienceAndSfx_LoadFromResourcesCleanly()
        {
            string[] singleClips =
            {
                "Audio/Music/MUS_Peace_SunlitVillage",
                "Audio/Music/MUS_Peace_MeadowDance",
                "Audio/Music/MUS_Peace_EveningHearth",
                "Audio/Music/MUS_Combat_Skirmish",
                "Audio/Music/MUS_Combat_IronMarch",
                "Audio/Ambience/AMB_RiverFlow",
                "Audio/Ambience/AMB_ForestWind",
                "Audio/SFX/SFX_Hammer_0",
                "Audio/SFX/SFX_SwordClash_0",
                "Audio/SFX/SFX_AxeChop_0",
                "Audio/SFX/SFX_PickaxeMine_0",
                "Audio/SFX/SFX_UiClick_0",
                "Audio/SFX/SFX_Blueprint",
                "Audio/SFX/SFX_Defeat"
            };

            for (int i = 0; i < singleClips.Length; i++)
            {
                var clip = UnityEngine.Resources.Load<UnityEngine.AudioClip>(singleClips[i]);
                Assert.IsNotNull(clip, $"Missing Resources AudioClip at '{singleClips[i]}'.");
                Assert.Greater(clip.length, 0.01f, $"AudioClip '{singleClips[i]}' has invalid duration.");
                Assert.GreaterOrEqual(clip.frequency, 22050, $"AudioClip '{singleClips[i]}' has invalid sample rate.");
            }
        }
    }
}
