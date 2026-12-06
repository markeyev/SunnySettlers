using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.World;
using UnityEngine;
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
            for (float dz = -18f; dz <= 18f; dz += 1.5f)
            {
                for (float dx = -18f; dx <= 18f; dx += 1.5f)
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
    }
}
