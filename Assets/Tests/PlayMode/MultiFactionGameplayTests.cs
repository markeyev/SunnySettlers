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

        private static List<Vector2Int> FindZonePathExcluding(IslandTopology topo, Vector2Int start, Vector2Int goal, ICollection<Vector2Int> blocked)
        {
            var queue = new Queue<Vector2Int>();
            var parent = new Dictionary<Vector2Int, Vector2Int>();
            var visited = new HashSet<Vector2Int> { start };
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                if (cur == goal) break;

                IReadOnlyList<Vector2Int> neighbors = topo.GetNeighbors(cur);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int nb = neighbors[i];
                    if (visited.Contains(nb)) continue;
                    if (nb != goal && blocked != null && blocked.Contains(nb)) continue;
                    visited.Add(nb);
                    parent[nb] = cur;
                    queue.Enqueue(nb);
                }
            }

            if (!parent.ContainsKey(goal) && start != goal) return null;
            var path = new List<Vector2Int>();
            Vector2Int step = goal;
            path.Add(step);
            while (step != start)
            {
                step = parent[step];
                path.Add(step);
            }
            path.Reverse();
            return path;
        }

        private static bool TryFindValidTowerSpotInZone(SettlementDirector director, Faction faction, Vector2Int zone, out Vector3 spot, out string lastReason)
        {
            Vector3 center = director.Territory.GetZoneCenter(zone);
            lastReason = "No candidate in zone";
            for (float dz = -24f; dz <= 24f; dz += 2.0f)
            {
                for (float dx = -24f; dx <= 24f; dx += 2.0f)
                {
                    Vector3 candidate = center + new Vector3(dx, 0f, dz);
                    if (director.Territory.WorldToZone(candidate) != zone) continue;
                    if (!director.World.IsInsidePlayableIsland(candidate, 2.5f)) continue;
                    if (director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, faction, candidate, director.Buildings, director.ActiveAssaults, out _, out string reason))
                    {
                        spot = candidate;
                        lastReason = string.Empty;
                        return true;
                    }
                    lastReason = reason;
                }
            }

            spot = Vector3.zero;
            return false;
        }

        private static BuildingInstance PlaceAndCompleteDefenseTower(SettlementDirector director, Faction faction, Vector2Int zone)
        {
            director.Fog.RevealZone(faction, zone);
            Assert.IsTrue(TryFindValidTowerSpotInZone(director, faction, zone, out Vector3 spot, out string spotReason),
                $"Could not find valid DefenseTower spot for {faction} in Zone ({zone.x},{zone.y}): {spotReason}");
            Assert.IsTrue(director.TryPlaceBuilding(faction, BuildingType.DefenseTower, spot, out string err), err);
            BuildingInstance tower = director.Buildings[director.Buildings.Count - 1];
            while (tower.NeedsWoodDelivery) tower.DeliverMaterial(ResourceType.Wood);
            while (tower.NeedsStoneDelivery) tower.DeliverMaterial(ResourceType.Stone);
            tower.AdvanceBuildWork(999f, out bool justCompleted);
            if (justCompleted) director.OnBuildingCompleted(tower);
            Assert.AreEqual(BuildingState.Complete, tower.State, $"Expected DefenseTower in Zone ({zone.x},{zone.y}) to complete");
            return tower;
        }

        [UnityTest]
        public IEnumerator DestroyingEnemyTownHall_UnlocksAssaultTowerBlueprint_AndBuildsTowerToCaptureHomeZone()
        {
            MatchConfig cfg = MatchConfig.Create3PFreeForAll(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var gm = GameManager.Instance;
            IslandTopology topo = director.World.Topology;

            director.SetBridgesOpenForTest(true);
            director.BlueEconomy.AddResource(ResourceType.Wood, 160);
            director.BlueEconomy.AddResource(ResourceType.Stone, 160);

            Vector2Int blueHome = topo.GetHomeZoneCoord(Faction.Blue);
            Vector2Int redHome = topo.GetHomeZoneCoord(Faction.Red);
            Vector2Int goldHome = topo.GetHomeZoneCoord(Faction.Gold);
            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance redHall = director.GetTownHall(Faction.Red);
            Assert.IsNotNull(blueHall);
            Assert.IsNotNull(redHall);

            // Build Blue tower chain up to a zone directly adjacent to Red's Home Zone
            var blocked = new HashSet<Vector2Int> { goldHome };
            List<Vector2Int> pathToRed = FindZonePathExcluding(topo, blueHome, redHome, blocked);
            Assert.IsNotNull(pathToRed, "Expected zone path from Blue home to Red home");
            Assert.GreaterOrEqual(pathToRed.Count, 2);

            for (int i = 0; i < pathToRed.Count; i++)
            {
                director.Fog.RevealZone(Faction.Blue, pathToRed[i]);
            }
            for (int i = 1; i < pathToRed.Count - 1; i++)
            {
                PlaceAndCompleteDefenseTower(director, Faction.Blue, pathToRed[i]);
            }

            // Ensure Blue has idle soldiers and place an assault Watchtower inside Red's Home Zone
            director.SpawnUnit(UnitType.Soldier, Faction.Blue, blueHall.GetFrontEntryPoint(), blueHall);
            director.SpawnUnit(UnitType.Soldier, Faction.Blue, blueHall.GetFrontEntryPoint() + Vector3.right * 1.2f, blueHall);

            Assert.IsTrue(TryFindValidTowerSpotInZone(director, Faction.Blue, redHome, out Vector3 assaultSpot, out string assaultReason),
                $"Expected valid Watchtower assault spot inside Red Home Zone: {assaultReason}");
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.DefenseTower, assaultSpot, out string err), err);

            BuildingInstance contestedTower = director.Buildings[director.Buildings.Count - 1];
            Assert.AreEqual(BuildingType.DefenseTower, contestedTower.Type);
            Assert.AreEqual(Faction.Blue, contestedTower.Owner);
            Assert.AreEqual(BuildingState.AssaultContested, contestedTower.State);
            Assert.IsNotNull(contestedTower.ActiveAssault);
            Assert.AreEqual(redHall, contestedTower.ActiveAssault.EnemyControllingTower);
            Assert.AreEqual(1, director.ActiveAssaults.Count);

            // Destroy Red's Town Hall (eliminating Red while 3P FFA continues vs Gold)
            redHall.TakeSiegeDamage(redHall.MaxHp + 100f, contestedTower.transform.position, out bool hallDestroyed);
            Assert.IsTrue(hallDestroyed, "Red Town Hall should be destroyed");
            director.NotifyBuildingDemolished(redHall);
            yield return null;

            Assert.IsTrue(director.IsFactionEliminated(Faction.Red), "Red must be eliminated after Town Hall falls");
            Assert.AreEqual(GameState.Playing, gm.State, "3P FFA match must continue while Gold still stands");
            Assert.IsFalse(contestedTower.IsDestroyed, "Blue's assault tower must NOT be canceled when Red falls");
            Assert.AreEqual(BuildingState.Blueprint, contestedTower.State, "Assault tower must unlock into a buildable Blueprint");
            Assert.IsNull(contestedTower.ActiveAssault, "Completed elimination cleanup must clear ActiveAssault");
            Assert.AreEqual(0, director.ActiveAssaults.Count);
            Assert.IsTrue(contestedTower.NeedsWoodDelivery && contestedTower.NeedsStoneDelivery,
                "Unlocked Watchtower blueprint must immediately accept Carrier deliveries");

            // Ensure nearby Carrier/Builder complete the unlocked tower through normal simulation
            director.SpawnUnit(UnitType.Carrier, Faction.Blue, blueHall.GetFrontEntryPoint(), blueHall);
            director.SpawnUnit(UnitType.Builder, Faction.Blue, contestedTower.GetFrontEntryPoint() + Vector3.right * 1.5f, blueHall);

            float prevScale = Time.timeScale;
            Time.timeScale = 6f;
            try
            {
                float deadline = Time.realtimeSinceStartup + 22f;
                while (contestedTower.State != BuildingState.Complete && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = prevScale;
            }

            Assert.AreEqual(BuildingState.Complete, contestedTower.State,
                "Unlocked assault Watchtower must actually finish construction instead of staying stuck");
            Assert.AreEqual(Faction.Blue, director.Territory.GetZoneOwner(redHome),
                "Completed Watchtower must claim Red's former Home Zone for Blue");
        }

        [UnityTest]
        public IEnumerator EliminatingDefender_AlsoUnlocksSimultaneousAssaultAndUnderDemolitionTowerInOtherZones()
        {
            MatchConfig cfg = MatchConfig.Create3PFreeForAll(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            IslandTopology topo = director.World.Topology;

            director.SetBridgesOpenForTest(true);
            director.BlueEconomy.AddResource(ResourceType.Wood, 160);
            director.BlueEconomy.AddResource(ResourceType.Stone, 160);
            director.RedEconomy.AddResource(ResourceType.Wood, 160);
            director.RedEconomy.AddResource(ResourceType.Stone, 160);
            director.GoldEconomy.AddResource(ResourceType.Wood, 160);
            director.GoldEconomy.AddResource(ResourceType.Stone, 160);

            Vector2Int blueHome = topo.GetHomeZoneCoord(Faction.Blue);
            Vector2Int redHome = topo.GetHomeZoneCoord(Faction.Red);
            Vector2Int goldHome = topo.GetHomeZoneCoord(Faction.Gold);

            // Pick a zone bordering Blue's Home Zone and a distinct zone bordering Gold's Home Zone
            IReadOnlyList<Vector2Int> blueNeighbors = topo.GetNeighbors(blueHome);
            Vector2Int targetZoneBlue = Vector2Int.zero;
            bool foundBlueTarget = false;
            for (int i = 0; i < blueNeighbors.Count; i++)
            {
                Vector2Int cand = blueNeighbors[i];
                if (cand != redHome && cand != goldHome)
                {
                    targetZoneBlue = cand;
                    foundBlueTarget = true;
                    break;
                }
            }
            Assert.IsTrue(foundBlueTarget, "Expected a zone bordering Blue Home Zone");

            IReadOnlyList<Vector2Int> goldNeighbors = topo.GetNeighbors(goldHome);
            Vector2Int targetZoneGold = Vector2Int.zero;
            bool foundGoldTarget = false;
            for (int i = 0; i < goldNeighbors.Count; i++)
            {
                Vector2Int cand = goldNeighbors[i];
                if (cand != redHome && cand != blueHome && cand != targetZoneBlue)
                {
                    targetZoneGold = cand;
                    foundGoldTarget = true;
                    break;
                }
            }
            Assert.IsTrue(foundGoldTarget, "Expected a distinct zone bordering Gold Home Zone");

            // Red holds both border zones with completed DefenseTowers
            float towerRadius = GameConfig.GetSpec(BuildingType.DefenseTower).FootprintRadius;
            Vector3 redCenterA = director.Territory.GetZoneCenter(targetZoneBlue);
            redCenterA.y = director.World.SampleBuildingBaseHeight(redCenterA.x, redCenterA.z, towerRadius);
            BuildingInstance redTowerA = director.SpawnNetworkReplicaBuilding(9001, BuildingType.DefenseTower, Faction.Red, BuildingState.Complete, redCenterA, 0f);
            redTowerA.IsNetworkReplica = false;
            redTowerA.ZoneCoord = targetZoneBlue;

            Vector3 redCenterB = director.Territory.GetZoneCenter(targetZoneGold);
            redCenterB.y = director.World.SampleBuildingBaseHeight(redCenterB.x, redCenterB.z, towerRadius);
            BuildingInstance redTowerB = director.SpawnNetworkReplicaBuilding(9002, BuildingType.DefenseTower, Faction.Red, BuildingState.Complete, redCenterB, 0f);
            redTowerB.IsNetworkReplica = false;
            redTowerB.ZoneCoord = targetZoneGold;

            director.Territory.Recalculate(director.Buildings, director.ActiveAssaults);
            Assert.AreEqual(Faction.Red, director.Territory.GetZoneOwner(targetZoneBlue));
            Assert.AreEqual(Faction.Red, director.Territory.GetZoneOwner(targetZoneGold));

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance goldHall = director.GetTownHall(Faction.Gold);
            BuildingInstance redHall = director.GetTownHall(Faction.Red);
            director.SpawnUnit(UnitType.Soldier, Faction.Blue, blueHall.GetFrontEntryPoint(), blueHall);
            director.SpawnUnit(UnitType.Soldier, Faction.Gold, goldHall.GetFrontEntryPoint(), goldHall);

            director.Fog.RevealZone(Faction.Blue, targetZoneBlue);
            director.Fog.RevealZone(Faction.Gold, targetZoneGold);

            Assert.IsTrue(TryFindValidTowerSpotInZone(director, Faction.Blue, targetZoneBlue, out Vector3 blueAssaultPos, out string blueReason), blueReason);
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.DefenseTower, blueAssaultPos, out string errBlue), errBlue);
            BuildingInstance blueAssaultTower = director.Buildings[director.Buildings.Count - 1];

            Assert.IsTrue(TryFindValidTowerSpotInZone(director, Faction.Gold, targetZoneGold, out Vector3 goldAssaultPos, out string goldReason), goldReason);
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Gold, BuildingType.DefenseTower, goldAssaultPos, out string errGold), errGold);
            BuildingInstance goldDemoTower = director.Buildings[director.Buildings.Count - 1];
            goldDemoTower.MarkUnderDemolition();

            Assert.AreEqual(BuildingState.AssaultContested, blueAssaultTower.State);
            Assert.AreEqual(BuildingState.UnderDemolition, goldDemoTower.State);
            Assert.AreEqual(2, director.ActiveAssaults.Count);

            // Destroy Red's Town Hall -> Red is eliminated while both Blue and Gold towers are locked
            redHall.TakeSiegeDamage(redHall.MaxHp + 100f, blueAssaultTower.transform.position, out bool hallDestroyed);
            Assert.IsTrue(hallDestroyed);
            director.NotifyBuildingDemolished(redHall);
            yield return null;

            Assert.IsTrue(director.IsFactionEliminated(Faction.Red));
            Assert.AreEqual(0, director.ActiveAssaults.Count);

            Assert.AreEqual(BuildingState.Blueprint, blueAssaultTower.State,
                "Simultaneous AssaultContested Blue tower in another Red zone must unlock into Blueprint");
            Assert.IsNull(blueAssaultTower.ActiveAssault);
            Assert.IsTrue(blueAssaultTower.NeedsWoodDelivery || blueAssaultTower.NeedsStoneDelivery);

            Assert.AreEqual(BuildingState.Blueprint, goldDemoTower.State,
                "Simultaneous UnderDemolition Gold tower in another Red zone must resume as Blueprint");
            Assert.IsNull(goldDemoTower.ActiveAssault);
            Assert.IsTrue(goldDemoTower.NeedsWoodDelivery || goldDemoTower.NeedsStoneDelivery);
        }

        [UnityTest]
        public IEnumerator WatchtowerNeutralRace_AlliesBlockedAndEnemiesMustFight_NeverTwoTowersInOneZone()
        {
            MatchConfig cfg = MatchConfig.Create4PTeams2v2(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            IslandTopology topo = director.World.Topology;

            director.SetBridgesOpenForTest(true);
            director.BlueEconomy.AddResource(ResourceType.Wood, 120);
            director.BlueEconomy.AddResource(ResourceType.Stone, 120);
            director.GoldEconomy.AddResource(ResourceType.Wood, 120);
            director.GoldEconomy.AddResource(ResourceType.Stone, 120);
            director.RedEconomy.AddResource(ResourceType.Wood, 120);
            director.RedEconomy.AddResource(ResourceType.Stone, 120);

            Vector2Int centerZone = topo.GetCenterZoneCoord();
            IReadOnlyList<Vector2Int> centerNeighbors = topo.GetNeighbors(centerZone);

            Vector2Int blueStaging = Vector2Int.zero;
            Vector2Int goldStaging = Vector2Int.zero;
            Vector2Int redStaging = Vector2Int.zero;
            bool foundBlue = false, foundGold = false, foundRed = false;
            for (int i = 0; i < centerNeighbors.Count; i++)
            {
                Vector2Int nb = centerNeighbors[i];
                int sec = topo.GetZoneSector(nb);
                if (sec == topo.GetSectorIndexForFaction(Faction.Blue) && !foundBlue) { blueStaging = nb; foundBlue = true; }
                else if (sec == topo.GetSectorIndexForFaction(Faction.Gold) && !foundGold) { goldStaging = nb; foundGold = true; }
                else if (sec == topo.GetSectorIndexForFaction(Faction.Red) && !foundRed) { redStaging = nb; foundRed = true; }
            }
            Assert.IsTrue(foundBlue && foundGold && foundRed, "Expected adjacent sector zones around CenterZone");

            float towerR = GameConfig.GetSpec(BuildingType.DefenseTower).FootprintRadius;
            Vector3 pB = director.Territory.GetZoneCenter(blueStaging);
            pB.y = director.World.SampleBuildingBaseHeight(pB.x, pB.z, towerR);
            BuildingInstance stageB = director.SpawnNetworkReplicaBuilding(9101, BuildingType.DefenseTower, Faction.Blue, BuildingState.Complete, pB, 0f);
            stageB.IsNetworkReplica = false; stageB.ZoneCoord = blueStaging;

            Vector3 pG = director.Territory.GetZoneCenter(goldStaging);
            pG.y = director.World.SampleBuildingBaseHeight(pG.x, pG.z, towerR);
            BuildingInstance stageG = director.SpawnNetworkReplicaBuilding(9102, BuildingType.DefenseTower, Faction.Gold, BuildingState.Complete, pG, 0f);
            stageG.IsNetworkReplica = false; stageG.ZoneCoord = goldStaging;

            Vector3 pR = director.Territory.GetZoneCenter(redStaging);
            pR.y = director.World.SampleBuildingBaseHeight(pR.x, pR.z, towerR);
            BuildingInstance stageR = director.SpawnNetworkReplicaBuilding(9103, BuildingType.DefenseTower, Faction.Red, BuildingState.Complete, pR, 0f);
            stageR.IsNetworkReplica = false; stageR.ZoneCoord = redStaging;

            director.Territory.Recalculate(director.Buildings, director.ActiveAssaults);
            director.Fog.RevealZone(Faction.Blue, centerZone);
            director.Fog.RevealZone(Faction.Gold, centerZone);
            director.Fog.RevealZone(Faction.Red, centerZone);

            // 1. Blue places Watchtower blueprint in neutral CenterZone
            Assert.IsTrue(TryFindValidTowerSpotInZone(director, Faction.Blue, centerZone, out Vector3 blueSpot, out string blueSpotErr), blueSpotErr);
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.DefenseTower, blueSpot, out string placeErr), placeErr);
            BuildingInstance blueTower = director.Buildings[director.Buildings.Count - 1];
            Assert.AreEqual(BuildingState.Blueprint, blueTower.State);

            // 2. Ally Gold MUST NOT place a second peaceful Watchtower blueprint in the same neutral zone
            bool goldValid = TryFindValidTowerSpotInZone(director, Faction.Gold, centerZone, out _, out _);
            Assert.IsFalse(goldValid, "Ally Gold must be blocked from racing an unfinished Blue Watchtower in the same neutral zone");
            Assert.IsFalse(director.TryPlaceBuilding(Faction.Gold, BuildingType.DefenseTower, blueSpot, out _));

            // 3. Enemy Red MUST launch an AssaultContested siege rather than placing a second peaceful Blueprint
            BuildingInstance redHall = director.GetTownHall(Faction.Red);
            director.SpawnUnit(UnitType.Soldier, Faction.Red, redHall.GetFrontEntryPoint(), redHall);
            Assert.IsTrue(TryFindValidTowerSpotInZone(director, Faction.Red, centerZone, out Vector3 redSpot, out string redSpotErr), redSpotErr);
            Assert.IsTrue(director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, Faction.Red, redSpot, director.Buildings, director.ActiveAssaults, out bool redIsAssault, out _));
            Assert.IsTrue(redIsAssault, "Enemy Red placing Watchtower on an existing Blue blueprint must enter Assault mode");
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, redSpot, out string redPlaceErr), redPlaceErr);
            BuildingInstance redAssaultSite = director.Buildings[director.Buildings.Count - 1];
            Assert.AreEqual(BuildingState.AssaultContested, redAssaultSite.State);
            Assert.AreEqual(1, director.ActiveAssaults.Count);
            Assert.AreSame(blueTower, director.ActiveAssaults[0].EnemyControllingTower);

            // 4. Completing Blue's Watchtower claims CenterZone while keeping Red's active AssaultContested intact,
            //    and never leaves any duplicate ally/non-assault Watchtower in the zone.
            for (int w = 0; w < blueTower.RequiredWood; w++) blueTower.DeliverMaterial(ResourceType.Wood);
            for (int s = 0; s < blueTower.RequiredStone; s++) blueTower.DeliverMaterial(ResourceType.Stone);
            blueTower.AdvanceBuildWork(999f, out bool justCompleted);
            Assert.IsTrue(justCompleted);
            director.OnBuildingCompleted(blueTower);
            yield return null;

            Assert.AreEqual(Faction.Blue, director.Territory.GetZoneOwner(centerZone));
            Assert.AreEqual(1, director.ActiveAssaults.Count, "Active enemy assault against Blue's newly completed tower must stay alive");
            Assert.IsFalse(redAssaultSite.IsDestroyed);

            int nonAssaultTowersInCenter = 0;
            for (int i = 0; i < director.Buildings.Count; i++)
            {
                BuildingInstance b = director.Buildings[i];
                if (b != null && !b.IsDestroyed && b.Type == BuildingType.DefenseTower
                    && b.State != BuildingState.AssaultContested
                    && (director.Territory.WorldToZone(b.transform.position) == centerZone || b.ZoneCoord == centerZone))
                {
                    nonAssaultTowersInCenter++;
                }
            }
            Assert.AreEqual(1, nonAssaultTowersInCenter, "Strictly 1 non-assault Watchtower may ever exist in a zone");
        }

        private static bool TryFindValidBuildingSpotInZone(
            SettlementDirector director,
            Faction faction,
            BuildingType type,
            Vector2Int zone,
            out Vector3 spot,
            out string lastReason)
        {
            Vector3 center = director.Territory.GetZoneCenter(zone);
            lastReason = $"No valid {type} spot in zone {zone}";
            for (float dz = -22f; dz <= 22f; dz += 2.0f)
            {
                for (float dx = -22f; dx <= 22f; dx += 2.0f)
                {
                    Vector3 candidate = center + new Vector3(dx, 0f, dz);
                    if (director.Territory.WorldToZone(candidate) != zone) continue;
                    if (!director.World.IsInsidePlayableIsland(candidate, 2.5f)) continue;
                    if (director.Territory.IsValidBuildSpot(type, faction, candidate, director.Buildings, director.ActiveAssaults, out _, out string reason))
                    {
                        spot = candidate;
                        lastReason = string.Empty;
                        return true;
                    }
                    lastReason = reason;
                }
            }
            spot = Vector3.zero;
            return false;
        }

        [UnityTest]
        public IEnumerator ThreePlayer_CombatToasts_NeverClaimThirdPartyAttackTargetsLocalPlayer()
        {
            MatchConfig cfg = MatchConfig.Create3PFreeForAll(Faction.Blue);
            yield return BootConfiguredMatch(cfg);

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            Assert.IsNotNull(director);
            Assert.AreEqual(Faction.Blue, director.LocalFaction);

            director.SetBridgesOpenForTest(true);
            director.Territory.Recalculate(director.Buildings, director.ActiveAssaults);

            var captured = new List<(string msg, bool alert)>();
            void OnToast(string msg, bool alert) => captured.Add((msg, alert));
            director.OnStatusToast += OnToast;

            try
            {
                Vector2Int goldHome = director.World.Topology.GetHomeZoneCoord(Faction.Gold);
                Vector2Int redHome = director.World.Topology.GetHomeZoneCoord(Faction.Red);
                Vector2Int blueHome = director.World.Topology.GetHomeZoneCoord(Faction.Blue);

                // Stage Gold next to Red so Gold can legally launch a Militia siege on Red
                Vector2Int goldRedStage = goldHome;
                IReadOnlyList<Vector2Int> redNeighbors = director.World.Topology.GetNeighbors(redHome);
                for (int i = 0; i < redNeighbors.Count; i++)
                {
                    Vector2Int n = redNeighbors[i];
                    if (director.Territory.GetZoneOwner(n) == Faction.None && n != blueHome)
                    {
                        goldRedStage = n;
                        break;
                    }
                }

                float towerR = GameConfig.GetSpec(BuildingType.DefenseTower).FootprintRadius;
                Vector3 stageRPos = director.Territory.GetZoneCenter(goldRedStage);
                stageRPos.y = director.World.SampleBuildingBaseHeight(stageRPos.x, stageRPos.z, towerR);
                BuildingInstance stageRTower = director.SpawnNetworkReplicaBuilding(9201, BuildingType.DefenseTower, Faction.Gold, BuildingState.Complete, stageRPos, 0f);
                stageRTower.IsNetworkReplica = false;
                stageRTower.ZoneCoord = goldRedStage;
                director.Territory.Recalculate(director.Buildings, director.ActiveAssaults);

                // Give Red a completed Militia Bellhouse in Red's home zone, and Gold Soldiers to attack it
                director.GetEconomy(Faction.Red).AddResource(ResourceType.Wood, 20);
                Assert.IsTrue(TryFindValidBuildingSpotInZone(director, Faction.Red, BuildingType.MilitiaGarrison, redHome, out Vector3 redMilitiaSpot, out string mSpotErr), mSpotErr);
                Assert.IsTrue(director.TryPlaceBuilding(Faction.Red, BuildingType.MilitiaGarrison, redMilitiaSpot, out string mErr), mErr);
                BuildingInstance redMilitia = director.Buildings[director.Buildings.Count - 1];
                for (int w = 0; w < redMilitia.RequiredWood; w++) redMilitia.DeliverMaterial(ResourceType.Wood);
                redMilitia.AdvanceBuildWork(999f, out _);
                director.OnBuildingCompleted(redMilitia);

                BuildingInstance goldHall = director.GetTownHall(Faction.Gold);
                director.SpawnUnit(UnitType.Soldier, Faction.Gold, goldHall.GetFrontEntryPoint(), goldHall);
                director.SpawnUnit(UnitType.Soldier, Faction.Gold, goldHall.GetFrontEntryPoint(), goldHall);

                director.Fog.RevealZone(Faction.Gold, redHome);
                director.Fog.RevealZone(Faction.Red, goldRedStage);
                director.Fog.RevealZone(Faction.Blue, redHome);
                captured.Clear();

                Assert.IsTrue(director.TryStartMilitiaSiege(Faction.Gold, redHome, out string siegeErr), siegeErr);
                yield return null;

                for (int i = 0; i < captured.Count; i++)
                {
                    Assert.IsFalse(captured[i].alert, $"Third-party Gold vs Red toast '{captured[i].msg}' must not set isAlert=true for Blue");
                    StringAssert.DoesNotContain("your", captured[i].msg.ToLowerInvariant());
                    StringAssert.DoesNotContain("our", captured[i].msg.ToLowerInvariant());
                    StringAssert.Contains("Gold", captured[i].msg);
                    StringAssert.Contains("Red", captured[i].msg);
                }

                // Now verify Gold attacking Blue's Militia Bellhouse DOES alert Blue properly
                director.GetEconomy(Faction.Blue).AddResource(ResourceType.Wood, 20);
                Assert.IsTrue(TryFindValidBuildingSpotInZone(director, Faction.Blue, BuildingType.MilitiaGarrison, blueHome, out Vector3 blueMilitiaSpot, out string bmSpotErr), bmSpotErr);
                Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.MilitiaGarrison, blueMilitiaSpot, out string bmErr), bmErr);
                BuildingInstance blueMilitia = director.Buildings[director.Buildings.Count - 1];
                for (int w = 0; w < blueMilitia.RequiredWood; w++) blueMilitia.DeliverMaterial(ResourceType.Wood);
                blueMilitia.AdvanceBuildWork(999f, out _);
                director.OnBuildingCompleted(blueMilitia);

                IReadOnlyList<Vector2Int> blueNeighbors = director.World.Topology.GetNeighbors(blueHome);
                for (int i = 0; i < blueNeighbors.Count; i++)
                {
                    Vector2Int n = blueNeighbors[i];
                    if (director.Territory.GetZoneOwner(n) == Faction.None && n != redHome)
                    {
                        Vector3 stageBPos = director.Territory.GetZoneCenter(n);
                        stageBPos.y = director.World.SampleBuildingBaseHeight(stageBPos.x, stageBPos.z, towerR);
                        BuildingInstance stageBTower = director.SpawnNetworkReplicaBuilding(9202, BuildingType.DefenseTower, Faction.Gold, BuildingState.Complete, stageBPos, 0f);
                        stageBTower.IsNetworkReplica = false;
                        stageBTower.ZoneCoord = n;
                        director.Territory.Recalculate(director.Buildings, director.ActiveAssaults);
                        break;
                    }
                }
                director.Fog.RevealZone(Faction.Gold, blueHome);
                director.SpawnUnit(UnitType.Soldier, Faction.Gold, goldHall.GetFrontEntryPoint(), goldHall);

                captured.Clear();
                Assert.IsTrue(director.TryStartMilitiaSiege(Faction.Gold, blueHome, out string siegeBlueErr), siegeBlueErr);
                yield return null;

                bool sawRealAlert = false;
                for (int i = 0; i < captured.Count; i++)
                {
                    if (captured[i].alert && captured[i].msg.Contains("Gold") && captured[i].msg.Contains("your Militia Bellhouse"))
                    {
                        sawRealAlert = true;
                        break;
                    }
                }
                Assert.IsTrue(sawRealAlert, "Blue must receive an ALERT naming Gold and 'your Militia Bellhouse' when Gold attacks Blue.");
            }
            finally
            {
                director.OnStatusToast -= OnToast;
            }
        }
    }
}
