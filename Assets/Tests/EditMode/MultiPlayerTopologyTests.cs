using System.Collections.Generic;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.World;
using UnityEngine;

namespace SunnySettlers.Tests.EditMode
{
    public class MultiPlayerTopologyTests
    {
        private static readonly int[] SampleSeeds = { 101, 4242, 7777, 12345, 54321 };

        [Test]
        public void NFoldTopology_CoastlineAndZoneFairness_MultiSeed()
        {
            int[] playerCounts = { 2, 3, 4 };
            int[] expectedZones = { 25, 31, 41 };

            for (int pi = 0; pi < playerCounts.Length; pi++)
            {
                int playerCount = playerCounts[pi];
                int expectedTotal = expectedZones[pi];

                for (int si = 0; si < SampleSeeds.Length; si++)
                {
                    int seed = SampleSeeds[si];
                    var topo = new IslandTopology(seed, _ => 0f, playerCount);

                    Assert.AreEqual(playerCount, topo.PlayerCount);
                    Assert.AreEqual(expectedTotal, topo.TotalZones, $"TotalZones mismatch for {playerCount}P seed={seed}");
                    Assert.AreEqual(expectedTotal, topo.AllZoneCoords.Count);

                    // 1. Exact N-fold rotational coastline symmetry
                    float step = (Mathf.PI * 2f) / playerCount;
                    for (int ai = 0; ai < 36; ai++)
                    {
                        float ang = (ai / 36f) * Mathf.PI * 2f;
                        float r0 = topo.SamplePlayableRadius(ang);
                        for (int s = 1; s < playerCount; s++)
                        {
                            float rs = topo.SamplePlayableRadius(ang + s * step);
                            Assert.AreEqual(r0, rs, 1e-3f, $"Coast asymmetry at {playerCount}P seed={seed} sector={s}");
                        }
                    }

                    // 2. BFS connectivity from center zone covers all zones with valid polygons and >20 area
                    Vector2Int center = topo.GetCenterZoneCoord();
                    Assert.IsTrue(topo.IsValidCoord(center));
                    var visited = new HashSet<Vector2Int> { center };
                    var queue = new Queue<Vector2Int>();
                    queue.Enqueue(center);
                    while (queue.Count > 0)
                    {
                        Vector2Int cur = queue.Dequeue();
                        Assert.Greater(topo.GetZoneArea(cur), 20f, $"Degenerate zone {cur} in {playerCount}P seed={seed}");
                        IReadOnlyList<Vector2Int> nbrs = topo.GetNeighbors(cur);
                        Assert.Greater(nbrs.Count, 0, $"Isolated zone {cur} in {playerCount}P seed={seed}");
                        for (int k = 0; k < nbrs.Count; k++)
                        {
                            if (visited.Add(nbrs[k])) queue.Enqueue(nbrs[k]);
                        }
                    }
                    Assert.AreEqual(expectedTotal, visited.Count, $"Graph must be connected for {playerCount}P seed={seed}");

                    // 3. Per-sector slot fairness: matching slots across all N sectors have equal area & hop distance
                    if (playerCount >= 3)
                    {
                        for (int slot = 0; slot < 10; slot++)
                        {
                            Vector2Int baseCoord = topo.AllZoneCoords[1 + slot];
                            float baseArea = topo.GetZoneArea(baseCoord);
                            int baseHops = topo.GetHopDistance(topo.GetFactionForSector(0), baseCoord);

                            for (int s = 1; s < playerCount; s++)
                            {
                                Vector2Int secCoord = topo.AllZoneCoords[1 + s * 10 + slot];
                                Assert.AreEqual(baseArea, topo.GetZoneArea(secCoord), 0.35f,
                                    $"Zone area parity mismatch {playerCount}P seed={seed} slot={slot} sector={s}");
                                Assert.AreEqual(baseHops, topo.GetHopDistance(topo.GetFactionForSector(s), secCoord),
                                    $"Hop distance parity mismatch {playerCount}P seed={seed} slot={slot} sector={s}");
                            }
                        }
                    }
                }
            }

            // 4. Verify 4P 2v2 places allies adjacent: Blue(0)-Gold(1) vs Red(2)-Purple(3)
            var topo4 = new IslandTopology(4242, _ => 0f, 4);
            Assert.AreEqual(0, topo4.GetSectorIndexForFaction(Faction.Blue));
            Assert.AreEqual(1, topo4.GetSectorIndexForFaction(Faction.Gold));
            Assert.AreEqual(2, topo4.GetSectorIndexForFaction(Faction.Red));
            Assert.AreEqual(3, topo4.GetSectorIndexForFaction(Faction.Purple));
        }

        [Test]
        public void FogOfWar_Bitmask64_RoundTripsAll41Zones()
        {
            var worldGo = new GameObject("TestWorld_4PFog");
            var fogSrcGo = new GameObject("TestFogSrc");
            var fogDstGo = new GameObject("TestFogDst");
            try
            {
                var world = worldGo.AddComponent<DioramaWorldBuilder>();
                world.BuildWorld(7777, 4);

                var matchCfg = MatchConfig.Create4PTeams2v2(Faction.Blue);
                var fogSrc = fogSrcGo.AddComponent<FogOfWarSystem>();
                fogSrc.Initialize(world, null, Faction.Blue, matchCfg);

                IReadOnlyList<Vector2Int> coords = world.Topology.AllZoneCoords;
                Assert.AreEqual(41, coords.Count);

                // Reveal arbitrary spread across lower (<25) and upper (25..40) indices
                int[] revealIndices = { 0, 1, 5, 17, 25, 29, 34, 39, 40 };
                for (int i = 0; i < revealIndices.Length; i++)
                {
                    fogSrc.RevealZone(Faction.Purple, coords[revealIndices[i]]);
                }

                ulong mask = fogSrc.PackExploredBitmask64(Faction.Purple);
                Assert.AreNotEqual(0UL, mask);

                var fogDst = fogDstGo.AddComponent<FogOfWarSystem>();
                fogDst.Initialize(world, null, Faction.Blue, matchCfg);
                fogDst.ApplyExploredBitmask(Faction.Purple, mask);

                for (int i = 0; i < coords.Count; i++)
                {
                    bool expected = fogSrc.IsZoneExplored(Faction.Purple, coords[i]);
                    bool actual = fogDst.IsZoneExplored(Faction.Purple, coords[i]);
                    Assert.AreEqual(expected, actual, $"Bitmask round-trip mismatch at idx={i} coord={coords[i]}");
                }
                Assert.AreEqual(fogSrc.GetExploredCount(Faction.Purple), fogDst.GetExploredCount(Faction.Purple));
            }
            finally
            {
                Object.DestroyImmediate(fogDstGo);
                Object.DestroyImmediate(fogSrcGo);
                Object.DestroyImmediate(worldGo);
            }
        }

        [Test]
        public void WorldBuilder_ThreeAndFourPlayer_ResourceParityAndBridgeCounts_MultiSeed()
        {
            int[] seeds = { 101, 4242, 12345 };
            int[] playerCounts = { 3, 4 };

            for (int pi = 0; pi < playerCounts.Length; pi++)
            {
                int playerCount = playerCounts[pi];
                for (int si = 0; si < seeds.Length; si++)
                {
                    int seed = seeds[si];
                    var worldGo = new GameObject($"TestWorld_{playerCount}P_{seed}");
                    try
                    {
                        var world = worldGo.AddComponent<DioramaWorldBuilder>();
                        world.BuildWorld(seed, playerCount);

                        Assert.AreEqual(playerCount, world.PlayerCount);
                        Assert.AreEqual(playerCount * 2, world.Bridges.Count,
                            $"Expected {playerCount * 2} bridges for {playerCount}P seed={seed}");

                        // Verify every bridge connects two distinct adjacent sectors & 2 bridges per river arm
                        var armCounts = new int[playerCount];
                        for (int b = 0; b < world.Bridges.Count; b++)
                        {
                            BridgeInfo br = world.Bridges[b];
                            Assert.AreNotEqual(br.SectorA, br.SectorB, $"Bridge {b} must separate two sectors");
                            armCounts[br.ArmIndex]++;
                        }
                        for (int arm = 0; arm < playerCount; arm++)
                        {
                            Assert.AreEqual(2, armCounts[arm], $"Arm {arm} must have 2 bridges ({playerCount}P seed={seed})");
                        }

                        // Verify equal per-sector trees, stone, fertile fields, fish shoals, and wildlife
                        var sectorTrees = new int[playerCount];
                        var sectorStone = new int[playerCount];
                        for (int i = 0; i < world.ResourceNodes.Count; i++)
                        {
                            ResourceNode rn = world.ResourceNodes[i];
                            Vector2Int zone = world.WorldToZoneCoord(rn.transform.position);
                            int sec = world.Topology.GetSectorForPosition(rn.transform.position);
                            if (rn.Type == ResourceType.Wood)
                            {
                                sectorTrees[sec]++;
                            }
                            else if (rn.Type == ResourceType.Stone && zone != world.Topology.GetCenterZoneCoord())
                            {
                                sectorStone[sec] += rn.RemainingAmount;
                            }
                        }

                        var sectorDeer = new int[playerCount];
                        for (int i = 0; i < world.Wildlife.Count; i++)
                        {
                            int sec = world.Topology.GetSectorForPosition(world.Wildlife[i].transform.position);
                            sectorDeer[sec]++;
                        }

                        var sectorFields = new int[playerCount];
                        for (int i = 0; i < world.FertileFields.Count; i++)
                        {
                            int sec = world.Topology.GetSectorForPosition(world.FertileFields[i].transform.position);
                            sectorFields[sec]++;
                        }

                        Assert.AreEqual(playerCount, world.FertileFields.Count, $"Expected 1 fertile field per sector ({playerCount}P seed={seed})");
                        Assert.AreEqual(playerCount, world.FishShoals.Count, $"Expected 1 fish shoal per river arm ({playerCount}P seed={seed})");
                        Assert.Greater(sectorTrees[0], 18, $"Sector 0 must have healthy forests ({playerCount}P seed={seed})");
                        Assert.Greater(sectorStone[0], 20, $"Sector 0 must have heartland+neutral stone ({playerCount}P seed={seed})");

                        for (int s = 1; s < playerCount; s++)
                        {
                            Assert.AreEqual(sectorTrees[0], sectorTrees[s], $"Tree parity mismatch sector 0 vs {s} ({playerCount}P seed={seed})");
                            Assert.AreEqual(sectorStone[0], sectorStone[s], $"Stone parity mismatch sector 0 vs {s} ({playerCount}P seed={seed})");
                            Assert.AreEqual(sectorFields[0], sectorFields[s], $"Fertile field parity mismatch sector 0 vs {s} ({playerCount}P seed={seed})");
                            Assert.AreEqual(sectorDeer[0], sectorDeer[s], $"Wildlife parity mismatch sector 0 vs {s} ({playerCount}P seed={seed})");
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(worldGo);
                    }
                }
            }
        }

        [Test]
        public void HomeZones_AlwaysContainBareMinimumResources_Across2P3P4P_MultiSeed()
        {
            int[] seeds = { 1, 7, 42, 101, 4242, 7777, 12345, 54321, 98765, 314159 };
            int[] playerCounts = { 2, 3, 4 };
            GameConfig.MapResourceBudget budget = GameConfig.ComputeMapResourceBudget();

            for (int pi = 0; pi < playerCounts.Length; pi++)
            {
                int playerCount = playerCounts[pi];
                for (int si = 0; si < seeds.Length; si++)
                {
                    int seed = seeds[si];
                    var worldGo = new GameObject($"TestHomeMin_{playerCount}P_{seed}");
                    try
                    {
                        var world = worldGo.AddComponent<DioramaWorldBuilder>();
                        world.BuildWorld(seed, playerCount);

                        for (int s = 0; s < playerCount; s++)
                        {
                            Faction faction = world.Topology.GetFactionForSector(s);
                            Vector2Int homeZone = world.Topology.GetHomeZoneCoord(faction);
                            Vector3 hallPos = world.GetTownHallPos(faction);

                            int stoneNodesInHome = 0;
                            int stoneAmountInHome = 0;
                            int treesInHome = 0;
                            var stonePositions = new List<Vector3>(2);

                            for (int i = 0; i < world.ResourceNodes.Count; i++)
                            {
                                ResourceNode rn = world.ResourceNodes[i];
                                if (rn == null || world.WorldToZoneCoord(rn.transform.position) != homeZone) continue;

                                float hallDist = Vector2.Distance(
                                    new Vector2(rn.transform.position.x, rn.transform.position.z),
                                    new Vector2(hallPos.x, hallPos.z));

                                if (rn.Type == ResourceType.Stone)
                                {
                                    stoneNodesInHome++;
                                    stoneAmountInHome += rn.RemainingAmount;
                                    stonePositions.Add(rn.transform.position);
                                    Assert.GreaterOrEqual(hallDist, 4.4f,
                                        $"Home stone too close to {faction} hall ({playerCount}P seed={seed})");
                                }
                                else if (rn.Type == ResourceType.Wood)
                                {
                                    treesInHome++;
                                    Assert.GreaterOrEqual(hallDist, 4.4f,
                                        $"Home tree too close to {faction} hall ({playerCount}P seed={seed})");
                                }
                            }

                            int deerInHome = 0;
                            for (int i = 0; i < world.Wildlife.Count; i++)
                            {
                                WildlifeAgent deer = world.Wildlife[i];
                                if (deer != null && deer.HomeZone == homeZone) deerInHome++;
                            }

                            Assert.AreEqual(2, stoneNodesInHome,
                                $"Home stone node count mismatch for {faction} ({playerCount}P seed={seed})");
                            Assert.AreEqual(budget.HeartlandStone, stoneAmountInHome,
                                $"Home stone budget mismatch for {faction} ({playerCount}P seed={seed})");
                            if (stonePositions.Count == 2)
                            {
                                float pairDist = Vector2.Distance(
                                    new Vector2(stonePositions[0].x, stonePositions[0].z),
                                    new Vector2(stonePositions[1].x, stonePositions[1].z));
                                Assert.GreaterOrEqual(pairDist, 1.5f,
                                    $"Home stone nodes overlapped for {faction} ({playerCount}P seed={seed})");
                            }
                            Assert.GreaterOrEqual(treesInHome, budget.HeartlandTrees,
                                $"Home tree minimum ({budget.HeartlandTrees}) violated for {faction} ({playerCount}P seed={seed}): got {treesInHome}");
                            Assert.GreaterOrEqual(deerInHome, budget.HeartlandDeer,
                                $"Home deer minimum ({budget.HeartlandDeer}) violated for {faction} ({playerCount}P seed={seed}): got {deerInHome}");
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(worldGo);
                    }
                }
            }
        }

        private static bool IsPointInsidePolygonXZ(Vector2 pt, IReadOnlyList<Vector2> poly)
        {
            if (poly == null || poly.Count < 3) return false;
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[j];
                bool intersect = ((a.y > pt.y) != (b.y > pt.y))
                    && (pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y + 1e-6f) + a.x);
                if (intersect) inside = !inside;
            }
            return inside;
        }

        [Test]
        public void NFoldTopology_NoRiverCrossingSlivers_AndWorldToZoneMatchesPolygons_MultiSeed()
        {
            int[] playerCounts = { 3, 4 };
            int[] seeds = { 101, 4242, 7777, 12345, 54321, 98765, 11111, 22222, 314159 };

            for (int pi = 0; pi < playerCounts.Length; pi++)
            {
                int playerCount = playerCounts[pi];
                float sectorHalfDeg = 180f / playerCount;
                float sectorStepRad = (Mathf.PI * 2f) / playerCount;

                for (int si = 0; si < seeds.Length; si++)
                {
                    int seed = seeds[si];
                    var topo = new IslandTopology(seed, _ => 0f, playerCount);
                    Vector2Int centerCoord = topo.GetCenterZoneCoord();

                    Assert.Greater(topo.GetZoneArea(centerCoord), 120f,
                        $"CenterZone too small for {playerCount}P seed={seed}");

                    for (int i = 0; i < topo.AllZoneCoords.Count; i++)
                    {
                        Vector2Int z = topo.AllZoneCoords[i];
                        Assert.Greater(topo.GetZoneArea(z), 120f,
                            $"Thin/tiny zone {z} in {playerCount}P seed={seed}");

                        Vector2 c = topo.GetZoneCentroidXZ(z);
                        Assert.Greater(topo.GetDistanceToZoneBorder(z, new Vector3(c.x, 0f, c.y)), 2.8f,
                            $"Zone {z} centroid too pinched ({playerCount}P seed={seed})");

                        if (z == centerCoord) continue;

                        int sec = topo.GetZoneSector(z);
                        float secCenterDeg = (topo.Sector0CenterAngle + sec * sectorStepRad) * Mathf.Rad2Deg;
                        IReadOnlyList<Vector2> poly = topo.GetZonePolygon(z);
                        Assert.IsNotNull(poly);
                        Assert.GreaterOrEqual(poly.Count, 3);

                        for (int v = 0; v < poly.Count; v++)
                        {
                            Vector2 pt = poly[v];
                            if (pt.sqrMagnitude < 0.01f) continue;
                            float delta = Mathf.Abs(Mathf.DeltaAngle(secCenterDeg, Mathf.Atan2(pt.y, pt.x) * Mathf.Rad2Deg));
                            Assert.LessOrEqual(delta, sectorHalfDeg + 0.08f,
                                $"Zone {z} (sector {sec}) leaked across river arm at {pt} in {playerCount}P seed={seed}");
                        }
                    }

                    // Sample across island rings away from exact border lines and ensure WorldToZone matches polygon membership
                    for (float frac = 0.12f; frac <= 0.88f; frac += 0.19f)
                    {
                        for (int a = 0; a < 24; a++)
                        {
                            float ang = (a / 24f) * Mathf.PI * 2f;
                            float r = topo.SamplePlayableRadius(ang) * frac;
                            Vector3 wp = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                            Vector2Int z = topo.WorldToZone(wp);
                            if (topo.GetDistanceToZoneBorder(z, wp) < 0.25f) continue;

                            if (z != centerCoord)
                            {
                                Assert.AreEqual(topo.GetSectorForPosition(wp), topo.GetZoneSector(z),
                                    $"WorldToZone sector mismatch at {wp} ({playerCount}P seed={seed})");
                            }
                            Assert.IsTrue(IsPointInsidePolygonXZ(new Vector2(wp.x, wp.z), topo.GetZonePolygon(z)),
                                $"WorldToZone returned {z} at {wp}, which lies outside its rendered polygon ({playerCount}P seed={seed})");
                        }
                    }
                }
            }
        }
    }
}
