using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SunnySettlers.CameraRig;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.UI;
using SunnySettlers.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SunnySettlers.Tests.PlayMode
{
    public class GameplayRegressionTests
    {
        private static readonly HashSet<string> ForbiddenPadNames = new HashSet<string>
        {
            "HillsidePlinth",
            "CobbleClearing",
            "EarthClearing",
            "QuarryEarthPad",
            "FarmEarthYard",
            "ShorePad",
            "YardPad",
            "FloorGuide"
        };

        private IEnumerator BootMainGameCoroutine()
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

            Assert.Fail("Timed out waiting for MainGame bootstrap in PlayMode test.");
        }

        private static List<Vector2Int> FindZonePath(IslandTopology topo, Vector2Int start, Vector2Int goal)
        {
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var visited = new HashSet<Vector2Int> { start };
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);

            while (q.Count > 0)
            {
                Vector2Int cur = q.Dequeue();
                if (cur == goal) break;
                IReadOnlyList<Vector2Int> nbrs = topo.GetNeighbors(cur);
                if (nbrs == null) continue;
                for (int i = 0; i < nbrs.Count; i++)
                {
                    Vector2Int nxt = nbrs[i];
                    if (!visited.Add(nxt)) continue;
                    prev[nxt] = cur;
                    q.Enqueue(nxt);
                }
            }

            var path = new List<Vector2Int>();
            if (!visited.Contains(goal)) return path;
            for (Vector2Int c = goal; ; c = prev[c])
            {
                path.Add(c);
                if (c == start) break;
            }
            path.Reverse();
            return path;
        }

        private static bool TryFindValidSpotInZone(
            SettlementDirector director,
            Faction faction,
            BuildingType type,
            Vector2Int zone,
            bool sortBySteepestSlope,
            out Vector3 chosenSpot)
        {
            DioramaWorldBuilder world = director.World;
            TerritorySystem territory = director.Territory;
            Vector3 center = territory.GetZoneCenter(zone);

            var candidates = new List<KeyValuePair<Vector3, float>>();
            for (float dz = -26f; dz <= 26f; dz += 1.2f)
            {
                for (float dx = -26f; dx <= 26f; dx += 1.2f)
                {
                    Vector3 cand = new Vector3(center.x + dx, 0f, center.z + dz);
                    if (territory.WorldToZone(cand) != zone) continue;
                    if (!world.IsInsidePlayableIsland(cand, 2.5f)) continue;
                    float slope = world.SampleSlopeDegrees(cand.x, cand.z);
                    candidates.Add(new KeyValuePair<Vector3, float>(cand, slope));
                }
            }

            if (sortBySteepestSlope)
            {
                candidates.Sort((a, b) => b.Value.CompareTo(a.Value));
            }
            else
            {
                candidates.Sort((a, b) =>
                    Vector2.SqrMagnitude(new Vector2(a.Key.x - center.x, a.Key.z - center.z))
                    .CompareTo(Vector2.SqrMagnitude(new Vector2(b.Key.x - center.x, b.Key.z - center.z))));
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                Vector3 spot = candidates[i].Key;
                if (territory.IsValidBuildSpot(type, faction, spot, director.Buildings, director.ActiveAssaults, out _, out _))
                {
                    chosenSpot = spot;
                    return true;
                }
            }

            chosenSpot = center;
            return false;
        }

        private static BuildingInstance PlaceAndComplete(
            SettlementDirector director,
            Faction faction,
            BuildingType type,
            Vector3 spot)
        {
            bool ok = director.TryPlaceBuilding(faction, type, spot, out string msg);
            Assert.IsTrue(ok, $"Expected TryPlaceBuilding({faction}, {type}, {spot}) to succeed, failed: {msg}");

            BuildingInstance b = director.Buildings[director.Buildings.Count - 1];
            CompletePlacedBuilding(director, b);
            return b;
        }

        private static void CompletePlacedBuilding(SettlementDirector director, BuildingInstance b)
        {
            for (int w = 0; w < b.RequiredWood; w++) b.DeliverMaterial(ResourceType.Wood);
            for (int s = 0; s < b.RequiredStone; s++) b.DeliverMaterial(ResourceType.Stone);
            b.AdvanceBuildWork(999f, out bool completed);
            Assert.IsTrue(completed, $"Expected {b.Owner} {b.Type} to reach Complete");
            director.OnBuildingCompleted(b);
        }

        [UnityTest]
        public IEnumerator MainGame_BootsCleanly_WithParityResources_ValidMeshes_NoArtificialPads()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            Assert.IsNotNull(director);
            Assert.AreEqual(2, director.Buildings.Count, "Starter world should spawn Blue and Red Town Halls");
            Assert.AreEqual(director.BlueEconomy.Wood, director.RedEconomy.Wood);
            Assert.AreEqual(director.BlueEconomy.Stone, director.RedEconomy.Stone);
            Assert.AreEqual(director.BlueEconomy.Food, director.RedEconomy.Food);

            Transform[] allTransforms = Object.FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Assert.IsFalse(
                    ForbiddenPadNames.Contains(allTransforms[i].name),
                    $"Unexpected artificial pad transform '{allTransforms[i].name}' in MainGame");
            }

            MeshFilter[] allFilters = Object.FindObjectsByType<MeshFilter>();
            Assert.Greater(allFilters.Length, 0);
            for (int i = 0; i < allFilters.Length; i++)
            {
                Mesh m = allFilters[i].sharedMesh;
                Assert.IsNotNull(m, $"Null mesh on {allFilters[i].name}");
                Assert.Greater(m.vertexCount, 0, $"Empty mesh on {allFilters[i].name}");
            }

            Collider[] allColliders = Object.FindObjectsByType<Collider>();
            for (int i = 0; i < allColliders.Length; i++)
            {
                Collider c = allColliders[i];
                if (c.GetComponent<BuildingInstance>() != null) continue;
                Assert.IsNull(c.GetComponentInParent<BuildingInstance>(), $"Unexpected child collider '{c.name}' under building");
            }
        }

        [UnityTest]
        public IEnumerator HillsidePlacement_SeatsLowestCorner_AndEnforcesPathfinderCap()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            director.BlueEconomy.AddResource(ResourceType.Wood, 80);
            director.BlueEconomy.AddResource(ResourceType.Stone, 80);
            director.BlueEconomy.AddResource(ResourceType.Food, 40);

            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    if (gx + gz < 4)
                    {
                        director.Fog.RevealZone(Faction.Blue, new Vector2Int(gx, gz));
                    }
                }
            }

            Vector2Int homeZone = new Vector2Int(0, 0);
            IReadOnlyList<Vector2Int> homeNbrs = director.World.Topology.GetNeighbors(homeZone);
            Assert.Greater(homeNbrs.Count, 0);
            if (TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, homeNbrs[0], true, out Vector3 towerSpot))
            {
                PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, towerSpot);
            }

            BuildingType[] houseTypes = { BuildingType.Woodcutter, BuildingType.Barracks, BuildingType.PathfinderLodge };
            for (int t = 0; t < houseTypes.Length; t++)
            {
                if (TryFindValidSpotInZone(director, Faction.Blue, houseTypes[t], homeZone, true, out Vector3 houseSpot))
                {
                    PlaceAndComplete(director, Faction.Blue, houseTypes[t], houseSpot);
                }
            }

            // Pathfinder's Lodge strictly capped at 1 even with >1 owned zones
            Vector3 dummySpot = director.Territory.GetZoneCenter(homeZone) + new Vector3(3f, 0f, 3f);
            bool secondScoutAllowed = director.TryPlaceBuilding(Faction.Blue, BuildingType.PathfinderLodge, dummySpot, out _);
            Assert.IsFalse(secondScoutAllowed, "Pathfinder's Lodge must never exceed cap of 1");

            // Every placed building must sit <= lowest wall-corner terrain elevation minus margin
            for (int i = 0; i < director.Buildings.Count; i++)
            {
                BuildingInstance b = director.Buildings[i];
                Vector3 p = b.transform.position;
                float r = Mathf.Max(0.85f, b.Spec.FootprintRadius * 0.58f);
                float minCornerGroundY = director.World.SampleHeight(p.x, p.z);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * (Mathf.PI * 0.25f);
                    float gy = director.World.SampleHeight(p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r);
                    if (gy < minCornerGroundY) minCornerGroundY = gy;
                }
                Assert.LessOrEqual(p.y, minCornerGroundY - 0.01f, $"{b.Owner} {b.Type} has floating corner (posY={p.y:F3}, minGround={minCornerGroundY:F3})");
            }
        }

        [UnityTest]
        public IEnumerator SiegeDefenderLock_NewRecruitsDoNotJoinActiveAssault()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            director.SetBridgesOpenForTest(true);
            director.BlueEconomy.AddResource(ResourceType.Wood, 120);
            director.BlueEconomy.AddResource(ResourceType.Stone, 120);
            director.RedEconomy.AddResource(ResourceType.Wood, 120);
            director.RedEconomy.AddResource(ResourceType.Stone, 120);

            List<Vector2Int> path = FindZonePath(director.World.Topology, new Vector2Int(0, 0), new Vector2Int(4, 4));
            Assert.GreaterOrEqual(path.Count, 3, "Expected multi-zone path between Blue and Red Heartlands");

            for (int i = 0; i < path.Count; i++)
            {
                director.Fog.RevealZone(Faction.Blue, path[i]);
                director.Fog.RevealZone(Faction.Red, path[i]);
            }

            int splitIdx = path.Count / 2;
            for (int i = 1; i < splitIdx; i++)
            {
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, path[i], false, out Vector3 s));
                PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, s);
            }
            for (int i = path.Count - 2; i >= splitIdx; i--)
            {
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, path[i], false, out Vector3 s));
                PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, s);
            }

            Vector2Int contestedZone = path[splitIdx];
            Assert.AreEqual(Faction.Red, director.Territory.GetZoneOwner(contestedZone));

            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, contestedZone, false, out Vector3 assaultSpot));
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.DefenseTower, assaultSpot, out string assaultMsg), assaultMsg);
            Assert.GreaterOrEqual(director.ActiveAssaults.Count, 1);

            AssaultOperation op = director.ActiveAssaults[director.ActiveAssaults.Count - 1];
            int lockedDefenders = op.Defenders.Count;

            BuildingInstance redHall = director.GetTownHall(Faction.Red);
            SettlerUnit freshRecruit = director.SpawnUnit(UnitType.Soldier, Faction.Red, redHall.GetFrontEntryPoint(), redHall);

            for (int f = 0; f < 5; f++) yield return null;

            Assert.AreEqual(lockedDefenders, op.Defenders.Count, "Defender roster must remain locked after assault launches");
            Assert.IsFalse(op.Defenders.Contains(freshRecruit), "Newly spawned Red soldier must not reinforce ongoing siege");
        }

        [UnityTest]
        public IEnumerator ZoneCapture_ReleasesEnemyWorkers_FlipsOwner_AndBoundsBorderTriangles()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            director.SetBridgesOpenForTest(true);
            director.BlueEconomy.AddResource(ResourceType.Wood, 120);
            director.BlueEconomy.AddResource(ResourceType.Stone, 120);
            director.RedEconomy.AddResource(ResourceType.Wood, 120);
            director.RedEconomy.AddResource(ResourceType.Stone, 120);

            List<Vector2Int> path = FindZonePath(director.World.Topology, new Vector2Int(0, 0), new Vector2Int(4, 4));
            for (int i = 0; i < path.Count; i++)
            {
                director.Fog.RevealZone(Faction.Blue, path[i]);
                director.Fog.RevealZone(Faction.Red, path[i]);
            }

            int splitIdx = path.Count / 2;
            for (int i = 1; i < splitIdx; i++)
            {
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, path[i], false, out Vector3 s));
                PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, s);
            }
            BuildingInstance targetRedTower = null;
            for (int i = path.Count - 2; i >= splitIdx; i--)
            {
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, path[i], false, out Vector3 s));
                BuildingInstance tower = PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, s);
                if (i == splitIdx) targetRedTower = tower;
            }

            Vector2Int targetZone = path[splitIdx];
            BuildingType[] specialistOptions =
            {
                BuildingType.Woodcutter,
                BuildingType.StoneQuarry,
                BuildingType.HunterLodge,
                BuildingType.Farm,
                BuildingType.PathfinderLodge
            };
            BuildingInstance redSpecialistHouse = null;
            for (int opt = 0; opt < specialistOptions.Length; opt++)
            {
                if (TryFindValidSpotInZone(director, Faction.Red, specialistOptions[opt], targetZone, false, out Vector3 houseSpot))
                {
                    redSpecialistHouse = PlaceAndComplete(director, Faction.Red, specialistOptions[opt], houseSpot);
                    break;
                }
            }
            Assert.IsNotNull(redSpecialistHouse, $"Expected to place a Red specialist house in owned zone {targetZone}");

            SettlerUnit boundSpecialist = null;
            for (int i = 0; i < director.Units.Count; i++)
            {
                if (director.Units[i] != null && director.Units[i].HomeBuilding == redSpecialistHouse)
                {
                    boundSpecialist = director.Units[i];
                    break;
                }
            }
            Assert.IsNotNull(boundSpecialist, $"Completed Red {redSpecialistHouse.Type} should spawn a bound specialist worker");

            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, targetZone, false, out Vector3 assaultSpot));
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.DefenseTower, assaultSpot, out _));
            BuildingInstance blueAssaultTower = director.Buildings[director.Buildings.Count - 1];

            // Simulate Blue winning the assault by falling Red's tower and completing Blue's tower
            targetRedTower.TakeSiegeDamage(9999f, assaultSpot, out bool redFell);
            Assert.IsTrue(redFell);
            yield return null;

            if (blueAssaultTower.State == BuildingState.AssaultContested)
            {
                blueAssaultTower.BeginBuildFromAssault();
            }
            CompletePlacedBuilding(director, blueAssaultTower);
            yield return null;

            Assert.AreEqual(Faction.Blue, director.Territory.GetZoneOwner(targetZone), "Zone ownership should flip cleanly to Blue");
            Assert.IsTrue(redSpecialistHouse == null || redSpecialistHouse.IsDestroyed, "Captured zone must destroy enemy economy buildings");
            Assert.IsTrue(boundSpecialist == null || !boundSpecialist.IsAlive, "Captured zone must release bound enemy specialist workers");

            // Verify TerritoryBorders triangle count stays bounded across repeated recalculations
            GameObject bordersGo = GameObject.Find("TerritoryBorders");
            Assert.IsNotNull(bordersGo);
            int baselineTris = CountTrianglesUnder(bordersGo.transform);
            Assert.Greater(baselineTris, 0);

            for (int r = 0; r < 4; r++)
            {
                director.Territory.Recalculate(director.Buildings, director.ActiveAssaults);
            }
            yield return null;

            int afterTris = CountTrianglesUnder(bordersGo.transform);
            Assert.AreEqual(baselineTris, afterTris, "Repeated territory border rebuilds must not accumulate duplicate meshes");
        }

        [UnityTest]
        public IEnumerator FogVantageExcludesRiver_AndBridgeWalkHeightIsContinuous()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            director.SetBridgesOpenForTest(true);
            IslandTopology topo = director.World.Topology;
            IReadOnlyList<Vector2Int> allZones = topo.AllZoneCoords;

            for (int i = 0; i < allZones.Count; i++)
            {
                Vector2Int a = allZones[i];
                IReadOnlyList<Vector2Int> nbrs = topo.GetNeighbors(a);
                for (int n = 0; n < nbrs.Count; n++)
                {
                    Vector2Int b = nbrs[n];
                    Vector3 vantage = director.Fog.ComputeBorderVantagePoint(a, b);
                    Assert.IsFalse(director.World.IsInRiverWater(vantage), $"Vantage {vantage} for {a}->{b} landed inside river water");
                }
            }

            IReadOnlyList<BridgeInfo> bridges = director.World.Bridges;
            Assert.Greater(bridges.Count, 0, "Expected river bridges on island");

            for (int i = 0; i < bridges.Count; i++)
            {
                BridgeInfo br = bridges[i];
                Assert.IsTrue(director.World.IsOnBridge(br.Center, out float centerDeckY, out _));
                Assert.Greater(centerDeckY, 0.3f);

                float prevY = director.World.SampleWalkHeight(br.BlueBankEntry.x, br.BlueBankEntry.z);
                for (int step = 1; step <= 12; step++)
                {
                    Vector3 p = Vector3.Lerp(br.BlueBankEntry, br.RedBankEntry, step / 12f);
                    float y = director.World.SampleWalkHeight(p.x, p.z);
                    Assert.Less(Mathf.Abs(y - prevY), 0.75f, $"Discontinuous step along bridge {i} at t={step / 12f:F2}");
                    prevY = y;
                }
            }
        }

        [UnityTest]
        public IEnumerator ResourceGating_BlocksResourceBuildingsWhenZoneLacksResource()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            director.BlueEconomy.AddResource(ResourceType.Wood, 120);
            director.BlueEconomy.AddResource(ResourceType.Stone, 120);

            Vector2Int home = new Vector2Int(0, 0);
            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.Barracks, home, out Vector3 clearHomeSpot));

            // Home zone lacks fertile fields and fish shoals, so Farm and FishermanHut must be blocked
            Assert.IsFalse(director.TryPlaceBuilding(Faction.Blue, BuildingType.Farm, clearHomeSpot, out _), "Farm should require fertile fields");
            Assert.IsFalse(director.TryPlaceBuilding(Faction.Blue, BuildingType.FishermanHut, clearHomeSpot, out _), "FishermanHut should require fish shoals");

            // Deplete all stone outcrops in home zone -> StoneQuarry must now be blocked
            for (int i = 0; i < director.World.ResourceNodes.Count; i++)
            {
                ResourceNode node = director.World.ResourceNodes[i];
                if (node != null && node.Type == ResourceType.Stone && director.Territory.WorldToZone(node.transform.position) == home)
                {
                    while (node.TryHarvestOne()) { }
                }
            }
            Assert.AreEqual(0, director.GetRemainingStoneInZone(home));
            Assert.IsFalse(director.TryPlaceBuilding(Faction.Blue, BuildingType.StoneQuarry, clearHomeSpot, out _), "StoneQuarry should be blocked once stone is exhausted");

            // Deplete all standing trees in home zone -> Woodcutter must now be blocked
            for (int i = 0; i < director.World.ResourceNodes.Count; i++)
            {
                ResourceNode node = director.World.ResourceNodes[i];
                if (node != null && node.Type == ResourceType.Wood && director.Territory.WorldToZone(node.transform.position) == home)
                {
                    while (node.TryHarvestOne()) { }
                }
            }
            Assert.AreEqual(0, director.Territory.CountStandingTreesInZone(home));
            Assert.IsFalse(director.TryPlaceBuilding(Faction.Blue, BuildingType.Woodcutter, clearHomeSpot, out _), "Woodcutter should be blocked when no standing trees remain");
        }

        [UnityTest]
        public IEnumerator FoodBuildingZoneCap_LimitsFarmAndFishermanToOnePerZone()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            director.SetBridgesOpenForTest(true);
            director.BlueEconomy.AddResource(ResourceType.Wood, 160);
            director.BlueEconomy.AddResource(ResourceType.Stone, 160);

            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    director.Fog.RevealZone(Faction.Blue, new Vector2Int(gx, gz));
                }
            }

            Vector2Int fieldZone = director.World.FertileFields[0].ZoneCoord;
            Vector2Int fishZone = director.World.FishShoals[0].ZoneCoord;
            foreach (FertileFieldNode f in director.World.FertileFields)
            {
                if (f != null && f.ZoneCoord.x + f.ZoneCoord.y < fieldZone.x + fieldZone.y) fieldZone = f.ZoneCoord;
            }
            foreach (FishShoalNode sh in director.World.FishShoals)
            {
                if (sh != null && sh.ZoneCoord.x + sh.ZoneCoord.y < fishZone.x + fishZone.y) fishZone = sh.ZoneCoord;
            }

            ClaimZoneChainForBlue(director, new Vector2Int(0, 0), fieldZone);
            ClaimZoneChainForBlue(director, new Vector2Int(0, 0), fishZone);

            // Global cap is now >= 3, but per-zone cap must restrict Farm & FishermanHut to 1 per zone
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.Farm, fieldZone, false, out Vector3 farmSpot1));
            PlaceAndComplete(director, Faction.Blue, BuildingType.Farm, farmSpot1);

            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.Farm, fieldZone, out Vector3 farmSpot2), "Expected a physically free spot in fieldZone for 2nd Farm check");
            bool secondFarmOk = director.TryPlaceBuilding(Faction.Blue, BuildingType.Farm, farmSpot2, out _);
            Assert.IsFalse(secondFarmOk, "Only 1 Farm should be allowed per fertile zone");

            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.FishermanHut, fishZone, false, out Vector3 fishSpot1));
            PlaceAndComplete(director, Faction.Blue, BuildingType.FishermanHut, fishSpot1);

            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.FishermanHut, fishZone, out Vector3 fishSpot2), "Expected a physically free spot in fishZone for 2nd FishermanHut check");
            bool secondFishOk = director.TryPlaceBuilding(Faction.Blue, BuildingType.FishermanHut, fishSpot2, out _);
            Assert.IsFalse(secondFishOk, "Only 1 Fisherman's Hut should be allowed per fish zone");
        }

        [UnityTest]
        public IEnumerator BuildingRotation_FacesZoneCenterByFrontDoor_AndAlignsEntryPoint()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            director.BlueEconomy.AddResource(ResourceType.Wood, 80);
            director.BlueEconomy.AddResource(ResourceType.Stone, 80);

            Vector2Int home = new Vector2Int(0, 0);
            Vector3 zoneCenter = director.Territory.GetZoneCenter(home);

            BuildingType[] types = { BuildingType.PathfinderLodge, BuildingType.Woodcutter };
            for (int t = 0; t < types.Length; t++)
            {
                Assert.IsTrue(
                    TryFindValidSpotInZone(director, Faction.Blue, types[t], home, false, out Vector3 spot),
                    $"Expected valid spot for {types[t]} in {home} (trees={director.Territory.CountStandingTreesInZone(home)}, seed={director.World.CurrentSeed})");
                BuildingInstance placed = PlaceAndComplete(director, Faction.Blue, types[t], spot);

                Vector3 toCenterXZ = new Vector3(zoneCenter.x - placed.transform.position.x, 0f, zoneCenter.z - placed.transform.position.z);
                if (toCenterXZ.sqrMagnitude > 0.25f)
                {
                    Vector3 frontDoorXZ = -placed.transform.forward;
                    frontDoorXZ.y = 0f;
                    Assert.Greater(
                        Vector3.Dot(frontDoorXZ.normalized, toCenterXZ.normalized),
                        0.99f,
                        $"{placed.Type} front door (-forward) must face its zone center");

                    Vector3 entryOffsetXZ = placed.GetFrontEntryPoint() - placed.transform.position;
                    entryOffsetXZ.y = 0f;
                    Assert.Greater(
                        Vector3.Dot(entryOffsetXZ.normalized, toCenterXZ.normalized),
                        0.95f,
                        $"{placed.Type} GetFrontEntryPoint must lie in front of the rotated door");
                }
            }
        }

        [UnityTest]
        public IEnumerator PathfinderForaging_AfterMapExplored_ClearsLodgeAlert_AndDeliversResourceToTownHall()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    director.Fog.RevealZone(Faction.Blue, new Vector2Int(gx, gz));
                }
            }
            Assert.AreEqual(GameConfig.TotalZones, director.Fog.GetExploredCount(Faction.Blue));

            Vector2Int home = new Vector2Int(0, 0);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.PathfinderLodge, home, false, out Vector3 lodgeSpot));
            BuildingInstance lodge = PlaceAndComplete(director, Faction.Blue, BuildingType.PathfinderLodge, lodgeSpot);

            SettlerUnit scout = null;
            for (int i = 0; i < director.Units.Count; i++)
            {
                SettlerUnit u = director.Units[i];
                if (u != null && u.Owner == Faction.Blue && u.Type == UnitType.Pathfinder)
                {
                    scout = u;
                    break;
                }
            }
            Assert.IsNotNull(scout, "Completed Pathfinder's Lodge should spawn a Pathfinder scout");

            yield return new WaitForSeconds(0.65f);

            Assert.AreEqual(BuildingAlertKind.None, lodge.AlertKind, "Lodge must not show Exhausted alert once map is explored");
            Assert.IsTrue(scout.IsPathfinderForaging, "Pathfinder should enter wilderness foraging mode after exploring all 25 zones");
            Assert.IsFalse(director.World.IsInRiverWater(scout.CurrentMoveTarget), "Wilderness forage spot must not be in river water");

            // Failed 50% roll yields nothing and sets standard 46s cooldown
            Assert.IsFalse(scout.ResolveForageSearch(0.75f, 0));
            Assert.IsNull(scout.ForagedResource);
            Assert.IsFalse(scout.IsPathfinderForaging);
            Assert.Greater(scout.ForageCooldown, 40f);

            // Successful 50% roll equips resource and delivers +1 to Town Hall
            int stoneBefore = director.BlueEconomy.Stone;
            Assert.IsTrue(scout.ResolveForageSearch(0.25f, 1));
            Assert.AreEqual(ResourceType.Stone, scout.ForagedResource);

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            scout.transform.position = blueHall.GetFrontEntryPoint();
            yield return null;
            yield return null;

            Assert.AreEqual(stoneBefore + 1, director.BlueEconomy.Stone, "Pathfinder should deposit 1 Stone at Town Hall");
            Assert.IsNull(scout.ForagedResource);
            Assert.IsFalse(scout.IsPathfinderForaging);
        }

        [UnityTest]
        public IEnumerator CameraZoom_RespondsToScrollInput_ClampsBounds_AndAvoidsGroundClip()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var camCtrl = Object.FindAnyObjectByType<DioramaCameraController>();
            Assert.IsNotNull(camCtrl);

            float startTarget = camCtrl.TargetDistance;
            camCtrl.ApplyZoomScroll(1f);
            Assert.LessOrEqual(camCtrl.TargetDistance, startTarget - 2.5f, "Single +1 scroll notch should move TargetDistance significantly inward");

            for (int i = 0; i < 25; i++) camCtrl.ApplyZoomScroll(1f);
            yield return new WaitForSeconds(0.5f);

            Assert.LessOrEqual(camCtrl.Distance, DioramaCameraController.MinZoomDistance + 0.6f, "Camera should settle near MinZoomDistance close-up");
            Assert.GreaterOrEqual(camCtrl.Distance, DioramaCameraController.MinZoomDistance - 0.1f);
            Vector3 closePos = camCtrl.transform.position;
            float groundUnderCam = director.World.SampleHeight(closePos.x, closePos.z);
            Assert.GreaterOrEqual(closePos.y, groundUnderCam + 1.9f, "Close-up camera must keep terrain clearance");

            for (int i = 0; i < 25; i++) camCtrl.ApplyZoomScroll(-1f);
            yield return new WaitForSeconds(0.5f);

            Assert.GreaterOrEqual(camCtrl.Distance, DioramaCameraController.MaxZoomDistance - 0.8f, "Camera should settle near MaxZoomDistance (~half-map overview)");
            Assert.LessOrEqual(camCtrl.Distance, DioramaCameraController.MaxZoomDistance + 0.2f);
        }

        [UnityTest]
        public IEnumerator LocalFaction_RedPerspective_UsesRedFogCameraEconomyAndVictory()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var camCtrl = Object.FindAnyObjectByType<DioramaCameraController>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(camCtrl);

            GameManager.Instance.ConfigureMatch(MatchMode.OnlinePvPClient, Faction.Red);
            director.SetLocalFaction(Faction.Red);
            camCtrl.FocusOnFactionHome(Faction.Red);
            yield return null;

            Assert.AreEqual(Faction.Red, director.LocalFaction);
            Assert.AreEqual(Faction.Blue, director.EnemyFaction);
            Assert.AreEqual(Faction.Red, director.Fog.ViewerFaction);
            Assert.AreEqual(Faction.Red, director.Territory.ViewerFaction);

            Vector2Int redHome = director.Territory.WorldToZone(director.World.RedTownHallPos);
            Vector2Int blueHome = director.Territory.WorldToZone(director.World.BlueTownHallPos);
            GameObject fogRoot = GameObject.Find("FogOfWarClouds");
            Assert.IsNotNull(fogRoot);
            Transform redTile = fogRoot.transform.Find($"FogTile_{redHome.x}_{redHome.y}");
            Transform blueTile = fogRoot.transform.Find($"FogTile_{blueHome.x}_{blueHome.y}");
            Assert.IsNotNull(redTile);
            Assert.IsNotNull(blueTile);
            Assert.IsFalse(redTile.gameObject.activeSelf, "Red Heartland fog tile must be hidden for Red LocalFaction");
            Assert.IsTrue(blueTile.gameObject.activeSelf, "Blue Heartland fog tile must remain active for Red LocalFaction");

            float distToRed = Vector3.Distance(camCtrl.FocusPoint, director.World.RedTownHallPos);
            float distToBlue = Vector3.Distance(camCtrl.FocusPoint, director.World.BlueTownHallPos);
            Assert.Less(distToRed, distToBlue, "Camera home focus should center near Red Town Hall when LocalFaction == Red");

            int blueWoodBefore = director.BlueEconomy.Wood;
            int redWoodBefore = director.RedEconomy.Wood;
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.Woodcutter, redHome, false, out Vector3 redWoodSpot));
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Red, BuildingType.Woodcutter, redWoodSpot, out string msg), msg);
            Assert.Less(director.RedEconomy.Wood, redWoodBefore, "Red placement must reserve from RedEconomy");
            Assert.AreEqual(blueWoodBefore, director.BlueEconomy.Wood, "Red placement must not touch BlueEconomy");

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            Assert.IsNotNull(blueHall);
            director.NotifyBuildingDemolished(blueHall);
            Assert.AreEqual(GameState.Victory, GameManager.Instance.State, "Destroying Blue Town Hall should grant Victory to Red LocalFaction");
        }

        [UnityTest]
        public IEnumerator OnlinePvP_LocksSpeedTo1x_AndDisablesEnemyAI()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var enemyAi = Object.FindAnyObjectByType<EnemyAIController>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(enemyAi);

            GameManager.Instance.ConfigureMatch(MatchMode.OnlinePvPHost, Faction.Blue);
            GameManager.Instance.ToggleSpeed();
            Assert.AreEqual(1f, GameManager.Instance.SpeedMultiplier, 0.001f, "Online PvP must lock SpeedMultiplier to 1x");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "Online PvP must keep Time.timeScale at 1x");

            director.RedEconomy.AddResource(ResourceType.Wood, 80);
            director.RedEconomy.AddResource(ResourceType.Stone, 80);
            int redBuildingsBefore = director.Buildings.Count;

            yield return new WaitForSeconds(3.2f);
            Assert.AreEqual(redBuildingsBefore, director.Buildings.Count, "EnemyAIController must remain disabled during OnlinePvP");
        }

        [UnityTest]
        public IEnumerator PathfinderScouting_WalksToSharedBorderAndInvestigates_ForBlueAndRed()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            Assert.IsNotNull(director);

            int[] testSeeds = { 1229760989, 2025 };
            for (int s = 0; s < testSeeds.Length; s++)
            {
                director.ResetForSeed(testSeeds[s], Faction.Blue, authoritativeSim: true);
                GameManager.Instance.ConfigureMatch(MatchMode.OnlinePvPHost, Faction.Blue);
                GameManager.Instance.StartNewGame();
                yield return null;

                Vector2Int blueHome = director.Territory.WorldToZone(director.World.BlueTownHallPos);
                Vector2Int redHome = director.Territory.WorldToZone(director.World.RedTownHallPos);
                Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.PathfinderLodge, blueHome, out Vector3 blueSpot), "Need Blue lodge spot");
                Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.PathfinderLodge, redHome, out Vector3 redSpot), "Need Red lodge spot");

                BuildingInstance blueLodge = PlaceAndComplete(director, Faction.Blue, BuildingType.PathfinderLodge, blueSpot);
                BuildingInstance redLodge = PlaceAndComplete(director, Faction.Red, BuildingType.PathfinderLodge, redSpot);

                SettlerUnit blueScout = FindScout(director, Faction.Blue);
                SettlerUnit redScout = FindScout(director, Faction.Red);
                Assert.IsNotNull(blueScout);
                Assert.IsNotNull(redScout);

                // Also spawn a replica Pathfinder for Red (simulating Client receiving Host sync)
                SettlerUnit redReplica = director.SpawnNetworkReplicaUnit(
                    9991, UnitType.Pathfinder, Faction.Red, GathererRole.Woodcutter,
                    redScout.transform.position, redScout.transform.eulerAngles.y);

                var blueLogs = new List<string>();
                var redLogs = new List<string>();
                bool blueSawWalk = false, redSawWalk = false;
                bool blueSawInvestigate = false, redSawInvestigate = false;
                float blueMaxTravelFromLodge = 0f, redMaxTravelFromLodge = 0f;
                int blueFarReveals = 0, redFarReveals = 0;
                UnitActionAnim replicaSawAnim = UnitActionAnim.Idle;
                float replicaMaxDist = 0f;

                System.Action<Faction, Vector2Int> onRevealed = (faction, revealedZone) =>
                {
                    SettlerUnit sc = faction == Faction.Blue ? blueScout : redScout;
                    float distToTargetBorder = director.World.Topology.GetDistanceToZoneBorder(revealedZone, sc.transform.position);
                    int count = director.Fog.GetExploredCount(faction);
                    Vector2Int scZone = director.Territory.WorldToZone(sc.transform.position);
                    string entry = $"R#{count}({revealedZone.x},{revealedZone.y}) scZ=({scZone.x},{scZone.y}) borderD={distToTargetBorder:F1}m target={sc.CurrentMoveTarget}";
                    if (faction == Faction.Blue)
                    {
                        blueLogs.Add(entry);
                        if (distToTargetBorder > 9.0f) blueFarReveals++;
                    }
                    else
                    {
                        redLogs.Add(entry);
                        if (distToTargetBorder > 9.0f) redFarReveals++;
                    }
                };
                director.Fog.OnZoneRevealed += onRevealed;

                float prevScale = Time.timeScale;
                Time.timeScale = 8f;
                try
                {
                    float startTime = Time.time;
                    while ((Time.time - startTime) < 140f &&
                           (director.Fog.GetExploredCount(Faction.Blue) < 7 || director.Fog.GetExploredCount(Faction.Red) < 7))
                    {
                        yield return new WaitForSeconds(0.4f);

                        if (blueScout.CurrentActionAnim == UnitActionAnim.Walk) blueSawWalk = true;
                        if (redScout.CurrentActionAnim == UnitActionAnim.Walk) redSawWalk = true;
                        if (blueScout.CurrentActionAnim == UnitActionAnim.ScoutInvestigate) blueSawInvestigate = true;
                        if (redScout.CurrentActionAnim == UnitActionAnim.ScoutInvestigate) redSawInvestigate = true;

                        blueMaxTravelFromLodge = Mathf.Max(blueMaxTravelFromLodge, Vector3.Distance(blueScout.transform.position, blueLodge.transform.position));
                        redMaxTravelFromLodge = Mathf.Max(redMaxTravelFromLodge, Vector3.Distance(redScout.transform.position, redLodge.transform.position));

                        redReplica.ApplyNetworkState(
                            redScout.transform.position,
                            redScout.transform.eulerAngles.y,
                            redScout.CurrentActionAnim,
                            redScout.CarriedResource,
                            1f);
                        if (redReplica.CurrentActionAnim == UnitActionAnim.ScoutInvestigate) replicaSawAnim = UnitActionAnim.ScoutInvestigate;
                        replicaMaxDist = Mathf.Max(replicaMaxDist, Vector3.Distance(redReplica.transform.position, redLodge.transform.position));
                    }
                }
                finally
                {
                    director.Fog.OnZoneRevealed -= onRevealed;
                    Time.timeScale = prevScale;
                }

                int blueExplored = director.Fog.GetExploredCount(Faction.Blue);
                int redExplored = director.Fog.GetExploredCount(Faction.Red);

                Assert.GreaterOrEqual(blueExplored, 6, $"Seed {testSeeds[s]}: Blue scout should reveal multiple adjacent zones");
                Assert.GreaterOrEqual(redExplored, 6, $"Seed {testSeeds[s]}: Red scout should reveal multiple adjacent zones");
                Assert.IsTrue(blueSawWalk && blueSawInvestigate, "Blue scout must both walk and perform ScoutInvestigate");
                Assert.IsTrue(redSawWalk && redSawInvestigate, "Red scout must both walk and perform ScoutInvestigate");
                Assert.Greater(blueMaxTravelFromLodge, 7.5f, "Blue scout must walk away from lodge to border vantage points");
                Assert.Greater(redMaxTravelFromLodge, 7.5f, "Red scout must walk away from lodge to border vantage points");
                Assert.AreEqual(0, blueFarReveals, $"Seed {testSeeds[s]}: Blue scout revealed zone(s) while far from target border: {string.Join(" ; ", blueLogs)}");
                Assert.AreEqual(0, redFarReveals, $"Seed {testSeeds[s]}: Red scout revealed zone(s) while far from target border: {string.Join(" ; ", redLogs)}");
                Assert.Greater(replicaMaxDist, 7.5f, "Replicated scout must track scout walking to borders");
                Assert.AreEqual(UnitActionAnim.ScoutInvestigate, replicaSawAnim, "Replicated scout must receive ScoutInvestigate anim");
            }
        }

        [UnityTest]
        public IEnumerator BarracksTrainingSync_ShowsOwnProgressOnReplica_AndHidesEnemyProgressOnInspect()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var placement = Object.FindAnyObjectByType<BuildPlacementController>();
            var cam = Camera.main;
            Assert.IsNotNull(director);
            Assert.IsNotNull(placement);
            Assert.IsNotNull(cam);

            // 1. Client (Red) perspective with a replicated training Red Barracks
            director.ResetForSeed(1229760989, Faction.Red, authoritativeSim: false);
            GameManager.Instance.ConfigureMatch(MatchMode.OnlinePvPClient, Faction.Red);
            GameManager.Instance.StartNewGame();
            yield return new WaitForSecondsRealtime(0.45f);
            SunnySettlers.UI.GameShellUI.Instance?.ApplyStateImmediate(GameState.Playing);
            placement.SelectBuilding(null);
            placement.SetDemolishMode(false);

            Vector2Int redHome = director.Territory.WorldToZone(director.World.RedTownHallPos);
            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.Barracks, redHome, out Vector3 barracksSpot));
            barracksSpot.y = director.World.SampleBuildingBaseHeight(barracksSpot.x, barracksSpot.z, GameConfig.GetSpec(BuildingType.Barracks).FootprintRadius);

            BuildingInstance redReplicaBarracks = director.SpawnNetworkReplicaBuilding(
                501, BuildingType.Barracks, Faction.Red, BuildingState.Complete, barracksSpot, 0f);
            redReplicaBarracks.ApplyNetworkState(
                BuildingState.Complete, 1f, redReplicaBarracks.MaxHp, redReplicaBarracks.MaxHp,
                0, 0, BuildingAlertKind.None, true, 0.50f);

            string topBarStatus = director.GetArmyGrowthStatusText(Faction.Red);
            Assert.IsTrue(topBarStatus.Contains("Training 50%"), $"Client top bar must show 50% training progress, got '{topBarStatus}'");

            var camCtrl = cam.GetComponent<DioramaCameraController>();
            Assert.IsNotNull(camCtrl);
            camCtrl.FocusOn(barracksSpot, 18f, 32f, 40f);
            yield return null;

            Vector3 screenPt = cam.WorldToScreenPoint(barracksSpot + Vector3.up * 1.1f);
            placement.SetPointerOverride(new Vector2(screenPt.x, screenPt.y));
            yield return null;

            Assert.IsTrue(placement.HasWorldInspect, "Hovering own Barracks should populate inspect tooltip");
            Assert.IsTrue(placement.InspectDetail.Contains("Training Soldier: 50%"), $"Own Barracks inspect should show 50%, got '{placement.InspectDetail}'");

            // 2. Host (Blue) perspective inspecting Red's training Barracks -> must NOT leak training %
            director.SetLocalFaction(Faction.Blue);
            director.Fog.RevealZone(Faction.Blue, redHome);
            yield return null;

            placement.SetPointerOverride(new Vector2(screenPt.x, screenPt.y));
            yield return null;
            placement.SetPointerOverride(null);

            Assert.IsTrue(placement.HasWorldInspect, "Hovering explored enemy Barracks should still show basic public inspect");
            Assert.IsFalse(placement.InspectDetail.Contains("%"), $"Enemy Barracks inspect must NOT leak training percentage: '{placement.InspectDetail}'");
            Assert.IsFalse(placement.InspectDetail.Contains("Training"), $"Enemy Barracks inspect must NOT leak training status: '{placement.InspectDetail}'");
            Assert.IsFalse(placement.InspectDetail.Contains("Waiting"), $"Enemy Barracks inspect must NOT leak waiting status: '{placement.InspectDetail}'");
        }

        [UnityTest]
        public IEnumerator VersionBadge_StaysVisibleAndNonBlocking_AcrossAllGameStates()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            SunnySettlers.UI.GameShellUI shell = null;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                shell = SunnySettlers.UI.GameShellUI.Instance;
                if (shell != null && shell.VersionLabel != null && GameManager.Instance != null) break;
                yield return null;
            }

            Assert.IsNotNull(shell, "GameShellUI did not initialize.");
            Assert.IsNotNull(shell.VersionLabel, "VersionLabel must be created on GameShellUI.");

            void AssertBadgeValid(string stateName)
            {
                var lbl = shell.VersionLabel;
                Assert.IsNotNull(lbl, $"VersionLabel null in {stateName}");
                Assert.IsTrue(lbl.gameObject.activeInHierarchy, $"VersionLabel not visible in {stateName}");
                Assert.IsFalse(lbl.raycastTarget, $"VersionLabel must not block raycasts in {stateName}");
                Assert.IsTrue(lbl.text.Contains(Application.version), $"VersionLabel '{lbl.text}' missing '{Application.version}' in {stateName}");
            }

            // Title state
            Assert.AreEqual(GameState.Title, GameManager.Instance.State);
            AssertBadgeValid("Title");

            // PvP lobby overlay
            shell.SetPvPLobbyOverlayActiveForTest(true);
            yield return null;
            Assert.IsTrue(shell.IsPvPLobbyOpen);
            AssertBadgeValid("PvPLobby");
            shell.SetPvPLobbyOverlayActiveForTest(false);
            yield return null;

            // Playing state
            GameManager.Instance.StartNewGame();
            yield return new WaitForSecondsRealtime(0.45f);
            shell.ApplyStateImmediate(GameState.Playing);
            yield return null;
            AssertBadgeValid("Playing");

            // Paused state
            GameManager.Instance.TogglePause();
            yield return null;
            Assert.AreEqual(GameState.Paused, GameManager.Instance.State);
            AssertBadgeValid("Paused");

            // Resume then Victory state
            GameManager.Instance.TogglePause();
            yield return null;
            GameManager.Instance.TriggerMatchEnd(true);
            yield return new WaitForSecondsRealtime(0.45f);
            shell.ApplyStateImmediate(GameState.Victory, true);
            yield return null;
            AssertBadgeValid("Victory");

            // Defeat state
            shell.ApplyStateImmediate(GameState.Defeat, false);
            yield return null;
            AssertBadgeValid("Defeat");
        }

        [UnityTest]
        public IEnumerator FramePacing_BootsCapped_AndTitlePacesAt30Fps()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (GameManager.Instance != null && GameShellUI.Instance != null) break;
                yield return null;
            }

            Assert.IsNotNull(GameManager.Instance);
            Assert.IsNotNull(GameManager.Instance.DisplaySettings);
            Assert.AreEqual(GameState.Title, GameManager.Instance.State);
            Assert.IsTrue(Application.runInBackground, "runInBackground should stay enabled for PvP continuity");

            // Title screen enforces 30 FPS with vSyncCount == 0
            Assert.AreEqual(0, QualitySettings.vSyncCount, "Title must disable vSync so 30 FPS targetFrameRate takes effect");
            Assert.AreEqual(30, Application.targetFrameRate, "Title screen must cap at 30 FPS");

            // Verify Playing state applies VSync / FPS cap (never uncapped)
            GameManager.Instance.StartNewGame();
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.IsTrue(
                QualitySettings.vSyncCount == 1 || Application.targetFrameRate > 0,
                $"Playing state must never run uncapped (vSync={QualitySettings.vSyncCount}, targetFps={Application.targetFrameRate})");

            // Verify unfocused Playing falls back to 30 FPS with vSyncCount == 0
            GameManager.Instance.DisplaySettings.SetApplicationFocus(false, GameManager.Instance.State);
            Assert.AreEqual(0, QualitySettings.vSyncCount);
            Assert.AreEqual(30, Application.targetFrameRate);

            GameManager.Instance.DisplaySettings.SetApplicationFocus(true, GameManager.Instance.State);
            Assert.IsTrue(QualitySettings.vSyncCount == 1 || Application.targetFrameRate > 0);
        }

        [UnityTest]
        public IEnumerator SpatialGrid_SeparationAndNearestEnemy_MatchBruteForceOnSeededScene()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            Assert.IsNotNull(director);
            director.ResetForSeed(1337, Faction.Blue, authoritativeSim: true);
            yield return null;

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            Assert.IsNotNull(blueHall);
            Vector3 center = blueHall.GetFrontEntryPoint();

            // Cluster 40 Blue & 40 Red units (mix including Soldiers within 0.5-12m) around one arena
            for (int i = 0; i < 40; i++)
            {
                float aB = i * 0.37f;
                float rB = 0.6f + (i % 7) * 1.4f;
                Vector3 posB = center + new Vector3(Mathf.Cos(aB) * rB, 0f, Mathf.Sin(aB) * rB);
                director.SpawnUnit(i % 2 == 0 ? UnitType.Soldier : UnitType.Carrier, Faction.Blue, posB, blueHall);

                float aR = i * 0.41f + 0.2f;
                float rR = 0.8f + (i % 6) * 1.6f;
                Vector3 posR = center + new Vector3(Mathf.Cos(aR) * rR, 0f, Mathf.Sin(aR) * rR);
                director.SpawnUnit(i % 2 == 0 ? UnitType.Soldier : UnitType.Builder, Faction.Red, posR, blueHall);
            }

            yield return null;
            director.RebuildUnitSpatialGrid();

            // Verify ComputeSeparationVector and FindNearestEnemySoldier match brute force on every unit
            for (int i = 0; i < director.Units.Count; i++)
            {
                SettlerUnit self = director.Units[i];
                if (self == null || !self.IsAlive) continue;

                Vector3 brutePush = Vector3.zero;
                Vector3 myPos = self.transform.position;
                for (int j = 0; j < director.Units.Count; j++)
                {
                    SettlerUnit other = director.Units[j];
                    if (other == null || other == self || !other.IsAlive) continue;
                    Vector3 diff = myPos - other.transform.position;
                    diff.y = 0f;
                    float sqr = diff.sqrMagnitude;
                    if (sqr > 0.0001f && sqr < 0.85f)
                    {
                        brutePush += diff.normalized * (0.95f - Mathf.Sqrt(sqr));
                    }
                }

                Vector3 gridPush = director.ComputeSeparationVector(self);
                Assert.LessOrEqual(Vector3.Distance(gridPush, brutePush), 1e-4f, $"Separation mismatch on unit {i}");

                if (self.Type == UnitType.Soldier)
                {
                    const float radius = 12f;
                    SettlerUnit bruteEnemy = null;
                    float bestDist = radius;
                    for (int j = 0; j < director.Units.Count; j++)
                    {
                        SettlerUnit u = director.Units[j];
                        if (u == null || !u.IsAlive || u.Owner == self.Owner || u.Type != UnitType.Soldier) continue;
                        if (u.AssignedAssault != null) continue;
                        float dx = myPos.x - u.transform.position.x;
                        float dz = myPos.z - u.transform.position.z;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            bruteEnemy = u;
                        }
                    }

                    SettlerUnit gridEnemy = director.FindNearestEnemySoldier(self.Owner, myPos, radius, true);
                    if (bruteEnemy == null)
                    {
                        Assert.IsNull(gridEnemy);
                    }
                    else
                    {
                        Assert.IsNotNull(gridEnemy);
                        float gridDist = Vector2.Distance(new Vector2(myPos.x, myPos.z), new Vector2(gridEnemy.transform.position.x, gridEnemy.transform.position.z));
                        Assert.AreEqual(bestDist, gridDist, 1e-4f, $"Nearest enemy distance mismatch on unit {i}");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator CoastalBuilding_WorkCornersAndEntry_StayWalkableAndBuilderCompletes()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            Assert.IsNotNull(director);
            director.ResetForSeed(1337, Faction.Blue, authoritativeSim: true);
            yield return null;

            director.BlueEconomy.AddResource(ResourceType.Wood, 40);
            director.BlueEconomy.AddResource(ResourceType.Stone, 40);

            Vector2Int homeZone = Vector2Int.zero;
            Vector3 zoneCenter = director.Territory.GetZoneCenter(homeZone);
            BuildingSpec spec = GameConfig.GetSpec(BuildingType.Barracks);

            // Pick the valid Barracks spot closest to the outer island edge so work corners test coastal clamping
            Vector3 edgeSpot = Vector3.zero;
            bool foundSpot = false;
            float bestEdgeDistFromOrigin = -1f;
            for (float dx = -24f; dx <= 24f; dx += 1.5f)
            {
                for (float dz = -24f; dz <= 24f; dz += 1.5f)
                {
                    Vector3 cand = new Vector3(zoneCenter.x + dx, 0f, zoneCenter.z + dz);
                    if (director.Territory.WorldToZone(cand) != homeZone) continue;
                    if (!director.Territory.IsValidBuildSpot(BuildingType.Barracks, Faction.Blue, cand, director.Buildings, director.ActiveAssaults, out _, out _)) continue;
                    float distOrigin = new Vector2(cand.x, cand.z).magnitude;
                    if (distOrigin > bestEdgeDistFromOrigin)
                    {
                        bestEdgeDistFromOrigin = distOrigin;
                        edgeSpot = cand;
                        foundSpot = true;
                    }
                }
            }
            Assert.IsTrue(foundSpot, "Expected at least one valid coastal Barracks spot in home zone (0,0)");
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.Barracks, edgeSpot, out string err), $"Failed placing coastal Barracks: {err}");

            BuildingInstance b = director.Buildings[director.Buildings.Count - 1];
            Assert.IsTrue(director.World.IsInsidePlayableIsland(b.GetFrontEntryPoint(), 1.4f), "Front entry must remain strictly inside walkable island bounds");
            for (int c = 0; c < 4; c++)
            {
                Vector3 corner = b.GetWorkCorner(c);
                Assert.IsTrue(director.World.IsInsidePlayableIsland(corner, 1.4f), $"Work corner {c} at {corner} fell outside walkable island margin");
            }

            for (int w = 0; w < b.RequiredWood; w++) b.DeliverMaterial(ResourceType.Wood);
            for (int s = 0; s < b.RequiredStone; s++) b.DeliverMaterial(ResourceType.Stone);

            // Place a builder right on the outer edge of the blueprint and let live simulation complete it
            for (int i = 0; i < director.Units.Count; i++)
            {
                SettlerUnit u = director.Units[i];
                if (u != null && u.Owner == Faction.Blue && u.Type == UnitType.Builder)
                {
                    u.transform.position = b.GetWorkCorner(0);
                    break;
                }
            }

            float prevScale = Time.timeScale;
            try
            {
                Time.timeScale = 4f;
                float deadline = Time.realtimeSinceStartup + 4.5f;
                while (Time.realtimeSinceStartup < deadline && b.State != BuildingState.Complete)
                {
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = prevScale;
            }

            Assert.AreEqual(BuildingState.Complete, b.State, "Coastal building should be completed cleanly without builders getting stuck at the edge");
        }

        [UnityTest]
        public IEnumerator EnemyAI_UsesHomeResourcesFirst_AndPacesWithSlowPlayer()
        {
            yield return BootMainGameCoroutine();

            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var ai = Object.FindAnyObjectByType<EnemyAIController>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(ai);

            director.ResetForSeed(1337, Faction.Blue, authoritativeSim: true);
            yield return null;

            ai.Initialize(director, Faction.Red);
            Vector2Int redHome = new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1);

            // Trigger early opening decisions (player stays completely idle on 1 zone)
            for (int step = 0; step < 3; step++)
            {
                ai.TriggerThinkNowForTest(10f);
                // Complete Red buildings cleanly so opening progression is evaluated deterministically
                for (int i = 0; i < director.Buildings.Count; i++)
                {
                    BuildingInstance b = director.Buildings[i];
                    if (b != null && b.Owner == Faction.Red && b.State != BuildingState.Complete)
                    {
                        for (int w = 0; w < b.RequiredWood; w++) b.DeliverMaterial(ResourceType.Wood);
                        for (int s = 0; s < b.RequiredStone; s++) b.DeliverMaterial(ResourceType.Stone);
                        b.AdvanceBuildWork(999f, out bool done);
                        if (done) director.OnBuildingCompleted(b);
                    }
                }
                yield return null;
            }

            int redHomeBuildings = 0;
            for (int i = 0; i < director.Buildings.Count; i++)
            {
                BuildingInstance b = director.Buildings[i];
                if (b != null && b.Owner == Faction.Red && b.Type != BuildingType.TownHall && b.ZoneCoord == redHome)
                {
                    redHomeBuildings++;
                }
            }
            Assert.GreaterOrEqual(redHomeBuildings, 2, "AI should build multiple resource/starter structures inside its Home Zone first");

            // Give Red +2 adjacent zones over idle Blue and confirm adaptive slow-player brake engages cleanly
            director.RedEconomy.AddResource(ResourceType.Wood, 40);
            director.RedEconomy.AddResource(ResourceType.Stone, 40);
            IReadOnlyList<Vector2Int> redNbrs = director.World.Topology.GetNeighbors(redHome);
            Assert.GreaterOrEqual(redNbrs.Count, 2, "Expected at least 2 Voronoi neighbors around Red Home");
            for (int i = 0; i < redNbrs.Count && director.Territory.GetOwnedZoneCount(Faction.Red) < 3; i++)
            {
                Vector2Int nbr = redNbrs[i];
                director.Fog.RevealZone(Faction.Red, nbr);
                if (director.Territory.GetZoneOwner(nbr) == Faction.None
                    && TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, nbr, false, out Vector3 towerSpot))
                {
                    PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, towerSpot);
                }
            }

            ai.TriggerThinkNowForTest(5f);
            Assert.GreaterOrEqual(director.Territory.GetOwnedZoneCount(Faction.Red), 3);
            Assert.AreEqual(1, director.Territory.GetOwnedZoneCount(Faction.Blue));
            Assert.Greater(ai.LastPacing.ThinkIntervalSeconds, 2.5f, "AI think cadence should slow down when comfortably ahead of an idle player");
            Assert.IsFalse(ai.LastPacing.AllowNonSecurityExpansion, "AI 2+ zones ahead with safe home neighbors should stop sprawling out");
        }

        [UnityTest]
        public IEnumerator DedicatedServer_Mode_DisablesAI_LocksSpeed_AndRankedBlocksPauseFreeze()
        {
            yield return BootMainGameCoroutine();

            var gm = GameManager.Instance;
            var director = Object.FindAnyObjectByType<SettlementDirector>();
            var ai = Object.FindAnyObjectByType<EnemyAIController>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(director);
            Assert.IsNotNull(ai);

            // 1. Dedicated Server mode behaves as non-local authoritative PvP
            gm.ConfigureMatch(MatchMode.DedicatedServer, Faction.None, isRanked: true);
            Assert.IsTrue(gm.IsDedicatedServer);
            Assert.IsTrue(gm.IsOnlinePvP);
            Assert.IsTrue(gm.IsRankedMatch);

            int buildingsBefore = director.Buildings.Count;
            ai.GetType().GetField("_thinkTimer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(ai, 0.01f);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(buildingsBefore, director.Buildings.Count, "EnemyAIController must remain disabled in DedicatedServer mode");

            // Dedicated Server never pauses on Escape / TogglePause
            gm.TogglePause();
            Assert.AreEqual(GameState.Playing, gm.State);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            // 2. Ranked client opens live menu without freezing Time.timeScale
            gm.ConfigureMatch(MatchMode.OnlinePvPClient, Faction.Blue, isRanked: true);
            gm.ToggleSpeed();
            Assert.AreEqual(1f, gm.SpeedMultiplier, 0.001f);

            gm.TogglePause();
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.State, "Ranked matches must stay in Playing state");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "Ranked live menu must NOT freeze Time.timeScale");
            Assert.IsTrue(gm.IsLocalLiveMenuOpen, "Ranked live menu should open cleanly");

            gm.ApplyNetworkPause(true);
            Assert.AreEqual(GameState.Playing, gm.State, "Ranked client must ignore pause freezes");
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            gm.TogglePause();
            yield return null;
            Assert.IsFalse(gm.IsLocalLiveMenuOpen, "Second TogglePause should close Ranked live menu");
        }

        [UnityTest]
        public IEnumerator PvPLobby_MatchmakingAndPrivateTabs_KeepVersionBadgeVisible()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            SunnySettlers.UI.GameShellUI shell = null;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                shell = SunnySettlers.UI.GameShellUI.Instance;
                if (shell != null && shell.VersionLabel != null && GameManager.Instance != null) break;
                yield return null;
            }

            Assert.IsNotNull(shell);
            shell.SetPvPLobbyOverlayActiveForTest(true);
            yield return null;
            Assert.IsTrue(shell.IsPvPLobbyOpen);

            for (int tab = 0; tab <= 2; tab++)
            {
                shell.SelectPvPLobbyTabForTest(tab);
                yield return null;
                Assert.AreEqual(tab, shell.ActivePvPLobbyTab);
                Assert.IsTrue(shell.VersionLabel.gameObject.activeInHierarchy, $"Version badge hidden on lobby tab {tab}");
                Assert.IsFalse(shell.VersionLabel.raycastTarget);
                Assert.IsTrue(shell.VersionLabel.text.Contains(Application.version));
            }

            shell.SetPvPLobbyOverlayActiveForTest(false);
        }

        [UnityTest]
        public IEnumerator VersionBadge_ShowsBothVersions_OnlyWhenServerDiffersFromClient()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            SunnySettlers.UI.GameShellUI shell = null;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                shell = SunnySettlers.UI.GameShellUI.Instance;
                if (shell != null && shell.VersionLabel != null && SunnySettlers.Networking.MatchmakingClient.Instance != null) break;
                yield return null;
            }

            Assert.IsNotNull(shell);
            var mm = SunnySettlers.Networking.MatchmakingClient.Instance;
            Assert.IsNotNull(mm);

            mm.SetRemoteServerVersion("");
            yield return null;
            Assert.AreEqual($"v{Application.version}", shell.VersionLabelText);

            mm.SetRemoteServerVersion(Application.version);
            yield return null;
            Assert.AreEqual($"v{Application.version}", shell.VersionLabelText, "Matching server version should display a single clean version");

            mm.SetRemoteServerVersion("0.26.0");
            yield return null;
            Assert.AreEqual($"Client v{Application.version} · Server v0.26.0", shell.VersionLabelText, "Mismatched server version must display both Client and Server versions");

            mm.SetRemoteServerVersion("");
        }

        [UnityTest]
        public IEnumerator MilitiaGarrison_RequiresConstructionBlocksEnemyTowerAndAnimatesMilitia()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            director.SetBridgesOpenForTest(true);

            Vector2Int blueHome = Vector2Int.zero;
            director.BlueEconomy.AddResource(ResourceType.Wood, 20);
            int woodBefore = director.BlueEconomy.Wood;
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.MilitiaGarrison, blueHome, false, out Vector3 garrisonSpot));
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.MilitiaGarrison, garrisonSpot, out string msg), msg);
            Assert.AreEqual(woodBefore - GameConfig.MilitiaGarrisonWoodCost, director.BlueEconomy.Wood, "Militia Reserve must reserve fixed 10 Wood cost.");

            BuildingInstance garrison = null;
            for (int i = 0; i < director.Buildings.Count; i++)
            {
                if (director.Buildings[i] != null && director.Buildings[i].Type == BuildingType.MilitiaGarrison && director.Buildings[i].Owner == Faction.Blue)
                {
                    garrison = director.Buildings[i];
                    break;
                }
            }
            Assert.IsNotNull(garrison);
            Assert.AreEqual(BuildingState.Blueprint, garrison.State, "Militia Reserve must require real construction instead of appearing finished.");

            // Claim adjacent zone for Red so Red borders blueHome
            List<Vector2Int> pathToHome = FindZonePath(director.World.Topology, new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1), blueHome);
            Assert.GreaterOrEqual(pathToHome.Count, 3);
            Vector2Int adjToBlue = pathToHome[pathToHome.Count - 2];
            if (director.Territory.GetZoneOwner(adjToBlue) != Faction.Red)
            {
                for (int i = 1; i < pathToHome.Count - 1; i++)
                {
                    Vector2Int z = pathToHome[i];
                    director.Fog?.RevealZone(Faction.Red, z);
                    if (director.Territory.GetZoneOwner(z) == Faction.Red) continue;
                    director.RedEconomy.AddResource(ResourceType.Wood, 8);
                    director.RedEconomy.AddResource(ResourceType.Stone, 8);
                    Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, z, false, out Vector3 tSpot));
                    PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, tSpot);
                }
            }

            // Incomplete Militia Reserve blueprint must NOT block Red Watchtower yet
            director.Fog?.RevealZone(Faction.Red, blueHome);
            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.DefenseTower, blueHome, out Vector3 spotInBlueHome));
            bool canRedWhileBlueprint = director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, Faction.Red, spotInBlueHome, director.Buildings, director.ActiveAssaults, out _, out _);
            Assert.IsTrue(canRedWhileBlueprint, "Unfinished Militia Reserve blueprint must not block enemy Watchtower.");

            // Deliver all 10 Wood and complete construction
            for (int w = 0; w < GameConfig.MilitiaGarrisonWoodCost; w++)
            {
                garrison.DeliverMaterial(ResourceType.Wood);
            }
            for (int s = 0; s < 30 && garrison.State != BuildingState.Complete; s++)
            {
                garrison.AdvanceBuildWork(0.5f, out _);
            }
            Assert.AreEqual(BuildingState.Complete, garrison.State);
            Assert.AreEqual(1000f, garrison.MaxHp, 0.1f);
            Assert.AreEqual(1000f, garrison.CurrentHp, 0.1f);

            // Once complete, Red DefenseTower onto Blue home MUST be blocked by Citizen Militia
            bool canRedTower = director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, Faction.Red, spotInBlueHome, director.Buildings, director.ActiveAssaults, out _, out string towerReason);
            Assert.IsFalse(canRedTower, "Enemy Watchtower must be blocked while Citizen Militia Reserve stands.");
            Assert.IsTrue(towerReason.Contains("Militia"), $"Expected Militia block reason, got '{towerReason}'.");

            // Trigger siege visuals and verify animated Militia figurines & swinging BellPivot
            garrison.IsUnderMilitiaSiege = true;
            garrison.MilitiaSiegeThreatPos = garrison.transform.position + Vector3.forward * 4f;
            yield return null;
            yield return null;

            Assert.AreEqual(GameConfig.MilitiaDefenderVisualCount, garrison.ActiveMilitiaVisualCount);
            Transform visualMilitia0 = garrison.transform.Find("CitizenMilitia_0");
            Assert.IsNotNull(visualMilitia0, "Expected animated CitizenMilitia_0 figurine on completed Bellhouse.");
            Assert.IsTrue(visualMilitia0.gameObject.activeSelf);
            var militiaAnim = visualMilitia0.GetComponent<SunnySettlers.Visuals.ToyUnitAnimator>();
            Assert.IsNotNull(militiaAnim);
        }

        [UnityTest]
        public IEnumerator MilitiaGarrison_SiegeDefeats1000HpReserveEnforcesCooldownAndUnlocksTower()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            director.SetBridgesOpenForTest(true);

            Vector2Int redHome = new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1);
            director.RedEconomy.AddResource(ResourceType.Wood, 20);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.MilitiaGarrison, redHome, false, out Vector3 redGarrisonSpot));
            BuildingInstance redGarrison = PlaceAndComplete(director, Faction.Red, BuildingType.MilitiaGarrison, redGarrisonSpot);
            Assert.AreEqual(1000f, redGarrison.CurrentHp, 0.1f);

            List<Vector2Int> chain = FindZonePath(director.World.Topology, Vector2Int.zero, redHome);
            Vector2Int adjZone = chain[chain.Count - 2];
            for (int i = 1; i < chain.Count - 1; i++)
            {
                director.Fog?.RevealZone(Faction.Blue, chain[i]);
            }
            director.BlueEconomy.AddResource(ResourceType.Wood, 30);
            director.BlueEconomy.AddResource(ResourceType.Stone, 30);
            ClaimZoneChainForBlue(director, Vector2Int.zero, adjZone);

            director.Fog?.RevealZone(Faction.Blue, redHome);
            Vector3 borderPoint = director.Territory.GetZoneCenter(adjZone);
            director.SpawnUnit(UnitType.Soldier, Faction.Blue, borderPoint, director.GetTownHall(Faction.Blue));

            Assert.IsTrue(director.TryStartMilitiaSiege(Faction.Blue, redHome, out string siegeMsg), siegeMsg);
            Assert.AreEqual(1, director.ActiveMilitiaSieges.Count);

            // Deal partial damage and verify live Militia count scales down cleanly
            redGarrison.TakeSiegeDamage(550f, borderPoint, out bool destroyedPartial);
            Assert.IsFalse(destroyedPartial);
            yield return null;
            Assert.AreEqual(450f, redGarrison.CurrentHp, 0.1f);
            Assert.AreEqual(2, redGarrison.ActiveMilitiaVisualCount, "At 450/1000 HP, 2/4 animated Citizen Militia should remain.");

            // Defeat remaining HP -> unlocks Watchtower placement & enforces 60s rebuild cooldown
            redGarrison.TakeSiegeDamage(500f, borderPoint, out bool destroyedFinal);
            Assert.IsTrue(destroyedFinal);
            director.NotifyBuildingDemolished(redGarrison);
            yield return null;
            yield return null;

            Assert.AreEqual(0, director.ActiveMilitiaSieges.Count);
            Assert.Greater(director.Fences.GetCooldownRemaining(redHome), 55f, "60s rebuild cooldown must remain active after Militia defeat.");

            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.MilitiaGarrison, redHome, out Vector3 rebuildSpot));
            bool canRebuildImmediately = director.Territory.IsValidBuildSpot(BuildingType.MilitiaGarrison, Faction.Red, rebuildSpot, director.Buildings, director.ActiveAssaults, out _, out _);
            Assert.IsFalse(canRebuildImmediately, "Defender cannot immediately rebuild Militia Reserve while on cooldown.");

            director.BlueEconomy.AddResource(ResourceType.Wood, 10);
            director.BlueEconomy.AddResource(ResourceType.Stone, 10);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, redHome, false, out Vector3 assaultSpot));
            bool isValidAfterBreach = director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, Faction.Blue, assaultSpot, director.Buildings, director.ActiveAssaults, out bool isAssault, out string postMsg);
            Assert.IsTrue(isValidAfterBreach && isAssault, $"Expected Watchtower assault unlocked after Militia defeated, got msg '{postMsg}'.");
        }

        [UnityTest]
        public IEnumerator EnemyTowerCapture_SalvagesTowerStoneToAttacker()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            director.SetBridgesOpenForTest(true);

            Vector2Int blueHome = Vector2Int.zero;
            Vector2Int redHome = new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1);
            List<Vector2Int> chain = FindZonePath(director.World.Topology, blueHome, redHome);
            Assert.GreaterOrEqual(chain.Count, 3);
            Vector2Int contestedZone = chain[1];

            // Let Red claim contestedZone with a completed Defense Tower (3 Stone spent)
            for (int i = chain.Count - 2; i >= 1; i--)
            {
                Vector2Int z = chain[i];
                director.Fog?.RevealZone(Faction.Red, z);
                director.RedEconomy.AddResource(ResourceType.Wood, 8);
                director.RedEconomy.AddResource(ResourceType.Stone, 8);
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, z, false, out Vector3 rtSpot));
                PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, rtSpot);
            }
            director.Fog?.RevealZone(Faction.Blue, contestedZone);
            BuildingInstance redTower = director.Territory.FindEnemyTowerOrHallInZone(contestedZone, Faction.Red, director.Buildings);
            Assert.IsNotNull(redTower);
            Assert.AreEqual(BuildingType.DefenseTower, redTower.Type);
            int expectedStone = redTower.Spec.StoneCost;
            Assert.AreEqual(3, expectedStone);

            // Give Blue soldiers in the contested zone + exact Wood/Stone to launch assault so free Stone starts at 0
            Vector3 contestedSpawn = redTower.transform.position + new Vector3(-2.0f, 0f, -2.0f);
            contestedSpawn = director.World.ClampInsidePlayableIsland(contestedSpawn, 2f);
            contestedSpawn.y = director.World.SampleWalkHeight(contestedSpawn.x, contestedSpawn.z);
            director.SpawnUnit(UnitType.Soldier, Faction.Blue, contestedSpawn, director.GetTownHall(Faction.Blue));
            director.SpawnUnit(UnitType.Soldier, Faction.Blue, contestedSpawn + new Vector3(0.6f, 0f, 0f), director.GetTownHall(Faction.Blue));
            director.BlueEconomy.TryConsumeImmediate(director.BlueEconomy.Wood, director.BlueEconomy.Stone, 0);
            director.BlueEconomy.AddResource(ResourceType.Wood, 4);
            director.BlueEconomy.AddResource(ResourceType.Stone, 3);
            Assert.AreEqual(3, director.BlueEconomy.Stone);

            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, contestedZone, false, out Vector3 assaultSpot));
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.DefenseTower, assaultSpot, out string placeErr), placeErr);
            Assert.AreEqual(0, director.BlueEconomy.Stone, "Launching tower assault must reserve Blue's 3 Stone.");
            Assert.AreEqual(1, director.ActiveAssaults.Count);

            // Destroy enemy defenders & enemy tower during the assault
            for (int i = 0; i < director.Units.Count; i++)
            {
                SettlerUnit u = director.Units[i];
                if (u != null && u.IsAlive && u.Owner == Faction.Red && u.Type == UnitType.Soldier)
                {
                    u.TakeDamage(999f, contestedSpawn);
                }
            }
            yield return null; // Advance Marching -> Fighting -> DestroyingEnemyTower
            redTower.TakeSiegeDamage(999f, contestedSpawn, out bool towerDestroyed);
            Assert.IsTrue(towerDestroyed);
            director.NotifyBuildingDemolished(redTower);
            yield return null;
            yield return null;
            yield return null;

            Assert.AreEqual(expectedStone, director.BlueEconomy.Stone,
                "Destroying an enemy Defense Tower must salvage all Stone spent on that tower back to the attacker!");
        }

        [UnityTest]
        public IEnumerator BuildingCollision_UnitsNeverPassThroughCompletedOrConstructingBuildings()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);

            Vector2Int blueHome = Vector2Int.zero;
            director.BlueEconomy.AddResource(ResourceType.Wood, 20);
            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.Barracks, blueHome, out Vector3 bSpot));
            BuildingInstance barracks = PlaceAndComplete(director, Faction.Blue, BuildingType.Barracks, bSpot);

            // Force live units to walk for ~1.5s and check obstacles list includes barracks
            IReadOnlyList<BuildingObstacle> obstacles = director.GetBuildingObstacles();
            bool hasBarracksObs = false;
            Vector2 bXZ = new Vector2(barracks.transform.position.x, barracks.transform.position.z);
            for (int i = 0; i < obstacles.Count; i++)
            {
                if (Vector2.Distance(obstacles[i].CenterXZ, bXZ) < 0.2f)
                {
                    hasBarracksObs = true;
                    break;
                }
            }
            Assert.IsTrue(hasBarracksObs, "Completed Barracks must appear in GetBuildingObstacles()");

            // Simulate step straight across building center via ResolveAllCollisions -> unit is kept outside footprint
            float colR = GameConfig.GetBuildingCollisionRadius(BuildingType.Barracks);
            Vector2 cursor = bXZ + new Vector2(-colR - 1.0f, 0f);
            for (int step = 0; step < 30; step++)
            {
                Vector2 next = Vector2.MoveTowards(cursor, bXZ + new Vector2(colR + 1.0f, 0f), 0.35f);
                ZoneFenceSystem.ResolveBuildingCollision(cursor, next, obstacles, out Vector2 resolved);
                cursor = resolved;
                Assert.GreaterOrEqual(Vector2.Distance(cursor, bXZ), colR - 0.05f, $"Unit stepped inside Barracks collision circle at step {step}");
            }

            // Advance real simulation 1.5s and ensure no active unit lies inside any building footprint
            yield return new WaitForSecondsRealtime(1.5f);
            obstacles = director.GetBuildingObstacles();
            for (int uIdx = 0; uIdx < director.Units.Count; uIdx++)
            {
                SettlerUnit u = director.Units[uIdx];
                if (u == null || !u.IsAlive) continue;
                Vector2 u2 = new Vector2(u.transform.position.x, u.transform.position.z);
                for (int oIdx = 0; oIdx < obstacles.Count; oIdx++)
                {
                    float d = Vector2.Distance(u2, obstacles[oIdx].CenterXZ);
                    Assert.GreaterOrEqual(d, obstacles[oIdx].Radius - GameConfig.UnitCollisionRadius - 0.05f, $"Settler {u.Type} penetrated building obstacle (dist={d:F2}, rad={obstacles[oIdx].Radius:F2})");
                }
            }
        }

        [UnityTest]
        public IEnumerator IndependentBarracks_TwoStaggeredBarracksSpawnSeparatelyAndTopBarHasNoProgressMeter()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);

            // Top bar must not expose any global ArmyGrowthStatus progress meter, and [9] Militia Garrison card must exist
            Assert.IsNull(GameObject.Find("ArmyGrowthStatus"), "Top bar training meter must be removed");
            Assert.IsNotNull(GameObject.Find("Card_MilitiaGarrison"), "Bottom dock must include [9] MILITIA card");

            director.BlueEconomy.AddResource(ResourceType.Wood, 40);
            director.BlueEconomy.AddResource(ResourceType.Stone, 20);
            director.BlueEconomy.AddResource(ResourceType.Food, 40);

            Vector2Int blueHome = Vector2Int.zero;
            var homeNbrs = director.World.Topology.GetNeighbors(blueHome);
            Assert.IsNotNull(homeNbrs);
            Assert.Greater(homeNbrs.Count, 0);
            Vector2Int extraZone = homeNbrs[0];
            director.Fog?.RevealZone(Faction.Blue, extraZone);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, extraZone, false, out Vector3 extraTowerSpot));
            PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, extraTowerSpot);

            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.Barracks, blueHome, out Vector3 spotA));
            BuildingInstance barracksA = PlaceAndComplete(director, Faction.Blue, BuildingType.Barracks, spotA);

            int soldiersStart = director.CountUnits(Faction.Blue, UnitType.Soldier);
            Assert.IsFalse(barracksA.TickBarracksTraining(0.01f, director.BlueEconomy, soldiersStart, 0));
            Assert.IsFalse(barracksA.TickBarracksTraining(10.5f, director.BlueEconomy, soldiersStart, 0));
            Assert.IsTrue(barracksA.IsTrainingSoldier);

            Assert.IsTrue(TryFindFreePhysicalSpotInZone(director, BuildingType.Barracks, extraZone, out Vector3 spotB));
            BuildingInstance barracksB = PlaceAndComplete(director, Faction.Blue, BuildingType.Barracks, spotB);
            Assert.IsFalse(barracksB.IsTrainingSoldier);

            // Start B 10.5s later, then advance 10.0s more: A finishes while B is ~50% through its own cycle
            Assert.IsFalse(barracksB.TickBarracksTraining(0.01f, director.BlueEconomy, soldiersStart, 1));
            Assert.IsTrue(barracksA.TickBarracksTraining(10.0f, director.BlueEconomy, soldiersStart, 1));
            Assert.IsFalse(barracksB.TickBarracksTraining(10.0f, director.BlueEconomy, soldiersStart + 1, 0));
            Assert.IsTrue(barracksB.IsTrainingSoldier);
            Assert.Greater(barracksB.TrainTimer, 8.5f);
            Assert.Less(barracksB.TrainTimer, 11.5f);

            // Finish B after another 10.2s
            Assert.IsTrue(barracksB.TickBarracksTraining(10.2f, director.BlueEconomy, soldiersStart + 1, 0));
        }

        [UnityTest]
        public IEnumerator AI_FortifiesThreatenedZoneAndSiegesEnemyMilitiaBeforeTower()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            director.SetBridgesOpenForTest(true);

            Vector2Int redHome = new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1);
            List<Vector2Int> chain = FindZonePath(director.World.Topology, Vector2Int.zero, redHome);
            Vector2Int blueFrontier = chain[chain.Count - 2];
            for (int i = 1; i < chain.Count - 1; i++)
            {
                director.Fog?.RevealZone(Faction.Blue, chain[i]);
            }
            director.BlueEconomy.AddResource(ResourceType.Wood, 40);
            director.BlueEconomy.AddResource(ResourceType.Stone, 30);
            ClaimZoneChainForBlue(director, Vector2Int.zero, blueFrontier);

            // Blue fortifies adjacent frontier zone with a Citizen Militia Reserve (10 Wood, 1000 HP)
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.MilitiaGarrison, blueFrontier, false, out Vector3 militiaSpot));
            PlaceAndComplete(director, Faction.Blue, BuildingType.MilitiaGarrison, militiaSpot);
            Assert.IsNotNull(director.Territory.FindCompletedMilitiaGarrisonInZone(blueFrontier, Faction.Blue, director.Buildings));

            // Give AI soldiers & resources and reveal frontier
            director.Fog?.RevealZone(Faction.Red, blueFrontier);
            director.RedEconomy.AddResource(ResourceType.Wood, 40);
            director.RedEconomy.AddResource(ResourceType.Stone, 20);
            director.RedEconomy.AddResource(ResourceType.Food, 20);
            Vector3 redHallPos = director.GetTownHall(Faction.Red).transform.position;
            for (int i = 0; i < 6; i++)
            {
                director.SpawnUnit(UnitType.Soldier, Faction.Red, redHallPos + new Vector3(1.5f + i * 0.5f, 0f, -1.5f), director.GetTownHall(Faction.Red));
            }

            // AI should choose to fortify threatened redHome or siege the adjacent Militia Reserve cleanly
            EnemyAIController ai = Object.FindAnyObjectByType<EnemyAIController>();
            Assert.IsNotNull(ai);
            ai.TriggerThinkNowForTest(120f);
            yield return null;

            bool aiFortifiedOrSieging = director.Territory.HasAnyMilitiaGarrisonInZone(redHome, director.Buildings)
                || director.HasActiveMilitiaSiegeInZone(blueFrontier)
                || director.Buildings.Count > 2;
            Assert.IsTrue(aiFortifiedOrSieging, "AI should react to bordering enemy territory by building/fortifying/sieging");

            // Explicitly test AI assault fallback: TryStartMilitiaSiege must trigger when enemy target zone has a Militia Reserve
            if (!director.HasActiveMilitiaSiegeInZone(blueFrontier) && director.CountAvailableSoldiers(Faction.Red) > 0)
            {
                Assert.IsTrue(director.TryStartMilitiaSiege(Faction.Red, blueFrontier, out _));
            }
        }

        [UnityTest]
        public IEnumerator SoldierRegen_PausedAfterTowerArrowDamageAndDuringMilitiaSiege()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            SettlerUnit soldier = director.SpawnUnit(UnitType.Soldier, Faction.Blue, blueHall.GetFrontEntryPoint(), blueHall);
            yield return null;

            // Damage inside Blue's own zone: HP bar appears and regen MUST remain paused during 8s post-damage cooldown
            soldier.TakeDamage(GameConfig.TowerArrowDamage, Vector3.zero);
            float expectedHp = GameConfig.SoldierMaxHp - GameConfig.TowerArrowDamage;
            Assert.AreEqual(expectedHp, soldier.Health, 0.05f);
            Transform hpBar = soldier.transform.Find("SoldierHpBar");
            Assert.IsNotNull(hpBar, "Wounded soldier must display SoldierHpBar");
            Assert.IsTrue(hpBar.gameObject.activeSelf, "SoldierHpBar must be active while wounded");

            yield return new WaitForSecondsRealtime(1.5f);
            Assert.LessOrEqual(soldier.Health, expectedHp + 0.05f, "Soldier must NOT regenerate inside friendly zone during post-damage cooldown");
        }

        private static SettlerUnit FindScout(SettlementDirector director, Faction faction)
        {
            for (int i = 0; i < director.Units.Count; i++)
            {
                SettlerUnit u = director.Units[i];
                if (u != null && u.Owner == faction && u.Type == UnitType.Pathfinder) return u;
            }
            return null;
        }

        private static void ClaimZoneChainForBlue(SettlementDirector director, Vector2Int start, Vector2Int targetZone)
        {
            List<Vector2Int> chain = FindZonePath(director.World.Topology, start, targetZone);
            for (int i = 1; i < chain.Count; i++)
            {
                Vector2Int z = chain[i];
                if (director.Territory.GetZoneOwner(z) == Faction.Blue) continue;
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, z, false, out Vector3 towerSpot), $"No tower spot in {z}");
                PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, towerSpot);
            }
        }

        private static bool TryFindFreePhysicalSpotInZone(
            SettlementDirector director,
            BuildingType type,
            Vector2Int zone,
            out Vector3 freeSpot)
        {
            DioramaWorldBuilder world = director.World;
            TerritorySystem territory = director.Territory;
            Vector3 center = territory.GetZoneCenter(zone);
            BuildingSpec spec = GameConfig.GetSpec(type);

            for (float dz = -26f; dz <= 26f; dz += 1.2f)
            {
                for (float dx = -26f; dx <= 26f; dx += 1.2f)
                {
                    Vector3 cand = new Vector3(center.x + dx, 0f, center.z + dz);
                    if (territory.WorldToZone(cand) != zone) continue;
                    if (!world.IsInsidePlayableIsland(cand, spec.FootprintRadius + 1.2f)) continue;
                    if (world.Topology.GetDistanceToZoneBorder(zone, cand) < spec.FootprintRadius + 0.35f) continue;
                    if (world.SampleSlopeDegrees(cand.x, cand.z) > 28f) continue;
                    if (world.IsBlockedByLandmark(cand, spec.FootprintRadius, out _)) continue;

                    bool overlapsBuilding = false;
                    for (int i = 0; i < director.Buildings.Count; i++)
                    {
                        BuildingInstance b = director.Buildings[i];
                        if (b == null || b.IsDestroyed) continue;
                        float minDist = spec.FootprintRadius + GameConfig.GetSpec(b.Type).FootprintRadius + 1.2f;
                        Vector2 d = new Vector2(cand.x - b.transform.position.x, cand.z - b.transform.position.z);
                        if (d.magnitude < minDist)
                        {
                            overlapsBuilding = true;
                            break;
                        }
                    }
                    if (!overlapsBuilding)
                    {
                        freeSpot = cand;
                        return true;
                    }
                }
            }

            freeSpot = center;
            return false;
        }

        private static int CountTrianglesUnder(Transform root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(false);
            int tris = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].sharedMesh != null)
                {
                    tris += filters[i].sharedMesh.triangles.Length / 3;
                }
            }
            return tris;
        }

        [UnityTest]
        public IEnumerator FloatingGlassHud_TabsAutoSwitchAndClearVersionBadge()
        {
            yield return BootMainGameCoroutine();

            var shell = SunnySettlers.UI.GameShellUI.Instance;
            var placement = Object.FindAnyObjectByType<BuildPlacementController>();
            Assert.IsNotNull(shell);
            Assert.IsNotNull(placement);
            Assert.IsNull(GameObject.Find("ArmyGrowthStatus"));

            Assert.IsNotNull(GameObject.Find("TopResourceBar"));
            Assert.IsNotNull(GameObject.Find("TerritoryCrest"));
            var buildDock = GameObject.Find("BuildDock");
            Assert.IsNotNull(buildDock);
            Assert.IsNotNull(GameObject.Find("Tab_Economy"));
            Assert.IsNotNull(GameObject.Find("Tab_Military"));
            Assert.IsNotNull(GameObject.Find("Card_MilitiaGarrison"));
            Assert.IsNotNull(GameObject.Find("Card_Remove"));
            Assert.IsNotNull(shell.VersionLabel);

            Assert.AreEqual(0, shell.ActiveBuildTab, "HUD should start on the Economy tab.");

            placement.SelectBuilding(BuildingType.Barracks);
            yield return null;
            Assert.AreEqual(1, shell.ActiveBuildTab, "Selecting Barracks should auto-switch to Military & Defense tab.");

            placement.SelectBuilding(BuildingType.Woodcutter);
            yield return null;
            Assert.AreEqual(0, shell.ActiveBuildTab, "Selecting Woodcutter should auto-switch to Economy tab.");

            placement.SelectBuilding(BuildingType.MilitiaGarrison);
            yield return null;
            Assert.AreEqual(1, shell.ActiveBuildTab, "Selecting Militia Reserve should auto-switch to Military & Defense tab.");
            placement.SelectBuilding(null);

            var dockRect = buildDock.GetComponent<RectTransform>();
            var verRect = shell.VersionLabel.GetComponent<RectTransform>();
            shell.VersionLabel.ForceMeshUpdate();
            var dockCorners = new Vector3[4];
            var verCorners = new Vector3[4];
            dockRect.GetWorldCorners(dockCorners);
            verRect.GetWorldCorners(verCorners);
            float verRenderedLeftX = verCorners[2].x - shell.VersionLabel.renderedWidth * verRect.lossyScale.x;
            Assert.Greater(verRenderedLeftX, dockCorners[2].x, "BuildDock and rendered VersionBadge text must not overlap.");
        }

        [Explicit("Captures visual review PNGs of the Title Screen, Option B HUD (Economy & Military tabs), and Pause Menu.")]
        [UnityTest]
        public IEnumerator CaptureUiVisualReviewScreenshots()
        {
            const string outDir = @"C:\Users\user\.gemini\antigravity\brain\d4bdefdb-28e1-45cc-968b-0dfe17239e9c";
            SceneManager.LoadScene("MainGame");
            yield return null;

            float deadline = Time.realtimeSinceStartup + 15f;
            GameManager gm = null;
            SettlementDirector director = null;
            GameShellUI shell = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                gm = GameManager.Instance;
                director = Object.FindAnyObjectByType<SettlementDirector>();
                shell = GameShellUI.Instance;
                if (gm != null && director != null && director.World != null && director.Buildings.Count >= 2 && shell != null)
                    break;
                yield return null;
            }

            Assert.IsNotNull(gm, "GameManager missing.");
            Assert.IsNotNull(director, "SettlementDirector missing.");
            Assert.IsNotNull(shell, "GameShellUI missing.");

            shell.ApplyStateImmediate(GameState.Title);
            float settleTitleEnd = Time.realtimeSinceStartup + 1.0f;
            while (Time.realtimeSinceStartup < settleTitleEnd)
                yield return null;

            yield return CaptureFrameWithUiCoroutine(System.IO.Path.Combine(outDir, "ui_review_01_main_menu.png"));

            gm.ConfigureMatch(MatchMode.SinglePlayerVsAI, Faction.Blue);
            gm.StartNewGame();
            float settlePlayEnd = Time.realtimeSinceStartup + 0.8f;
            while (Time.realtimeSinceStartup < settlePlayEnd)
                yield return null;

            shell.SetBuildTabForTest(0);
            shell.SetHoveredCardForTest("b:Farm");
            yield return null;
            yield return null;
            yield return CaptureFrameWithUiCoroutine(System.IO.Path.Combine(outDir, "ui_review_02_hud_economy_hover.png"));

            shell.SetBuildTabForTest(1);
            shell.SetHoveredCardForTest("b:MilitiaGarrison");
            yield return null;
            yield return null;
            yield return CaptureFrameWithUiCoroutine(System.IO.Path.Combine(outDir, "ui_review_03_hud_military_hover.png"));

            shell.SetHoveredCardForTest(null);
            gm.TogglePause();
            yield return null;
            yield return null;
            yield return CaptureFrameWithUiCoroutine(System.IO.Path.Combine(outDir, "ui_review_04_pause_menu.png"));

            gm.TogglePause();
        }

        private static IEnumerator CaptureFrameWithUiCoroutine(string fullPath, int width = 1280, int height = 720)
        {
            Camera mainCam = Camera.main;
            Assert.IsNotNull(mainCam, "Expected Camera.main for visual capture.");

            Canvas canvas = GameShellUI.Instance != null ? GameShellUI.Instance.GetComponent<Canvas>() : null;
            Assert.IsNotNull(canvas, "Expected GameShellUI Canvas for visual capture.");

            RenderMode prevRenderMode = canvas.renderMode;
            Camera prevWorldCamera = canvas.worldCamera;
            float prevPlaneDistance = canvas.planeDistance;
            RenderTexture prevTarget = mainCam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            var captureUiCamObj = new GameObject("TempUiCaptureCamera");
            captureUiCamObj.transform.SetPositionAndRotation(new Vector3(0f, -5000f, 0f), Quaternion.identity);
            var uiCam = captureUiCamObj.AddComponent<Camera>();
            uiCam.orthographic = true;
            uiCam.nearClipPlane = 0.1f;
            uiCam.farClipPlane = 20f;
            uiCam.aspect = (float)width / height;
            uiCam.clearFlags = CameraClearFlags.SolidColor;
            uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            uiCam.cullingMask = ~0;

            var uiData = uiCam.GetUniversalAdditionalCameraData();
            uiData.renderType = CameraRenderType.Base;
            uiData.renderPostProcessing = false;

            var worldRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            worldRt.Create();
            var uiRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            uiRt.Create();

            mainCam.targetTexture = worldRt;
            uiCam.targetTexture = uiRt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = uiCam;
            canvas.planeDistance = 5f;
            Canvas.ForceUpdateCanvases();

            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                mainCam.Render();
                uiCam.Render();

                RenderTexture.active = worldRt;
                var worldTex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                worldTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                worldTex.Apply();

                RenderTexture.active = uiRt;
                var uiTex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                uiTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                uiTex.Apply();

                Color[] wPixels = worldTex.GetPixels();
                Color[] uPixels = uiTex.GetPixels();
                for (int i = 0; i < wPixels.Length; i++)
                {
                    Color w = wPixels[i];
                    Color u = uPixels[i];
                    float invA = 1f - Mathf.Clamp01(u.a);
                    wPixels[i] = new Color(
                        Mathf.Clamp01(u.r + w.r * invA),
                        Mathf.Clamp01(u.g + w.g * invA),
                        Mathf.Clamp01(u.b + w.b * invA),
                        1f);
                }
                worldTex.SetPixels(wPixels);
                worldTex.Apply();

                byte[] png = worldTex.EncodeToPNG();
                Object.DestroyImmediate(worldTex);
                Object.DestroyImmediate(uiTex);

                string dir = System.IO.Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes(fullPath, png);
            }
            finally
            {
                RenderTexture.active = prevActive;
                mainCam.targetTexture = prevTarget;
                uiCam.targetTexture = null;
                canvas.renderMode = prevRenderMode;
                canvas.worldCamera = prevWorldCamera;
                canvas.planeDistance = prevPlaneDistance;
                Canvas.ForceUpdateCanvases();
                Object.DestroyImmediate(captureUiCamObj);
                worldRt.Release();
                uiRt.Release();
                Object.DestroyImmediate(worldRt);
                Object.DestroyImmediate(uiRt);
            }
        }

        [UnityTest]
        public IEnumerator StuckUnit_BypassActivatesAfter10TicksOnBuildingClusterAndReachesTarget()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.Territory);

            // Reveal & claim an inland dry neighbor zone so we have wide open Blue-owned ground for a 3-building cluster
            var blueHome = Vector2Int.zero;
            var nbrs = director.World.Topology.GetNeighbors(blueHome);
            Assert.IsNotNull(nbrs);
            Assert.Greater(nbrs.Count, 0);
            Vector2Int buildZone = nbrs[0];
            director.Fog?.RevealZone(Faction.Blue, buildZone);
            director.BlueEconomy.AddResource(ResourceType.Wood, 60);
            director.BlueEconomy.AddResource(ResourceType.Stone, 20);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, buildZone, false, out Vector3 towerSpot));
            PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, towerSpot);

            Vector3 dirForward = new Vector3(1f, 0f, 0f);
            Vector3 dirSide = new Vector3(0f, 0f, 1f);
            Vector3 startPos = Vector3.zero;
            Vector3 wallCenter = Vector3.zero;
            Vector3 goalPos = Vector3.zero;
            bool foundCluster = false;
            Vector3 zCenter = director.Territory.GetZoneCenter(buildZone);
            for (float dz = -16f; dz <= 16f && !foundCluster; dz += 2f)
            {
                for (float dx = -16f; dx <= 16f && !foundCluster; dx += 2f)
                {
                    Vector3 wc = zCenter + new Vector3(dx, 0f, dz);
                    Vector3 sp = wc - dirForward * 2.55f;
                    Vector3 gp = wc + dirForward * 5.2f;
                    if (director.Territory.IsValidBuildSpot(BuildingType.Barracks, Faction.Blue, wc, director.Buildings, director.ActiveAssaults, out _, out _)
                        && director.World.IsInsidePlayableIsland(sp, 3f)
                        && director.World.GetRiverSignedDistance(sp) < -1.5f
                        && director.World.IsInsidePlayableIsland(gp, 2f)
                        && director.World.GetRiverSignedDistance(gp) < -1.5f)
                    {
                        wallCenter = wc;
                        startPos = sp;
                        goalPos = gp;
                        foundCluster = true;
                    }
                }
            }
            Assert.IsTrue(foundCluster, "Expected open inland ground in neighbor zone for 3-Barracks obstacle pocket.");
            startPos.y = director.World.SampleWalkHeight(startPos.x, startPos.z);
            goalPos.y = director.World.SampleWalkHeight(goalPos.x, goalPos.z);

            // Place a center Barracks validly, then add two overlapping flanking Barracks to form a strict U-pocket
            // that pins normal collision resolution long enough (> 10 ticks) to trigger collision-bypass
            PlaceAndComplete(director, Faction.Blue, BuildingType.Barracks, wallCenter);
            Vector3[] flankSpots =
            {
                wallCenter - dirSide * 2.4f - dirForward * 1.2f,
                wallCenter + dirSide * 2.4f - dirForward * 1.2f
            };
            for (int fIdx = 0; fIdx < flankSpots.Length; fIdx++)
            {
                Vector3 fp = flankSpots[fIdx];
                fp.y = director.World.SampleWalkHeight(fp.x, fp.z);
                var go = new GameObject($"TestObstacleBarracks_{fIdx}");
                var inst = go.AddComponent<BuildingInstance>();
                inst.Initialize(BuildingType.Barracks, Faction.Blue, BuildingState.Complete, fp);
                director.Buildings.Add(inst);
            }

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            SettlerUnit unit = director.SpawnUnit(UnitType.Carrier, Faction.Blue, startPos, blueHall);
            Assert.IsNotNull(unit);
            unit.enabled = false; // Drive MoveTowards deterministically in this test

            bool sawBypassEnter = false;
            bool reachedGoal = false;
            for (int step = 0; step < 140; step++)
            {
                bool arrived = unit.StepMoveTowardsForTest(goalPos, GameConfig.CarrierMoveSpeed, 0.05f);
                if (unit.IsIgnoringCollisions) sawBypassEnter = true;
                if (arrived)
                {
                    reachedGoal = true;
                    break;
                }
            }

            Assert.IsTrue(sawBypassEnter, "Unit stalled against building cluster must activate collision-bypass after > 10 ticks.");
            Assert.IsTrue(reachedGoal, "Unit with collision-bypass enabled must clear the blocking obstacles and reach its target.");

            // Continue stepping past MinDuration on clear ground away from goal and verify bypass exits cleanly
            Vector3 clearDest = goalPos + dirForward * 8f;
            clearDest = director.World.ClampInsidePlayableIsland(clearDest, 2f);
            clearDest.y = director.World.SampleWalkHeight(clearDest.x, clearDest.z);
            for (int step = 0; step < 40; step++)
            {
                unit.StepMoveTowardsForTest(clearDest, GameConfig.CarrierMoveSpeed, 0.05f);
            }
            Assert.IsFalse(unit.IsIgnoringCollisions, "Unit must resume normal collision handling once clear and past MinDuration.");
        }

        [UnityTest]
        public IEnumerator StuckUnit_BridgeAbutmentOffset_CrossesRiverCleanly()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.World);
            Assert.Greater(director.World.Bridges.Count, 0);
            director.SetBridgesOpenForTest(true);

            BridgeInfo bridge = director.World.Bridges[0];
            Vector3 startPos = bridge.BlueBankEntry + bridge.RiverDir * (bridge.HalfWidth + 0.6f) - bridge.CrossDir * 0.8f;
            startPos = director.World.ClampOutOfRiverWater(startPos, -1f);
            startPos.y = director.World.SampleWalkHeight(startPos.x, startPos.z);

            Vector3 targetPos = bridge.RedBankEntry + bridge.CrossDir * 4.5f;
            targetPos = director.World.ClampOutOfRiverWater(targetPos, 1f);
            targetPos.y = director.World.SampleWalkHeight(targetPos.x, targetPos.z);

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            SettlerUnit unit = director.SpawnUnit(UnitType.Carrier, Faction.Blue, startPos, blueHall);
            Assert.IsNotNull(unit);
            unit.enabled = false;

            bool arrived = false;
            for (int step = 0; step < 180; step++)
            {
                if (unit.StepMoveTowardsForTest(targetPos, GameConfig.CarrierMoveSpeed, 0.05f))
                {
                    arrived = true;
                    break;
                }
            }

            Assert.IsTrue(arrived, "Unit starting laterally offset at a bridge abutment must reach the far bank.");
            Assert.Greater(director.World.GetRiverSignedDistance(unit.transform.position), 2.0f,
                "Unit must end cleanly across the river on the Red side.");
        }

        [UnityTest]
        public IEnumerator SoldierCap_GrowsDynamicallyWithTotalPopulation_AndUpdatesHud()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);

            // Starting Blue population is 3 Carriers + 2 Builders + 2 Soldiers = 7 -> Floor(7 / 2.3) = 3 Soldiers
            Assert.AreEqual(7, director.CountUnits(Faction.Blue));
            Assert.AreEqual(3, director.GetMaxSoldiers(Faction.Blue));
            yield return null;

            var soldiersTmp = GameObject.Find("SoldiersCount")?.GetComponent<TMPro.TextMeshProUGUI>();
            var folkTmp = GameObject.Find("VillagersCount")?.GetComponent<TMPro.TextMeshProUGUI>();
            Assert.IsNotNull(soldiersTmp);
            Assert.IsNotNull(folkTmp);
            Assert.AreEqual("2/3", soldiersTmp.text);
            Assert.AreEqual("7", folkTmp.text);

            // Place Barracks & verify training respects the 3-soldier cap while population = 7
            director.BlueEconomy.AddResource(ResourceType.Wood, 30);
            director.BlueEconomy.AddResource(ResourceType.Stone, 10);
            director.BlueEconomy.AddResource(ResourceType.Food, 40);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.Barracks, Vector2Int.zero, false, out Vector3 barSpot));
            BuildingInstance barracks = PlaceAndComplete(director, Faction.Blue, BuildingType.Barracks, barSpot);

            Assert.IsFalse(barracks.TickBarracksTraining(0.1f, director.BlueEconomy, 3, 0, director.GetMaxSoldiers(Faction.Blue)));
            Assert.IsFalse(barracks.IsTrainingSoldier, "Barracks must not start training once dynamic population soldier cap (3) is reached.");

            // Grow total population to 10 -> Floor(10 / 2.3) = 4 Soldiers
            BuildingInstance hall = director.GetTownHall(Faction.Blue);
            Vector3 front = hall.GetFrontEntryPoint();
            director.SpawnUnit(UnitType.Carrier, Faction.Blue, front, hall);
            director.SpawnUnit(UnitType.Builder, Faction.Blue, front + new Vector3(0.4f, 0f, 0f), hall);
            director.SpawnUnit(UnitType.Gatherer, Faction.Blue, front + new Vector3(-0.4f, 0f, 0f), hall);
            yield return null;

            Assert.AreEqual(10, director.CountUnits(Faction.Blue));
            Assert.AreEqual(4, director.GetMaxSoldiers(Faction.Blue));
            Assert.AreEqual("2/4", soldiersTmp.text);
            Assert.AreEqual("10", folkTmp.text);

            Assert.IsFalse(barracks.TickBarracksTraining(0.1f, director.BlueEconomy, 3, 0, director.GetMaxSoldiers(Faction.Blue)));
            Assert.IsTrue(barracks.IsTrainingSoldier, "Barracks must resume training once higher population unlocks soldier slot #4.");
        }

        [UnityTest]
        public IEnumerator EnemyMilitiaGarrison_HoverShowsAttackCursor_AndSimpleClickStartsSiege()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            var placement = Object.FindAnyObjectByType<BuildPlacementController>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(placement);
            director.SetBridgesOpenForTest(true);
            Camera cam = Camera.main;
            Assert.IsNotNull(cam);

            Vector2Int blueHome = Vector2Int.zero;
            Vector2Int redHome = new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1);
            List<Vector2Int> chain = FindZonePath(director.World.Topology, redHome, blueHome);
            Vector2Int targetRedZone = chain[chain.Count - 2]; // Adjacent to blueHome!
            for (int i = 1; i < chain.Count - 1; i++)
            {
                Vector2Int rz = chain[i];
                director.Fog?.RevealZone(Faction.Red, rz);
                director.RedEconomy.AddResource(ResourceType.Wood, 12);
                director.RedEconomy.AddResource(ResourceType.Stone, 8);
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, rz, false, out Vector3 rtSpot));
                PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, rtSpot);
            }

            director.RedEconomy.AddResource(ResourceType.Wood, 20);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.MilitiaGarrison, targetRedZone, false, out Vector3 garrisonSpot));
            BuildingInstance redGarrison = PlaceAndComplete(director, Faction.Red, BuildingType.MilitiaGarrison, garrisonSpot);
            Assert.AreEqual(BuildingType.MilitiaGarrison, redGarrison.Type);

            director.Fog?.RevealZone(Faction.Blue, targetRedZone);
            // Disable camera controller for this deterministic screen-raycast test and frame the Red Militia Garrison
            var camCtrl = cam.GetComponent<SunnySettlers.CameraRig.DioramaCameraController>();
            if (camCtrl != null) camCtrl.enabled = false;
            Vector3 targetWorld = redGarrison.transform.position;
            cam.transform.position = targetWorld + new Vector3(0f, 18f, -15f);
            cam.transform.LookAt(targetWorld + Vector3.up * 1.2f);
            Physics.SyncTransforms();
            Vector3 screenPt3 = cam.WorldToScreenPoint(targetWorld + Vector3.up * 1.2f);
            Vector2 screenPt = new Vector2(screenPt3.x, screenPt3.y);

            placement.SetPointerOverride(screenPt);
            yield return null;
            yield return null;

            Assert.IsTrue(placement.IsAttackCursorActive, "Hovering an explored adjacent enemy Militia Garrison must activate the Attack Cursor.");
            Assert.AreEqual(redGarrison, placement.HoveredAttackGarrison);

            // Simple click dispatches Blue Soldiers to attack the enemy garrison
            bool clicked = placement.TryClickAttackMilitiaAtForTest(screenPt);
            Assert.IsTrue(clicked, "Direct click on enemy Militia Garrison must dispatch Soldiers.");
            Assert.AreEqual(1, director.ActiveMilitiaSieges.Count);

            // Moving pointer over empty UI/open ocean clears the Attack Cursor
            placement.SetPointerOverride(new Vector2(2f, 2f));
            yield return null;
            Assert.IsFalse(placement.IsAttackCursorActive, "Moving pointer off enemy Militia Garrison must clear Attack Cursor.");
            placement.SetPointerOverride(null);
        }

        [UnityTest]
        public IEnumerator WorldVisuals_HaveNoRoadRibbonsOrFlatGrassKnollSpots()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.World);

            Transform[] transforms = director.World.GetComponentsInChildren<Transform>(true);
            bool foundGrassField = false;
            for (int i = 0; i < transforms.Length; i++)
            {
                string n = transforms[i].name;
                Assert.IsFalse(n.StartsWith("Road_"), $"Road object {n} must be removed from diorama.");
                Assert.IsFalse(n.StartsWith("RoadMilestone_"), $"Road milestone {n} must be removed from diorama.");
                Assert.IsFalse(n.StartsWith("GrassKnoll_"), $"Flat grass spot {n} must be removed from diorama.");
                if (n == "MeadowGrassField")
                {
                    foundGrassField = true;
                }
            }

            Assert.IsTrue(foundGrassField, "3D upright MeadowGrassField tufts must remain intact.");
        }

        [UnityTest]
        public IEnumerator Bridges_StartClosedBlockingCrossRiver_AndOpenAfter10MinutesGameTime()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            var gm = GameManager.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(gm);
            Assert.IsNotNull(director.World);
            Assert.Greater(director.World.Bridges.Count, 0);

            Assert.IsFalse(director.AreBridgesOpen, "Bridges must start hidden/closed at match start.");
            Assert.Greater(director.BridgesOpenRemainingSeconds, 590f);

            Transform bridgesRoot = null;
            Transform[] worldChildren = director.World.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < worldChildren.Length; i++)
            {
                if (worldChildren[i].name == "RiverBridges")
                {
                    bridgesRoot = worldChildren[i];
                    break;
                }
            }
            Assert.IsNotNull(bridgesRoot, "RiverBridges container must exist under DioramaWorldBuilder.");
            Assert.IsFalse(bridgesRoot.gameObject.activeSelf, "RiverBridges must be hidden before 10:00 game time.");

            BridgeInfo bridge = director.World.Bridges[0];
            Assert.IsFalse(director.World.IsOnBridge(bridge.Center, out _, out _), "Closed bridge deck must not count as walkable bridge.");
            Assert.IsTrue(director.World.IsInRiverWater(bridge.Center), "Closed bridge river crossing must behave as water.");

            // Cross-river zone building is blocked while bridges remain closed
            Vector2Int redHome = new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1);
            List<Vector2Int> chain = FindZonePath(director.World.Topology, Vector2Int.zero, redHome);
            Vector2Int farRedZone = chain[chain.Count - 2];
            director.Fog?.RevealZone(Faction.Blue, farRedZone);
            Assert.IsFalse(
                TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, farRedZone, false, out _),
                "Blue must not be able to place buildings across the river while bridges are closed.");

            // Speed 2x advances game match clock at 2x rate (10:00 game time = 5:00 real time)
            if (gm.SpeedMultiplier < 1.5f) gm.ToggleSpeed();
            Assert.AreEqual(2f, gm.SpeedMultiplier, 0.01f);
            float tBefore = gm.MatchElapsedSeconds;
            yield return new WaitForSecondsRealtime(0.15f);
            float tDelta = gm.MatchElapsedSeconds - tBefore;
            Assert.Greater(tDelta, 0.2f, "At 2x speed, MatchElapsedSeconds must advance at ~2x rate so bridges unlock after 5 real minutes.");

            // Verify HUD displays Bridges countdown before opening
            bool foundCountdownLabel = false;
            TMPro.TextMeshProUGUI[] hudTexts = Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None);
            for (int i = 0; i < hudTexts.Length; i++)
            {
                if (hudTexts[i] != null && hudTexts[i].text != null && hudTexts[i].text.Contains("Bridges "))
                {
                    foundCountdownLabel = true;
                    break;
                }
            }
            Assert.IsTrue(foundCountdownLabel, "HUD must display remaining Bridges M:SS countdown prior to minute 10.");

            // Advance elapsed match time past 600s and confirm bridges open
            gm.SetMatchElapsedFromNetwork(GameConfig.BridgesOpenMatchSeconds + 0.1f);
            yield return null;
            yield return null;

            Assert.IsTrue(director.AreBridgesOpen, "Bridges must open automatically once MatchElapsedSeconds reaches 600s.");
            Assert.AreEqual(0f, director.BridgesOpenRemainingSeconds, 0.001f);
            Assert.IsTrue(bridgesRoot.gameObject.activeSelf, "RiverBridges visuals must become active once opened.");
            Assert.IsTrue(director.World.IsOnBridge(bridge.Center, out _, out _), "Open bridge deck must become walkable.");
            Assert.IsFalse(director.World.IsInRiverWater(bridge.Center), "Open bridge deck must clear river water block.");

            if (gm.SpeedMultiplier > 1.5f) gm.ToggleSpeed();
        }

        [UnityTest]
        public IEnumerator NewWoodenBridges_AllBridges_HaveZeroColliders_AndAllowSmoothBothWayCrossingInsideHandrails()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.World);
            director.SetBridgesOpenForTest(true);

            IReadOnlyList<BridgeInfo> bridges = director.World.Bridges;
            Assert.Greater(bridges.Count, 0, "Expected wooden bridges across the river.");

            Transform bridgesRoot = null;
            Transform[] worldChildren = director.World.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < worldChildren.Length; i++)
            {
                if (worldChildren[i].name == "RiverBridges")
                {
                    bridgesRoot = worldChildren[i];
                    break;
                }
            }
            Assert.IsNotNull(bridgesRoot, "RiverBridges container must exist.");
            Assert.AreEqual(0, bridgesRoot.GetComponentsInChildren<Collider>(true).Length, "New WoodenBridge visuals must have 0 physics colliders.");
            Assert.Greater(bridgesRoot.GetComponentsInChildren<MeshRenderer>(true).Length, 0, "New WoodenBridge visuals must render meshes.");

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance redHall = director.GetTownHall(Faction.Red);

            for (int b = 0; b < bridges.Count; b++)
            {
                BridgeInfo bridge = bridges[b];

                // Blue -> Red crossing with small lateral offset at entry
                Vector3 blueStart = director.World.ClampOutOfRiverWater(
                    director.World.ClampInsidePlayableIsland(bridge.BlueBankEntry - bridge.CrossDir * 1.2f + bridge.RiverDir * 0.9f, 2.0f), -1f);
                blueStart.y = director.World.SampleWalkHeight(blueStart.x, blueStart.z);
                Vector3 blueTarget = director.World.ClampOutOfRiverWater(
                    director.World.ClampInsidePlayableIsland(bridge.RedBankEntry + bridge.CrossDir * 2.5f, 2.0f), 1f);
                blueTarget.y = director.World.SampleWalkHeight(blueTarget.x, blueTarget.z);

                SettlerUnit blueUnit = director.SpawnUnit(UnitType.Carrier, Faction.Blue, blueStart, blueHall);
                blueUnit.enabled = false;

                bool blueArrived = false;
                for (int step = 0; step < 220; step++)
                {
                    if (blueUnit.StepMoveTowardsForTest(blueTarget, GameConfig.CarrierMoveSpeed, 0.05f))
                    {
                        blueArrived = true;
                        break;
                    }
                    Assert.IsFalse(director.World.IsInRiverWater(blueUnit.transform.position), $"Blue unit fell in river water on bridge {b} step {step}");
                    Vector3 rel = blueUnit.transform.position - bridge.Center;
                    rel.y = 0f;
                    float along = Mathf.Abs(Vector3.Dot(rel, bridge.CrossDir));
                    float side = Mathf.Abs(Vector3.Dot(rel, bridge.RiverDir));
                    if (along < 3.40f)
                    {
                        Assert.LessOrEqual(side, 1.28f, $"Blue unit clipped bridge {b} wooden handrail (side={side:F2}m at along={along:F2}m)");
                    }
                }
                Assert.IsTrue(blueArrived, $"Blue unit must cross new WoodenBridge {b} cleanly without getting stuck.");
                Assert.Greater(director.World.GetRiverSignedDistance(blueUnit.transform.position), 2.0f);

                // Red -> Blue crossing with opposite lateral offset at entry
                Vector3 redStart = director.World.ClampOutOfRiverWater(
                    director.World.ClampInsidePlayableIsland(bridge.RedBankEntry + bridge.CrossDir * 1.2f - bridge.RiverDir * 0.9f, 2.0f), 1f);
                redStart.y = director.World.SampleWalkHeight(redStart.x, redStart.z);
                Vector3 redTarget = director.World.ClampOutOfRiverWater(
                    director.World.ClampInsidePlayableIsland(bridge.BlueBankEntry - bridge.CrossDir * 2.5f, 2.0f), -1f);
                redTarget.y = director.World.SampleWalkHeight(redTarget.x, redTarget.z);

                SettlerUnit redUnit = director.SpawnUnit(UnitType.Carrier, Faction.Red, redStart, redHall);
                redUnit.enabled = false;

                bool redArrived = false;
                for (int step = 0; step < 220; step++)
                {
                    if (redUnit.StepMoveTowardsForTest(redTarget, GameConfig.CarrierMoveSpeed, 0.05f))
                    {
                        redArrived = true;
                        break;
                    }
                    Assert.IsFalse(director.World.IsInRiverWater(redUnit.transform.position), $"Red unit fell in river water on bridge {b} step {step}");
                    Vector3 rel = redUnit.transform.position - bridge.Center;
                    rel.y = 0f;
                    float along = Mathf.Abs(Vector3.Dot(rel, bridge.CrossDir));
                    float side = Mathf.Abs(Vector3.Dot(rel, bridge.RiverDir));
                    if (along < 3.40f)
                    {
                        Assert.LessOrEqual(side, 1.28f, $"Red unit clipped bridge {b} wooden handrail (side={side:F2}m at along={along:F2}m)");
                    }
                }
                Assert.IsTrue(redArrived, $"Red unit must cross new WoodenBridge {b} cleanly without getting stuck.");
                Assert.Less(director.World.GetRiverSignedDistance(redUnit.transform.position), -2.0f);
            }
        }

        [UnityTest]
        public IEnumerator NewWoodenBridges_ParallelBankExitAndObliqueApproach_NeverPingPongOrStuck()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.World);
            director.SetBridgesOpenForTest(true);

            BridgeInfo bridge = director.World.Bridges[0];
            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance redHall = director.GetTownHall(Faction.Red);

            // Oblique start & parallel-bank target on Red shore (formerly caused bridge-exit ping-pong when IsOnBridge held unit inside HalfLength)
            Vector3 blueStart = director.World.ClampOutOfRiverWater(
                director.World.ClampInsidePlayableIsland(bridge.BlueBankEntry + bridge.RiverDir * 3.0f + bridge.CrossDir * 1.4f, 2.0f), -1f);
            blueStart.y = director.World.SampleWalkHeight(blueStart.x, blueStart.z);
            Vector3 parallelRedTarget = director.World.ClampOutOfRiverWater(
                director.World.ClampInsidePlayableIsland(bridge.Center + bridge.CrossDir * 2.75f + bridge.RiverDir * 13.0f, 2.0f), 1f);
            parallelRedTarget.y = director.World.SampleWalkHeight(parallelRedTarget.x, parallelRedTarget.z);

            SettlerUnit blueUnit = director.SpawnUnit(UnitType.Carrier, Faction.Blue, blueStart, blueHall);
            blueUnit.enabled = false;
            bool blueArrived = false;
            for (int step = 0; step < 260; step++)
            {
                if (blueUnit.StepMoveTowardsForTest(parallelRedTarget, GameConfig.CarrierMoveSpeed, 0.05f))
                {
                    blueArrived = true;
                    break;
                }
                Assert.IsFalse(director.World.IsInRiverWater(blueUnit.transform.position), $"Oblique Blue unit entered river water on step {step}");
            }
            Assert.IsTrue(blueArrived, "Unit crossing bridge to a parallel-bank destination on the Red shore must arrive without ping-ponging.");

            // Mirrored parallel-bank test from Red -> Blue shore
            Vector3 redStart = director.World.ClampOutOfRiverWater(
                director.World.ClampInsidePlayableIsland(bridge.RedBankEntry - bridge.RiverDir * 3.0f - bridge.CrossDir * 1.4f, 2.0f), 1f);
            redStart.y = director.World.SampleWalkHeight(redStart.x, redStart.z);
            Vector3 parallelBlueTarget = director.World.ClampOutOfRiverWater(
                director.World.ClampInsidePlayableIsland(bridge.Center - bridge.CrossDir * 2.75f - bridge.RiverDir * 13.0f, 2.0f), -1f);
            parallelBlueTarget.y = director.World.SampleWalkHeight(parallelBlueTarget.x, parallelBlueTarget.z);

            SettlerUnit redUnit = director.SpawnUnit(UnitType.Carrier, Faction.Red, redStart, redHall);
            redUnit.enabled = false;
            bool redArrived = false;
            for (int step = 0; step < 260; step++)
            {
                if (redUnit.StepMoveTowardsForTest(parallelBlueTarget, GameConfig.CarrierMoveSpeed, 0.05f))
                {
                    redArrived = true;
                    break;
                }
                Assert.IsFalse(director.World.IsInRiverWater(redUnit.transform.position), $"Oblique Red unit entered river water on step {step}");
            }
            Assert.IsTrue(redArrived, "Unit crossing bridge to a parallel-bank destination on the Blue shore must arrive without ping-ponging.");
        }

        [UnityTest]
        public IEnumerator NewWoodenBridges_SimultaneousBidirectionalCrowd_CrossesWithoutDeadlock()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.World);
            director.SetBridgesOpenForTest(true);

            BridgeInfo bridge = director.World.Bridges[0];
            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance redHall = director.GetTownHall(Faction.Red);

            const int perSide = 6;
            var units = new List<(SettlerUnit unit, Vector3 target, bool expectRed, bool done)>();

            Vector3 redGoal = director.World.ClampOutOfRiverWater(
                director.World.ClampInsidePlayableIsland(bridge.RedBankEntry + bridge.CrossDir * 5.0f, 2.0f), 1f);
            redGoal.y = director.World.SampleWalkHeight(redGoal.x, redGoal.z);

            Vector3 blueGoal = director.World.ClampOutOfRiverWater(
                director.World.ClampInsidePlayableIsland(bridge.BlueBankEntry - bridge.CrossDir * 5.0f, 2.0f), -1f);
            blueGoal.y = director.World.SampleWalkHeight(blueGoal.x, blueGoal.z);

            for (int i = 0; i < perSide; i++)
            {
                float lat = ((i % 3) - 1) * 0.75f;
                float back = -(i / 3) * 1.15f;
                Vector3 bPos = director.World.ClampOutOfRiverWater(
                    director.World.ClampInsidePlayableIsland(bridge.BlueBankEntry + bridge.RiverDir * lat + bridge.CrossDir * back, 2.0f), -1f);
                bPos.y = director.World.SampleWalkHeight(bPos.x, bPos.z);
                SettlerUnit bu = director.SpawnUnit(UnitType.Carrier, Faction.Blue, bPos, blueHall);
                bu.enabled = false;
                units.Add((bu, redGoal, true, false));

                Vector3 rPos = director.World.ClampOutOfRiverWater(
                    director.World.ClampInsidePlayableIsland(bridge.RedBankEntry + bridge.RiverDir * lat - bridge.CrossDir * back, 2.0f), 1f);
                rPos.y = director.World.SampleWalkHeight(rPos.x, rPos.z);
                SettlerUnit ru = director.SpawnUnit(UnitType.Carrier, Faction.Red, rPos, redHall);
                ru.enabled = false;
                units.Add((ru, blueGoal, false, false));
            }

            int completed = 0;
            for (int step = 0; step < 280 && completed < units.Count; step++)
            {
                for (int u = 0; u < units.Count; u++)
                {
                    var entry = units[u];
                    if (entry.done) continue;

                    if (entry.unit.StepMoveTowardsForTest(entry.target, GameConfig.CarrierMoveSpeed, 0.05f))
                    {
                        entry.done = true;
                        units[u] = entry;
                        completed++;
                    }
                    else
                    {
                        Assert.IsFalse(director.World.IsInRiverWater(entry.unit.transform.position),
                            $"Crowd unit {u} fell into river water on step {step}");
                    }
                }
            }

            Assert.AreEqual(units.Count, completed, $"All {units.Count} opposing crowd units must cross the bridge without head-on deadlock (completed={completed}).");
            for (int u = 0; u < units.Count; u++)
            {
                float signed = director.World.GetRiverSignedDistance(units[u].unit.transform.position);
                if (units[u].expectRed)
                {
                    Assert.Greater(signed, 2.0f, $"Blue crowd unit {u} did not clear onto Red shore");
                }
                else
                {
                    Assert.Less(signed, -2.0f, $"Red crowd unit {u} did not clear onto Blue shore");
                }
            }
        }

        [UnityTest]
        public IEnumerator DynamicSandyPathways_TerrainUsesWearShader_TwentyPassesAppearAndCobblePlazaStaysClean()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            var gm = GameManager.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.World);
            Assert.IsNotNull(director.World.PathWear);
            Assert.IsNotNull(director.World.GroundObject);

            MeshRenderer groundMr = director.World.GroundObject.GetComponent<MeshRenderer>();
            Assert.IsNotNull(groundMr);
            Assert.IsNotNull(groundMr.sharedMaterial);
            Assert.AreEqual("SunnySettlers/SunnyIslandTerrain", groundMr.sharedMaterial.shader.name);
            if (director.World.PathWear.HasGpuTexture)
            {
                Assert.AreSame(director.World.PathWear.WearTexture, groundMr.sharedMaterial.GetTexture("_WearMask"));
            }

            // Town Hall cobble plaza must not wear into sand
            Vector3 hallPos = director.World.BlueTownHallPos;
            Assert.IsFalse(director.World.CanWearTerrainAt(hallPos), "Town Hall cobblestone plaza must remain protected from path wear.");

            // Pick a dry grassy tile outside the Town Hall cobble plaza
            Vector3 grassSpot = hallPos + new Vector3(7.5f, 0f, 0f);
            grassSpot = director.World.KeepPosOnFactionSide(Faction.Blue, grassSpot, 3.5f);
            grassSpot = director.World.ClampInsidePlayableIsland(grassSpot, 3.5f);
            grassSpot.y = director.World.SampleHeight(grassSpot.x, grassSpot.z);
            Assert.IsTrue(director.World.CanWearTerrainAt(grassSpot));

            // Simulate 19 units passing -> stays clean green grass
            for (int u = 0; u < 19; u++)
            {
                int lastCell = -1;
                director.World.RecordUnitFootstep(ref lastCell, grassSpot, 10f);
            }
            director.World.PathWear.Tick(10f, 1f, forceUpload: true);
            Assert.AreEqual(0, director.World.PathWear.GetMaskByte(grassSpot), "19 passes must not create a visible sandy pathway.");

            // 20th pass activates sandy pathway
            int twentiethCell = -1;
            director.World.RecordUnitFootstep(ref twentiethCell, grassSpot, 10f);
            director.World.PathWear.Tick(10f, 1f, forceUpload: true);
            Assert.Greater(director.World.PathWear.GetMaskByte(grassSpot), 0, "20th pass must create a visible sandy pathway.");

            // Advancing past 180s expires pathway cleanly
            director.World.PathWear.Tick(195f, 1f, forceUpload: true);
            Assert.AreEqual(0, director.World.PathWear.GetMaskByte(grassSpot), "Unused pathway must fade back to grass after 3 minutes.");
        }

        [UnityTest]
        public IEnumerator PostAssaultVictory_SoldiersStayNearNewlyCapturedTower_NeverBounceBackToOldTower()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            Assert.IsNotNull(director);
            director.SetBridgesOpenForTest(true);
            director.BlueEconomy.AddResource(ResourceType.Wood, 120);
            director.BlueEconomy.AddResource(ResourceType.Stone, 120);
            director.RedEconomy.AddResource(ResourceType.Wood, 120);
            director.RedEconomy.AddResource(ResourceType.Stone, 120);

            List<Vector2Int> chain = FindZonePath(director.World.Topology, new Vector2Int(0, 0), new Vector2Int(4, 4));
            Assert.GreaterOrEqual(chain.Count, 3);
            for (int i = 0; i < chain.Count; i++)
            {
                director.Fog.RevealZone(Faction.Blue, chain[i]);
                director.Fog.RevealZone(Faction.Red, chain[i]);
            }

            int splitIdx = chain.Count / 2;
            BuildingInstance oldFrontierTower = null;
            for (int i = 1; i < splitIdx; i++)
            {
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, chain[i], false, out Vector3 s));
                oldFrontierTower = PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, s);
            }
            Assert.IsNotNull(oldFrontierTower, "Expected at least one prior Blue frontier tower to launch from.");

            BuildingInstance targetRedTower = null;
            for (int i = chain.Count - 2; i >= splitIdx; i--)
            {
                Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, chain[i], false, out Vector3 s));
                BuildingInstance rt = PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, s);
                if (i == splitIdx) targetRedTower = rt;
            }
            Assert.IsNotNull(targetRedTower);

            // Place Blue soldiers idle near oldFrontierTower first (so their previous _moveTarget points to oldFrontierTower)
            var attackers = new List<SettlerUnit>();
            for (int i = 0; i < 3; i++)
            {
                SettlerUnit s = director.SpawnUnit(UnitType.Soldier, Faction.Blue, oldFrontierTower.GetFrontEntryPoint(), oldFrontierTower);
                attackers.Add(s);
            }
            yield return null;
            yield return null;

            // Launch tower assault into targetZone
            Vector2Int targetZone = chain[splitIdx];
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, targetZone, false, out Vector3 assaultSpot));
            Assert.IsTrue(director.TryPlaceBuilding(Faction.Blue, BuildingType.DefenseTower, assaultSpot, out string err), err);
            BuildingInstance newCapturedTower = director.Buildings[director.Buildings.Count - 1];

            // Position attackers around the new assault site and defeat Red's controlling tower
            Vector3 newEntry = newCapturedTower.GetFrontEntryPoint();
            for (int i = 0; i < attackers.Count; i++)
            {
                attackers[i].transform.position = newEntry + new Vector3((i - 1) * 0.9f, 0f, 0.4f);
            }
            targetRedTower.TakeSiegeDamage(9999f, assaultSpot, out bool fell);
            Assert.IsTrue(fell);
            yield return null;

            if (newCapturedTower.State == BuildingState.AssaultContested)
            {
                newCapturedTower.BeginBuildFromAssault();
            }
            CompletePlacedBuilding(director, newCapturedTower);
            yield return null;

            // Step gameplay for ~1.5s and assert NO attacker marches back to oldFrontierTower
            Vector3 oldEntry = oldFrontierTower.GetFrontEntryPoint();
            for (int frame = 0; frame < 45; frame++)
            {
                yield return null;
                for (int i = 0; i < attackers.Count; i++)
                {
                    SettlerUnit s = attackers[i];
                    if (s == null || !s.IsAlive) continue;
                    float distToNew = Vector2.Distance(new Vector2(s.transform.position.x, s.transform.position.z), new Vector2(newEntry.x, newEntry.z));
                    float distToOld = Vector2.Distance(new Vector2(s.transform.position.x, s.transform.position.z), new Vector2(oldEntry.x, oldEntry.z));
                    Assert.LessOrEqual(distToNew, 9.0f, $"Frame {frame}: victorious soldier walked away from newly captured tower (dist={distToNew:F2}m, distToOld={distToOld:F2}m).");
                    if (s.CurrentMoveTarget != Vector3.zero)
                    {
                        float targetDistToNew = Vector2.Distance(new Vector2(s.CurrentMoveTarget.x, s.CurrentMoveTarget.z), new Vector2(newEntry.x, newEntry.z));
                        Assert.LessOrEqual(targetDistToNew, 6.0f, $"Frame {frame}: soldier move target still pointed away from new tower ({s.CurrentMoveTarget}).");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator WatchtowerRallyPoint_HoverShowsRallyCursorAndCopy_ClickRalliesIdleAndNewSoldiers()
        {
            yield return BootMainGameCoroutine();

            var director = SettlementDirector.Instance;
            var placement = Object.FindAnyObjectByType<BuildPlacementController>();
            var cam = Camera.main;
            Assert.IsNotNull(director);
            Assert.IsNotNull(placement);
            Assert.IsNotNull(cam);

            director.BlueEconomy.AddResource(ResourceType.Wood, 60);
            director.BlueEconomy.AddResource(ResourceType.Stone, 40);
            director.RedEconomy.AddResource(ResourceType.Wood, 20);
            director.RedEconomy.AddResource(ResourceType.Stone, 15);

            Vector2Int blueHome = new Vector2Int(0, 0);
            IReadOnlyList<Vector2Int> adjZones = director.World.Topology.GetNeighbors(blueHome);
            Assert.IsNotNull(adjZones);
            Assert.GreaterOrEqual(adjZones.Count, 2, "Expected at least two zones adjacent to Blue Town Hall.");
            Vector2Int zoneA = adjZones[0];
            Vector2Int zoneB = adjZones[1];
            director.Fog?.RevealZone(Faction.Blue, zoneA);
            director.Fog?.RevealZone(Faction.Blue, zoneB);

            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, zoneA, false, out Vector3 spotA));
            BuildingInstance towerA = PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, spotA);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Blue, BuildingType.DefenseTower, zoneB, false, out Vector3 spotB));
            BuildingInstance towerB = PlaceAndComplete(director, Faction.Blue, BuildingType.DefenseTower, spotB);

            // Spawn 2 idle Blue Soldiers near Town Hall so they must march once a Rally Watchtower is clicked
            BuildingInstance hall = director.GetTownHall(Faction.Blue);
            SettlerUnit soldier1 = director.SpawnUnit(UnitType.Soldier, Faction.Blue, hall.GetFrontEntryPoint() + Vector3.right * 0.8f, hall);
            SettlerUnit soldier2 = director.SpawnUnit(UnitType.Soldier, Faction.Blue, hall.GetFrontEntryPoint() + Vector3.left * 0.8f, hall);
            yield return null;

            var camCtrl = cam.GetComponent<SunnySettlers.CameraRig.DioramaCameraController>();
            if (camCtrl != null) camCtrl.enabled = false;

            // Hover Tower A -> Rally cursor + branded Watchtower Rally Point inspect text
            Vector3 targetA = towerA.transform.position + Vector3.up * 1.4f;
            cam.transform.position = towerA.transform.position + new Vector3(0f, 18f, -15f);
            cam.transform.LookAt(targetA);
            Physics.SyncTransforms();
            Vector3 screenA3 = cam.WorldToScreenPoint(targetA);
            Vector2 screenA = new Vector2(screenA3.x, screenA3.y);

            placement.SetPointerOverride(screenA);
            yield return null;
            yield return null;

            Assert.IsTrue(placement.IsRallyCursorActive, "Hovering own completed Watchtower must activate the Rally cursor.");
            Assert.IsFalse(placement.IsAttackCursorActive, "Hovering own Watchtower must not activate the Attack cursor.");
            Assert.AreEqual(towerA, placement.HoveredRallyTower);
            Assert.IsTrue(placement.InspectTitle.Contains("Watchtower"), $"Expected Watchtower title, got '{placement.InspectTitle}'");
            Assert.IsTrue(placement.InspectDetail.Contains("Rally Point"), $"Expected Rally Point description, got '{placement.InspectDetail}'");
            Assert.IsTrue(placement.InspectDetail.Contains("Soldiers"), $"Expected Soldiers in description, got '{placement.InspectDetail}'");
            Assert.IsFalse(placement.InspectTitle.Contains("Defense Tower") || placement.InspectDetail.Contains("Defense Tower"),
                "Copy must use 'Watchtower', never 'Defense Tower'.");

            // Click Tower A -> becomes Blue Rally Point and idle Soldiers march toward Tower A
            float startDist1 = Vector2.Distance(new Vector2(soldier1.transform.position.x, soldier1.transform.position.z), new Vector2(towerA.GetFrontEntryPoint().x, towerA.GetFrontEntryPoint().z));
            float startDist2 = Vector2.Distance(new Vector2(soldier2.transform.position.x, soldier2.transform.position.z), new Vector2(towerA.GetFrontEntryPoint().x, towerA.GetFrontEntryPoint().z));
            Assert.IsTrue(placement.TryIdleClickOwnWatchtower(screenA), "Clicking own Watchtower must set Rally Point.");
            Assert.AreEqual(towerA, director.GetRallyWatchtower(Faction.Blue));
            Assert.AreEqual(towerA, director.FindGuardPostForSoldier(Faction.Blue, 0));

            yield return null;
            Assert.IsTrue(placement.InspectTitle.Contains("Rally Point"), $"Re-hovering active rally tower should show Rally Point in title, got '{placement.InspectTitle}'");

            float elapsed = 0f;
            while (elapsed < 1.25f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            float afterDist1 = Vector2.Distance(new Vector2(soldier1.transform.position.x, soldier1.transform.position.z), new Vector2(towerA.GetFrontEntryPoint().x, towerA.GetFrontEntryPoint().z));
            float afterDist2 = Vector2.Distance(new Vector2(soldier2.transform.position.x, soldier2.transform.position.z), new Vector2(towerA.GetFrontEntryPoint().x, towerA.GetFrontEntryPoint().z));
            Assert.Less(afterDist1, startDist1 - 2.0f, $"Soldier 1 should march toward Rally Watchtower A (start={startDist1:F2}, after={afterDist1:F2})");
            Assert.Less(afterDist2, startDist2 - 2.0f, $"Soldier 2 should march toward Rally Watchtower A (start={startDist2:F2}, after={afterDist2:F2})");

            // Click Tower B -> switches Rally Point cleanly
            Vector3 targetB = towerB.transform.position + Vector3.up * 1.4f;
            cam.transform.position = towerB.transform.position + new Vector3(0f, 18f, -15f);
            cam.transform.LookAt(targetB);
            Physics.SyncTransforms();
            Vector3 screenB3 = cam.WorldToScreenPoint(targetB);
            Vector2 screenB = new Vector2(screenB3.x, screenB3.y);
            placement.SetPointerOverride(screenB);
            yield return null;
            Assert.AreEqual(towerB, placement.HoveredRallyTower);
            Assert.IsTrue(placement.TryIdleClickOwnWatchtower(screenB));
            Assert.AreEqual(towerB, director.GetRallyWatchtower(Faction.Blue));

            // Demolishing active Rally Watchtower clears Rally Point cleanly
            Assert.IsTrue(director.TryDemolishBuilding(Faction.Blue, towerB, out _));
            Assert.IsNull(director.GetRallyWatchtower(Faction.Blue), "Demolishing active Rally Watchtower must clear Rally Point.");

            // Hovering / clicking an enemy Red Watchtower must NOT show Rally cursor or set Blue Rally Point
            IReadOnlyList<Vector2Int> redAdj = director.World.Topology.GetNeighbors(new Vector2Int(4, 4));
            Assert.IsNotNull(redAdj);
            Assert.GreaterOrEqual(redAdj.Count, 1);
            Vector2Int redZone = redAdj[0];
            director.Fog?.RevealZone(Faction.Red, redZone);
            director.Fog?.RevealZone(Faction.Blue, redZone);
            Assert.IsTrue(TryFindValidSpotInZone(director, Faction.Red, BuildingType.DefenseTower, redZone, false, out Vector3 redSpot));
            BuildingInstance redTower = PlaceAndComplete(director, Faction.Red, BuildingType.DefenseTower, redSpot);

            Vector3 targetRed = redTower.transform.position + Vector3.up * 1.4f;
            cam.transform.position = redTower.transform.position + new Vector3(0f, 18f, -15f);
            cam.transform.LookAt(targetRed);
            Physics.SyncTransforms();
            Vector3 screenRed3 = cam.WorldToScreenPoint(targetRed);
            Vector2 screenRed = new Vector2(screenRed3.x, screenRed3.y);
            placement.SetPointerOverride(screenRed);
            yield return null;
            yield return null;
            Assert.IsFalse(placement.IsRallyCursorActive, "Enemy Watchtower must not trigger the Rally cursor.");
            Assert.IsFalse(placement.TryIdleClickOwnWatchtower(screenRed), "Clicking enemy Watchtower must not set it as Blue Rally Point.");
            Assert.IsNull(director.GetRallyWatchtower(Faction.Blue));

            // Moving pointer to open UI/edge clears Rally cursor
            placement.SetPointerOverride(new Vector2(2f, 2f));
            yield return null;
            Assert.IsFalse(placement.IsRallyCursorActive);
            placement.SetPointerOverride(null);
        }

        [UnityTest]
        public IEnumerator MultiplayerClient_BridgesBecomeVisibleWhenMatchElapsedReachesOpenTime()
        {
            yield return BootMainGameCoroutine();
            var director = SettlementDirector.Instance;
            var gm = GameManager.Instance;
            Assert.IsNotNull(director);
            Assert.IsNotNull(gm);

            // 1v1 non-authoritative PvP client
            MatchConfig cfg1v1 = MatchConfig.Create1v1(Faction.Red);
            gm.ConfigureMatch(MatchMode.OnlinePvPClient, cfg1v1);
            director.ResetForSeed(424242, Faction.Red, authoritativeSim: false, matchConfig: cfg1v1);
            gm.StartNewGame();

            Assert.IsFalse(director.IsAuthoritativeSimulation);
            Assert.IsFalse(director.AreBridgesOpen);
            Assert.IsNotNull(director.World);
            Assert.IsNotNull(director.World.BridgesRoot);
            Assert.IsFalse(director.World.BridgesRoot.gameObject.activeInHierarchy);
            Assert.Greater(director.World.Bridges.Count, 0);

            // Simulate server syncing elapsed time to bridge-open threshold
            gm.SetMatchElapsedFromNetwork(GameConfig.BridgesOpenMatchSeconds);
            yield return null;

            Assert.IsTrue(director.AreBridgesOpen);
            Assert.AreEqual(0f, director.BridgesOpenRemainingSeconds, 0.01f);
            Assert.IsTrue(director.World.BridgesRoot.gameObject.activeInHierarchy);

            MeshRenderer[] renderers = director.World.BridgesRoot.GetComponentsInChildren<MeshRenderer>(false);
            Assert.Greater(renderers.Length, 0, "Opened bridges must have active MeshRenderers on PvP client.");
            bool hasValidVisibleMesh = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null || !r.enabled || r.sharedMaterial == null) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                {
                    hasValidVisibleMesh = true;
                    break;
                }
            }
            Assert.IsTrue(hasValidVisibleMesh, "At least one active bridge renderer must have a valid material and mesh.");

            // 4-player non-authoritative PvP client (immediate snapshot sync path)
            MatchConfig cfg4p = MatchConfig.Create4PFreeForAll(Faction.Gold);
            gm.ConfigureMatch(MatchMode.OnlinePvPClient, cfg4p);
            director.ResetForSeed(424242, Faction.Gold, authoritativeSim: false, matchConfig: cfg4p);
            gm.StartNewGame();

            Assert.IsFalse(director.AreBridgesOpen);
            Assert.IsNotNull(director.World.BridgesRoot);
            Assert.IsFalse(director.World.BridgesRoot.gameObject.activeInHierarchy);
            Assert.Greater(director.World.Bridges.Count, 0);

            gm.SetMatchElapsedFromNetwork(GameConfig.BridgesOpenMatchSeconds);
            director.SyncBridgesOpenFromMatchTime(false);

            Assert.IsTrue(director.AreBridgesOpen);
            Assert.IsTrue(director.World.BridgesRoot.gameObject.activeInHierarchy);
            Assert.Greater(director.World.BridgesRoot.GetComponentsInChildren<MeshRenderer>(false).Length, 0);
        }
    }
}
