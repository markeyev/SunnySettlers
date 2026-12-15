using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.UI;
using SunnySettlers.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SunnySettlers.Tests.PlayMode
{
    public class MultiFactionGameplayTests
    {
        private IEnumerator BootConfiguredMatch(MatchConfig config)
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                var gm = GameManager.Instance;
                var director = Object.FindAnyObjectByType<SettlementDirector>();
                if (gm != null && director != null && director.World != null && director.Buildings.Count >= 2)
                {
                    gm.ConfigureMatch(MatchMode.SinglePlayerVsAI, config, false);
                    director.ResetForSeed(42, config.LocalFaction, true, config);
                    if (gm.State != GameState.Playing)
                    {
                        gm.StartNewGame();
                    }
                    yield return null;
                    yield return null;
                    yield break;
                }
                yield return null;
            }

            Assert.Fail("Timed out waiting for MainGame bootstrap in MultiFactionGameplayTests.");
        }

        [UnityTest]
        public IEnumerator FourPlayer_2v2_AlliesShareFog_NeverFight_AndWinOnlyAfterBothEnemiesEliminated()
        {
            MatchConfig cfg = MatchConfig.Create4PTeams2v2(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var gm = GameManager.Instance;

            Faction winnerReported = Faction.None;
            director.OnMatchWinnerResolved += f => winnerReported = f;

            // All 4 kingdoms start with a Town Hall and independent economies
            Assert.IsNotNull(director.GetTownHall(Faction.Blue));
            Assert.IsNotNull(director.GetTownHall(Faction.Red));
            Assert.IsNotNull(director.GetTownHall(Faction.Gold));
            Assert.IsNotNull(director.GetTownHall(Faction.Purple));
            Assert.IsNotNull(director.GoldEconomy);
            Assert.IsNotNull(director.PurpleEconomy);

            // Team 0 (Blue + Gold) shares Fog of War
            var probe = new Vector2Int(2, 2);
            director.Fog.RevealZone(Faction.Gold, probe);
            Assert.IsTrue(director.Fog.IsZoneExplored(Faction.Blue, probe), "Blue must see Gold's explored zones in 2v2");
            Assert.IsFalse(director.Fog.IsZoneExplored(Faction.Red, probe), "Red must not share Team 0 fog");

            // Friendly soldiers from Blue and Gold standing right next to each other must NEVER fight
            Vector3 meetSpot = new Vector3(-20f, 0f, 0f);
            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance goldHall = director.GetTownHall(Faction.Gold);
            SettlerUnit blueSoldier = director.SpawnUnit(UnitType.Soldier, Faction.Blue, meetSpot, blueHall);
            SettlerUnit goldSoldier = director.SpawnUnit(UnitType.Soldier, Faction.Gold, meetSpot + new Vector3(1.1f, 0f, 0f), goldHall);
            Assert.IsNull(director.FindNearestEnemySoldier(Faction.Blue, meetSpot, 12f), "Allied Gold soldier must not target as enemy");

            float waitEnd = Time.time + 2.5f;
            while (Time.time < waitEnd) yield return null;

            Assert.IsTrue(blueSoldier.IsAlive && goldSoldier.IsAlive);
            Assert.AreEqual(GameConfig.SoldierMaxHp, blueSoldier.Health, 0.01f, "Blue ally must take 0 friendly damage");
            Assert.AreEqual(GameConfig.SoldierMaxHp, goldSoldier.Health, 0.01f, "Gold ally must take 0 friendly damage");

            // Eliminating Red does NOT end the 2v2 match while Purple (Red's teammate) still stands
            BuildingInstance redHall = director.GetTownHall(Faction.Red);
            director.EliminateFaction(Faction.Red);
            yield return null;

            Assert.IsTrue(director.IsFactionEliminated(Faction.Red));
            Assert.AreEqual(GameState.Playing, gm.State, "2v2 match must continue while Purple remains alive");
            Assert.AreEqual(Faction.None, winnerReported);
            Assert.AreEqual(2, director.GetAliveTeamCount(out _));

            // Eliminating Purple leaves only Team 0 alive and awards Victory
            director.EliminateFaction(Faction.Purple);
            yield return null;

            Assert.IsTrue(director.IsFactionEliminated(Faction.Purple));
            Assert.AreEqual(GameState.Victory, gm.State, "Team 0 (Blue + Gold) should win once both Team 1 halls fall");
            Assert.AreEqual(Faction.Blue, winnerReported);
        }

        [UnityTest]
        public IEnumerator ThreePlayer_FFA_EliminationContinuesMatch_UntilLastKingdomStanding()
        {
            MatchConfig cfg = MatchConfig.Create3PFreeForAll(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var gm = GameManager.Instance;

            Assert.IsNotNull(director.GetTownHall(Faction.Blue));
            Assert.IsNotNull(director.GetTownHall(Faction.Red));
            Assert.IsNotNull(director.GetTownHall(Faction.Gold));
            Assert.IsNull(director.GetTownHall(Faction.Purple));
            Assert.IsTrue(director.IsFactionEliminated(Faction.Purple));

            // Eliminate Red -> match continues with Blue vs Gold
            director.EliminateFaction(Faction.Red);
            yield return null;

            Assert.IsTrue(director.IsFactionEliminated(Faction.Red));
            Assert.AreEqual(GameState.Playing, gm.State, "3P FFA must continue after first elimination");
            Assert.AreEqual(2, director.GetAliveTeamCount(out _));

            // In 3P FFA, Blue and Gold ARE hostile enemies
            Vector3 clashPos = new Vector3(-20f, 0f, 0f);
            SettlerUnit blueSoldier = director.SpawnUnit(UnitType.Soldier, Faction.Blue, clashPos, director.GetTownHall(Faction.Blue));
            SettlerUnit goldSoldier = director.SpawnUnit(UnitType.Soldier, Faction.Gold, clashPos + new Vector3(1.2f, 0f, 0f), director.GetTownHall(Faction.Gold));
            Assert.AreEqual(goldSoldier, director.FindNearestEnemySoldier(Faction.Blue, clashPos, 10f));

            float waitEnd = Time.time + 2.5f;
            while (Time.time < waitEnd) yield return null;
            Assert.Less(Mathf.Min(blueSoldier.Health, goldSoldier.Health), GameConfig.SoldierMaxHp, "3P FFA soldiers must fight each other");

            // Eliminate Gold -> Blue is last kingdom standing -> Victory
            director.EliminateFaction(Faction.Gold);
            yield return null;

            Assert.IsTrue(director.IsFactionEliminated(Faction.Gold));
            Assert.AreEqual(GameState.Victory, gm.State);
        }

        [UnityTest]
        public IEnumerator ThreePlayer_YRiver_UnitsCrossAllBridgesWithoutGettingStuck()
        {
            MatchConfig cfg = MatchConfig.Create3PFreeForAll(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            DioramaWorldBuilder world = director.World;
            Assert.AreEqual(3, world.PlayerCount);
            Assert.AreEqual(6, world.Bridges.Count);

            world.SetBridgesOpen(true);

            // Command soldiers across all 3 arms: Blue(0)->Red(1), Red(1)->Gold(2), Gold(2)->Blue(0)
            var pairs = new (Faction from, Faction to)[]
            {
                (Faction.Blue, Faction.Red),
                (Faction.Red, Faction.Gold),
                (Faction.Gold, Faction.Blue)
            };

            for (int p = 0; p < pairs.Length; p++)
            {
                Faction fromF = pairs[p].from;
                Faction toF = pairs[p].to;
                Vector3 startPos = world.KeepPosOnFactionSide(fromF, world.GetTownHallPos(fromF) * 0.45f, 3.0f);
                Vector3 destPos = world.KeepPosOnFactionSide(toF, world.GetTownHallPos(toF) * 0.65f, 3.0f);
                SettlerUnit unit = director.SpawnUnit(UnitType.Soldier, fromF, startPos, director.GetTownHall(fromF));

                bool reached = false;
                for (int step = 0; step < 650; step++)
                {
                    if (unit.StepMoveTowardsForTest(destPos, GameConfig.SoldierMoveSpeed * 1.4f, 0.08f))
                    {
                        reached = true;
                        break;
                    }
                    if (step % 25 == 0) yield return null;
                }

                int destSector = world.Topology.GetSectorForPosition(destPos);
                int endSector = world.Topology.GetSectorForPosition(unit.transform.position);
                Assert.IsTrue(reached || Vector3.Distance(unit.transform.position, destPos) < 5.5f,
                    $"Soldier {fromF}->{toF} failed to cross 3P Y-river bridge cleanly (endSec={endSector}, destSec={destSector})");
                Assert.AreEqual(destSector, endSector, $"Soldier {fromF}->{toF} did not end in destination sector");
            }
        }

        [UnityTest]
        public IEnumerator FourPlayer_PlusRiver_UnitsCrossAdjacentAndDiagonalTwoBridgesWithoutStuck()
        {
            MatchConfig cfg = MatchConfig.Create4PTeams2v2(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            DioramaWorldBuilder world = director.World;
            Assert.AreEqual(4, world.PlayerCount);
            Assert.AreEqual(8, world.Bridges.Count);

            world.SetBridgesOpen(true);

            // Include both 1-bridge adjacent crossings (Blue->Gold, Blue->Purple)
            // and 2-bridge diagonal opposite crossings across '+' river (Blue->Red, Gold->Purple)
            var routes = new (Faction from, Faction to)[]
            {
                (Faction.Blue, Faction.Gold),
                (Faction.Blue, Faction.Purple),
                (Faction.Blue, Faction.Red),
                (Faction.Gold, Faction.Purple)
            };

            for (int r = 0; r < routes.Length; r++)
            {
                Faction fromF = routes[r].from;
                Faction toF = routes[r].to;
                Vector3 startPos = world.KeepPosOnFactionSide(fromF, world.GetTownHallPos(fromF) * 0.45f, 3.0f);
                Vector3 destPos = world.KeepPosOnFactionSide(toF, world.GetTownHallPos(toF) * 0.65f, 3.0f);
                SettlerUnit unit = director.SpawnUnit(UnitType.Soldier, fromF, startPos, director.GetTownHall(fromF));

                bool reached = false;
                for (int step = 0; step < 950; step++)
                {
                    if (unit.StepMoveTowardsForTest(destPos, GameConfig.SoldierMoveSpeed * 1.4f, 0.08f))
                    {
                        reached = true;
                        break;
                    }
                    if (step % 30 == 0) yield return null;
                }

                int destSector = world.Topology.GetSectorForPosition(destPos);
                int endSector = world.Topology.GetSectorForPosition(unit.transform.position);
                Assert.IsTrue(reached || Vector3.Distance(unit.transform.position, destPos) < 5.5f,
                    $"Soldier {fromF}->{toF} failed to cross 4P '+'-river (endSec={endSector}, destSec={destSector})");
                Assert.AreEqual(destSector, endSector, $"Soldier {fromF}->{toF} did not finish inside target sector");
            }
        }

        [UnityTest]
        public IEnumerator FourPlayer_2v2_HeavyMidGame_120UnitsStressTest()
        {
            MatchConfig cfg = MatchConfig.Create4PTeams2v2(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            DioramaWorldBuilder world = director.World;
            world.SetBridgesOpen(true);

            var active = new List<Faction>(4);
            cfg.GetActiveFactions(active);
            for (int fi = 0; fi < active.Count; fi++)
            {
                Faction f = active[fi];
                BuildingInstance hall = director.GetTownHall(f);
                Assert.IsNotNull(hall);
                Vector3 basePos = hall.GetFrontEntryPoint();

                for (int u = 0; u < 30; u++)
                {
                    UnitType uType = (u % 3 == 0) ? UnitType.Soldier : ((u % 3 == 1) ? UnitType.Carrier : UnitType.Gatherer);
                    Vector3 off = new Vector3(Mathf.Cos(u * 0.6f) * 4.5f, 0f, Mathf.Sin(u * 0.6f) * 4.5f);
                    Vector3 spawnPos = world.KeepPosOnFactionSide(f, basePos + off, 2.5f);
                    director.SpawnUnit(uType, f, spawnPos, hall);
                }
            }

            Assert.GreaterOrEqual(director.Units.Count, 120, "Must have >= 120 active units across all 4 factions");

            float simEnd = Time.time + 3.5f;
            int frames = 0;
            float startReal = Time.realtimeSinceStartup;
            while (Time.time < simEnd)
            {
                frames++;
                yield return null;
            }
            float elapsedReal = Time.realtimeSinceStartup - startReal;

            float maxR = world.Topology.MaxPlayableRadius + 4f;
            int liveChecked = 0;
            for (int i = 0; i < director.Units.Count; i++)
            {
                SettlerUnit u = director.Units[i];
                if (u == null) continue;
                Vector3 p = u.transform.position;
                Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z), $"Unit {u.name} has NaN position");
                Assert.LessOrEqual(new Vector2(p.x, p.z).magnitude, maxR, $"Unit {u.name} escaped playable island");
                liveChecked++;
            }

            Assert.Greater(liveChecked, 100);
            Assert.Greater(frames, 5);
            Debug.Log($"[4P 120-Unit Stress] units={liveChecked} frames={frames} wallSec={elapsedReal:F2}");
        }

        [UnityTest]
        public IEnumerator MainMenu_SkirmishFormatSelectors_AndPublicQueueLobby_WorkFor3PAnd4P()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            GameManager gm = null;
            GameShellUI ui = null;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                gm = GameManager.Instance;
                ui = Object.FindAnyObjectByType<GameShellUI>();
                if (gm != null && ui != null && GameObject.Find("PlayButton") != null)
                {
                    break;
                }
                yield return null;
            }

            Assert.IsNotNull(gm);
            Assert.IsNotNull(ui);

            // Title screen has clean top-level actions including Settings and one unified Multiplayer button
            Assert.IsNotNull(GameObject.Find("PlayButton"));
            Assert.IsNotNull(GameObject.Find("PublicPvpButton"));
            Assert.IsNull(GameObject.Find("PrivatePvpButton"), "Title must have one unified MULTIPLAYER button");
            Assert.IsNotNull(GameObject.Find("SettingsTitleBtn"));
            Assert.IsNotNull(GameObject.Find("HowToPlayTitleBtn"));
            Assert.IsNull(GameObject.Find("SkirmishFmt_1v1"), "Title screen must stay uncluttered behind Setup modal");

            // Settings overlay opens from Title and exposes audio, display & profile controls
            ui.SetSettingsOverlayActiveForTest(true);
            yield return null;
            Assert.IsTrue(ui.IsSettingsOpen);
            Assert.IsNotNull(GameObject.Find("SettingsCard"));
            Assert.IsNotNull(GameObject.Find("MUSIC VOLUME_Slider"));
            Assert.IsNotNull(GameObject.Find("SFX VOLUME_Slider"));
            Assert.IsNotNull(GameObject.Find("FPS CAP_Btn"));
            Assert.IsNotNull(GameObject.Find("GRAPHICS QUALITY_Btn"));
            Assert.IsNotNull(GameObject.Find("SettingsNameInput"));
            Assert.IsNotNull(GameObject.Find("SettingsAdvBtn"));
            Assert.IsNull(GameObject.Find("SettingsServerUrlInput"), "Advanced Server URL must stay hidden until toggled");
            ui.SetSettingsOverlayActiveForTest(false);

            // Solo Match Setup overlay has 2-4P cards, plain-English description, and 4 color buttons
            ui.SetSkirmishSetupActiveForTest(true);
            yield return null;
            Assert.IsTrue(ui.IsSkirmishSetupOpen);
            Assert.IsNotNull(GameObject.Find("SkirmishFmt_1v1"));
            Assert.IsNotNull(GameObject.Find("SkirmishFmt_3P"));
            Assert.IsNotNull(GameObject.Find("SkirmishFmt_2v2"));
            Assert.IsNotNull(GameObject.Find("SkirmishFmt_4P"));
            Assert.IsNotNull(GameObject.Find("SkirmishColor_Blue"));
            Assert.IsNotNull(GameObject.Find("SkirmishColor_Red"));
            Assert.IsNotNull(GameObject.Find("SkirmishColor_Gold"));
            Assert.IsNotNull(GameObject.Find("SkirmishColor_Purple"));
            var descGo = GameObject.Find("SkirmishDescTxt");
            Assert.IsNotNull(descGo);
            ui.SelectSkirmishFormatForTest(MatchFormat.Teams2v2, Faction.Gold);
            yield return null;
            Assert.IsTrue(descGo.GetComponent<TMPro.TextMeshProUGUI>().text.Contains("2v2 Teams"));
            ui.SetSkirmishSetupActiveForTest(false);

            // PvP Lobby overlay has 5 queue cards, mode details box, Start Search, and Private Room 2-compartment split
            ui.SetPvPLobbyOverlayActiveForTest(true);
            ui.SelectPvPLobbyTabForTest(0);
            yield return null;
            Assert.IsNotNull(GameObject.Find("FindRankedBtn"));
            Assert.IsNotNull(GameObject.Find("FindCasualBtn"));
            Assert.IsNotNull(GameObject.Find("FindPublic3PBtn"));
            Assert.IsNotNull(GameObject.Find("FindPublic4P2v2Btn"));
            Assert.IsNotNull(GameObject.Find("FindPublic4PFfaBtn"));
            Assert.IsNotNull(GameObject.Find("MmModeDescTxt"));
            Assert.IsNotNull(GameObject.Find("StartQueueSearchBtn"));
            Assert.IsNull(GameObject.Find("MmServerInput"), "Server URL input must live under Settings > Advanced, not Lobby");

            ui.SelectPvPLobbyTabForTest(2);
            yield return null;
            Assert.IsNotNull(GameObject.Find("PrivFmt_1v1"));
            Assert.IsNotNull(GameObject.Find("PrivFmt_3P"));
            Assert.IsNotNull(GameObject.Find("PrivFmt_2v2"));
            Assert.IsNotNull(GameObject.Find("PrivFmt_4P"));
            Assert.IsNotNull(GameObject.Find("PrivModeDescTxt"));
            Assert.IsNotNull(GameObject.Find("PrivStartAiFillBtn"));
            ui.SetPvPLobbyOverlayActiveForTest(false);

            // Launch 4P 2v2 skirmish as Gold straight from the Title menu selector
            ui.SelectSkirmishFormatForTest(MatchFormat.Teams2v2, Faction.Gold);
            ui.LaunchSkirmishFromMenuForTest();
            yield return null;
            yield return null;

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            Assert.IsNotNull(director);
            Assert.AreEqual(GameState.Playing, gm.State);
            Assert.AreEqual(MatchFormat.Teams2v2, gm.CurrentMatchConfig.Format);
            Assert.AreEqual(4, gm.CurrentMatchConfig.PlayerCount);
            Assert.AreEqual(Faction.Gold, director.LocalFaction);
            Assert.AreEqual(41, director.Territory.TotalZoneCount);
            Assert.IsFalse(gm.IsLocalEliminatedSpectating);
            Assert.IsFalse(ui.IsSpectatorBannerVisible);

            // Eliminate Gold's Town Hall -> Gold transitions to spectator mode while teammate Blue still fights
            BuildingInstance goldHall = director.GetTownHall(Faction.Gold);
            Assert.IsNotNull(goldHall);
            director.EliminateFaction(Faction.Gold);
            yield return null;
            yield return null;

            Assert.AreEqual(GameState.Playing, gm.State, "2v2 match must continue while Blue teammate remains alive");
            Assert.IsTrue(director.IsFactionEliminated(Faction.Gold));
            Assert.IsTrue(gm.IsLocalEliminatedSpectating);
            Assert.IsTrue(ui.IsSpectatorBannerVisible, "Eliminated local player must see SpectatorBanner");
            GameObject buildDock = GameObject.Find("BuildDock");
            Assert.IsTrue(buildDock == null || !buildDock.activeSelf, "BuildDock must hide while spectating");
        }

        [UnityTest]
        public IEnumerator Trees_RegrowAfterFelling_EvenAfterSameSeedRebuildFromTitleMenu()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            GameManager gm = null;
            GameShellUI ui = null;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                gm = GameManager.Instance;
                ui = Object.FindAnyObjectByType<GameShellUI>();
                if (gm != null && ui != null && GameObject.Find("PlayButton") != null) break;
                yield return null;
            }
            Assert.IsNotNull(gm);
            Assert.IsNotNull(ui);

            // Launch 4P match from Title menu -> triggers same-seed world rebuild in StartNewGame()
            ui.SelectSkirmishFormatForTest(MatchFormat.Teams2v2, Faction.Blue);
            ui.LaunchSkirmishFromMenuForTest();
            yield return null;
            yield return null;

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.World);

            Vector2Int blueHome = director.World.Topology.GetHomeZoneCoord(Faction.Blue);
            GameConfig.MapResourceBudget budget = GameConfig.ComputeMapResourceBudget();
            var homeTrees = new List<ResourceNode>();
            int homeStone = 0;
            for (int i = 0; i < director.World.ResourceNodes.Count; i++)
            {
                ResourceNode rn = director.World.ResourceNodes[i];
                if (rn == null || director.World.WorldToZoneCoord(rn.transform.position) != blueHome) continue;
                if (rn.Type == ResourceType.Wood) homeTrees.Add(rn);
                else if (rn.Type == ResourceType.Stone) homeStone += rn.RemainingAmount;
            }

            Assert.GreaterOrEqual(homeTrees.Count, budget.HeartlandTrees, "Blue home zone must contain starter trees after Title launch");
            Assert.AreEqual(budget.HeartlandStone, homeStone, "Blue home zone must contain starter stone after Title launch");
            Assert.GreaterOrEqual(director.Territory.CountWildlifeInZone(blueHome), budget.HeartlandDeer, "Blue home zone must contain starter deer");

            // 1. Chop an active tree down and verify AmbientAnimationSystem ticks its regrow timer after rebuild
            ResourceNode tree = homeTrees[0];
            while (tree.IsAvailable)
            {
                Assert.IsTrue(tree.TryHarvestOne());
            }

            float waitFellEnd = Time.time + 0.9f;
            while (Time.time < waitFellEnd) yield return null;

            Assert.IsFalse(tree.IsAvailable, "Chopped tree must be depleted before regrowth");
            Assert.IsTrue(tree.NeedsRegrowTick, "Chopped tree must enter regrowth countdown");

            float beforeRegrow = tree.RegrowRemainingSeconds;
            float waitTickEnd = Time.time + 0.6f;
            while (Time.time < waitTickEnd) yield return null;

            Assert.Less(tree.RegrowRemainingSeconds, beforeRegrow - 0.25f,
                "AmbientAnimationSystem must keep ticking tree regrowth after same-seed BuildWorld rebuild");

            tree.TickRegrow(tree.RegrowRemainingSeconds + 0.1f);
            yield return null;
            Assert.IsTrue(tree.IsAvailable, "Regrown tree must become harvestable again");
            Assert.AreEqual(tree.MaxAmount, tree.RemainingAmount);

            // 2. Chopping while GameObject is inactive (e.g. unrevealed fog) must still enter regrowth and regrow cleanly
            ResourceNode hiddenTree = homeTrees[1];
            hiddenTree.gameObject.SetActive(false);
            while (hiddenTree.IsAvailable)
            {
                Assert.IsTrue(hiddenTree.TryHarvestOne());
            }
            Assert.IsTrue(hiddenTree.NeedsRegrowTick, "Inactive tree depleted off-screen must still schedule regrowth");
            hiddenTree.TickRegrow(GameConfig.TreeRegrowDuration + 0.1f);
            Assert.IsTrue(hiddenTree.IsAvailable, "Inactive tree must regrow cleanly without throwing coroutine errors");
            hiddenTree.gameObject.SetActive(true);
        }
    }
}
