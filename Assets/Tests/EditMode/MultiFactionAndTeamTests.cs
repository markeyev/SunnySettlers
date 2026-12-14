using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.Networking;
using SunnySettlers.World;
using UnityEngine;

namespace SunnySettlers.Tests.EditMode
{
    public class MultiFactionAndTeamTests
    {
        [Test]
        public void MatchConfig_Factories_EnforceActiveFactions_Alliances_AndHostility()
        {
            MatchConfig duel = MatchConfig.Create1v1();
            Assert.AreEqual(2, duel.PlayerCount);
            Assert.IsTrue(duel.IsFactionActive(Faction.Blue));
            Assert.IsTrue(duel.IsFactionActive(Faction.Red));
            Assert.IsFalse(duel.IsFactionActive(Faction.Gold));
            Assert.IsFalse(duel.IsFactionActive(Faction.Purple));
            Assert.IsTrue(duel.AreEnemies(Faction.Blue, Faction.Red));
            Assert.IsFalse(duel.AreAllies(Faction.Blue, Faction.Red));

            MatchConfig ffa3 = MatchConfig.Create3PFreeForAll();
            Assert.AreEqual(3, ffa3.PlayerCount);
            Assert.IsTrue(ffa3.IsFactionActive(Faction.Gold));
            Assert.IsFalse(ffa3.IsFactionActive(Faction.Purple));
            Assert.IsTrue(ffa3.AreEnemies(Faction.Blue, Faction.Gold));
            Assert.IsTrue(ffa3.AreEnemies(Faction.Red, Faction.Gold));
            Assert.IsFalse(ffa3.AreEnemies(Faction.Blue, Faction.Purple));

            MatchConfig teams2v2 = MatchConfig.Create4PTeams2v2();
            Assert.AreEqual(4, teams2v2.PlayerCount);
            Assert.IsTrue(teams2v2.AreAllies(Faction.Blue, Faction.Gold));
            Assert.IsTrue(teams2v2.AreAllies(Faction.Gold, Faction.Blue));
            Assert.IsTrue(teams2v2.AreAllies(Faction.Red, Faction.Purple));
            Assert.IsFalse(teams2v2.AreEnemies(Faction.Blue, Faction.Gold));
            Assert.IsFalse(teams2v2.AreEnemies(Faction.Red, Faction.Purple));
            Assert.IsTrue(teams2v2.AreEnemies(Faction.Blue, Faction.Red));
            Assert.IsTrue(teams2v2.AreEnemies(Faction.Blue, Faction.Purple));
            Assert.IsTrue(teams2v2.AreEnemies(Faction.Gold, Faction.Red));
            Assert.IsTrue(teams2v2.AreEnemies(Faction.Gold, Faction.Purple));

            MatchConfig ffa4 = MatchConfig.Create4PFreeForAll();
            var active = new List<Faction>();
            ffa4.GetActiveFactions(active);
            Assert.AreEqual(4, active.Count);
            Assert.IsTrue(ffa4.AreEnemies(Faction.Blue, Faction.Gold));
            Assert.IsTrue(ffa4.AreEnemies(Faction.Red, Faction.Purple));
        }

        [Test]
        public void Palette_AllFourFactions_HaveDistinctHeraldicAndRoofColors()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < FactionUtility.AllPlayableFactions.Length; i++)
            {
                Faction f = FactionUtility.AllPlayableFactions[i];
                Color team = Palette.GetFactionColor(f);
                Color heraldic = Palette.GetHeraldicColor(f);
                Color roof = Palette.GetFactionRoofColor(f);
                Assert.AreNotEqual(Palette.WoolSlate, heraldic, $"Missing heraldic color for {f}");
                Assert.AreNotEqual(Palette.StoneLight, team, $"Missing team color for {f}");
                Assert.IsTrue(seen.Add(ColorUtility.ToHtmlStringRGB(heraldic)), $"Duplicate heraldic color for {f}");
                Assert.Greater(roof.a, 0.99f);
            }
        }

        [Test]
        public void FogOfWar_FourFactions_SupportsIndependentFFA_AndShared2v2Vision()
        {
            var ffaGo = new GameObject("TestFogFFA");
            var teamGo = new GameObject("TestFog2v2");
            try
            {
                FogOfWarSystem ffaFog = ffaGo.AddComponent<FogOfWarSystem>();
                ffaFog.Initialize(null, null, Faction.Blue, MatchConfig.Create4PFreeForAll());

                Vector2Int probeZone = new Vector2Int(2, 2);
                Assert.IsFalse(ffaFog.IsZoneExplored(Faction.Blue, probeZone));
                Assert.IsFalse(ffaFog.IsZoneExplored(Faction.Gold, probeZone));

                ffaFog.RevealZone(Faction.Gold, probeZone);
                Assert.IsTrue(ffaFog.IsZoneExplored(Faction.Gold, probeZone));
                Assert.IsFalse(ffaFog.IsZoneExplored(Faction.Blue, probeZone), "FFA rivals must not share fog");

                ulong mask = ffaFog.PackExploredBitmask64(Faction.Gold);
                ffaFog.ApplyExploredBitmask(Faction.Purple, mask);
                Assert.IsTrue(ffaFog.IsZoneExplored(Faction.Purple, probeZone));

                FogOfWarSystem teamFog = teamGo.AddComponent<FogOfWarSystem>();
                teamFog.Initialize(null, null, Faction.Blue, MatchConfig.Create4PTeams2v2());
                Assert.IsFalse(teamFog.IsZoneExplored(Faction.Blue, probeZone));

                teamFog.RevealZone(Faction.Gold, probeZone);
                Assert.IsTrue(teamFog.IsZoneExplored(Faction.Gold, probeZone));
                Assert.IsTrue(teamFog.IsZoneExplored(Faction.Blue, probeZone), "2v2 allies must share revealed fog");
                Assert.IsFalse(teamFog.IsZoneExplored(Faction.Red, probeZone));
                Assert.IsFalse(teamFog.IsZoneExplored(Faction.Purple, probeZone));
            }
            finally
            {
                Object.DestroyImmediate(ffaGo);
                Object.DestroyImmediate(teamGo);
            }
        }

        [Test]
        public void MatchQueueUtility_AllQueues_WireNamesFormatsAndPlayerCounts()
        {
            Assert.AreEqual("ranked", MatchQueueUtility.ToWireName(MatchQueueType.Ranked));
            Assert.AreEqual("casual", MatchQueueUtility.ToWireName(MatchQueueType.Casual));
            Assert.AreEqual("public_3p", MatchQueueUtility.ToWireName(MatchQueueType.Public3P));
            Assert.AreEqual("public_4p_2v2", MatchQueueUtility.ToWireName(MatchQueueType.Public4PTeams2v2));
            Assert.AreEqual("public_4p_ffa", MatchQueueUtility.ToWireName(MatchQueueType.Public4PFreeForAll));

            Assert.AreEqual(MatchQueueType.Public3P, MatchQueueUtility.ParseWireName("public_3p"));
            Assert.AreEqual(MatchQueueType.Public4PTeams2v2, MatchQueueUtility.ParseWireName("public_4p_2v2"));
            Assert.AreEqual(MatchQueueType.Public4PFreeForAll, MatchQueueUtility.ParseWireName("public_4p_ffa"));

            Assert.AreEqual(3, MatchQueueUtility.GetPlayerCount(MatchQueueType.Public3P));
            Assert.AreEqual(4, MatchQueueUtility.GetPlayerCount(MatchQueueType.Public4PTeams2v2));
            Assert.AreEqual(4, MatchQueueUtility.GetPlayerCount(MatchQueueType.Public4PFreeForAll));
            Assert.AreEqual(MatchFormat.FreeForAll3P, MatchQueueUtility.GetFormat(MatchQueueType.Public3P));
            Assert.AreEqual(MatchFormat.Teams2v2, MatchQueueUtility.GetFormat(MatchQueueType.Public4PTeams2v2));
            Assert.AreEqual(MatchFormat.FreeForAll4P, MatchQueueUtility.GetFormat(MatchQueueType.Public4PFreeForAll));
            Assert.IsTrue(MatchQueueUtility.IsRanked(MatchQueueType.Ranked));
            Assert.IsFalse(MatchQueueUtility.IsRanked(MatchQueueType.Public4PTeams2v2));
        }

        [Test]
        public void DedicatedServerArgsParser_ParsesFourPlayerTokensNamesAndFormat()
        {
            var cfg = DedicatedServerArgsParser.Parse(new[]
            {
                "-dedicated-server",
                "-match-id", "m-4p-1",
                "-format", "4p_2v2",
                "-player-count", "4",
                "-blue-token", "tokB",
                "-red-token", "tokR",
                "-gold-token", "tokG",
                "-purple-token", "tokP",
                "-blue-name", "Alice",
                "-red-name", "Bob",
                "-gold-name", "Cara",
                "-purple-name", "Dan"
            });

            Assert.IsTrue(cfg.IsDedicatedServer);
            Assert.AreEqual("m-4p-1", cfg.MatchId);
            Assert.AreEqual(MatchFormat.Teams2v2, cfg.Format);
            Assert.AreEqual(4, cfg.PlayerCount);
            Assert.AreEqual("tokB", cfg.BlueToken);
            Assert.AreEqual("tokR", cfg.RedToken);
            Assert.AreEqual("tokG", cfg.GoldToken);
            Assert.AreEqual("tokP", cfg.PurpleToken);
            Assert.AreEqual("Cara", cfg.GoldName);
            Assert.AreEqual("Dan", cfg.PurpleName);
        }

        [Test]
        public void PvPConfig_TryResolveClientVictory_Supports2v2TeammateVictory()
        {
            MatchConfig cfg = MatchConfig.Create4PTeams2v2();
            bool winForGoldWhenBlueWins;
            Assert.IsTrue(PvPConfig.TryResolveClientVictory(Faction.Blue, Faction.Gold, cfg, out winForGoldWhenBlueWins));
            Assert.IsTrue(winForGoldWhenBlueWins);

            bool winForPurpleWhenBlueWins;
            Assert.IsTrue(PvPConfig.TryResolveClientVictory(Faction.Blue, Faction.Purple, cfg, out winForPurpleWhenBlueWins));
            Assert.IsFalse(winForPurpleWhenBlueWins);

            MatchConfig ffa = MatchConfig.Create4PFreeForAll();
            bool winForGoldInFfa;
            Assert.IsTrue(PvPConfig.TryResolveClientVictory(Faction.Blue, Faction.Gold, ffa, out winForGoldInFfa));
            Assert.IsFalse(winForGoldInFfa);

            bool pending;
            Assert.IsFalse(PvPConfig.TryResolveClientVictory(Faction.None, Faction.Blue, cfg, out pending));
        }

        [Test]
        public void PvPEconomySnapshot_FourFaction64BitFog_FitsBudgetAndDetectsChanges()
        {
            Assert.LessOrEqual(Marshal.SizeOf<PvPEconomySnapshot>(), 128);
            var a = new PvPEconomySnapshot
            {
                GoldWood = 14,
                PurpleStone = 7,
                GoldFogMask = 1UL << 39,
                PurpleFogMask = 1UL << 40,
                EliminatedFlags = 0x04
            };
            var b = a;
            Assert.IsTrue(a.Equals(b));
            b.PurpleFogMask = 1UL << 38;
            Assert.IsFalse(a.Equals(b));
        }
    }
}
