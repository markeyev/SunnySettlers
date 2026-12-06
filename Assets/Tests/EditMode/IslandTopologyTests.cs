using System.Collections.Generic;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.World;
using UnityEngine;

namespace SunnySettlers.Tests.EditMode
{
    public class IslandTopologyTests
    {
        private static readonly int[] SampleSeeds = { 101, 4242, 7777, 12345, 54321, 88888, 99109, 202612 };

        [Test]
        public void Coastline_Has180DegreePointSymmetry_AcrossSeeds()
        {
            for (int s = 0; s < SampleSeeds.Length; s++)
            {
                var topo = new IslandTopology(SampleSeeds[s], _ => 0f);
                Assert.GreaterOrEqual(
                    topo.MaxPlayableRadius - topo.MinPlayableRadius,
                    15.0f,
                    $"Seed {SampleSeeds[s]} should carve meaningful bays/peninsulas");

                for (int i = 0; i < 64; i++)
                {
                    float angle = (i / 64f) * Mathf.PI * 2f;
                    float rA = topo.SamplePlayableRadius(angle);
                    float rB = topo.SamplePlayableRadius(angle + Mathf.PI);
                    Assert.AreEqual(rA, rB, 1e-4f, $"Coast radius asymmetry at seed={SampleSeeds[s]}, angle={angle:F2}");
                }
            }
        }

        [Test]
        public void VoronoiZones_Are25MirroredCells_WithParityAreasAndHops()
        {
            for (int s = 0; s < SampleSeeds.Length; s++)
            {
                var topo = new IslandTopology(SampleSeeds[s], _ => 0f);
                Assert.AreEqual(GameConfig.TotalZones, topo.AllZoneCoords.Count);

                IReadOnlyList<Vector2Int> all = topo.AllZoneCoords;
                for (int i = 0; i < all.Count; i++)
                {
                    Vector2Int z = all[i];
                    Vector2Int mirror = IslandTopology.MirrorZone(z);

                    Vector2 site = topo.GetZoneSiteXZ(z);
                    Vector2 mirrorSite = topo.GetZoneSiteXZ(mirror);
                    Assert.AreEqual(-site.x, mirrorSite.x, 1e-3f, $"Site X mismatch for {z} at seed {SampleSeeds[s]}");
                    Assert.AreEqual(-site.y, mirrorSite.y, 1e-3f, $"Site Z mismatch for {z} at seed {SampleSeeds[s]}");

                    Vector2 centroid = topo.GetZoneCentroidXZ(z);
                    Vector2 mirrorCentroid = topo.GetZoneCentroidXZ(mirror);
                    Assert.AreEqual(-centroid.x, mirrorCentroid.x, 0.25f, $"Centroid X mismatch for {z}");
                    Assert.AreEqual(-centroid.y, mirrorCentroid.y, 0.25f, $"Centroid Z mismatch for {z}");

                    float area = topo.GetZoneArea(z);
                    float mirrorArea = topo.GetZoneArea(mirror);
                    Assert.Greater(area, 20f, $"Degenerate zone area for {z}");
                    Assert.AreEqual(area, mirrorArea, 0.5f, $"Zone area parity mismatch for {z}");

                    Assert.AreEqual(
                        topo.GetHopFromBlue(z),
                        topo.GetHopFromRed(mirror),
                        $"Hop parity mismatch between Blue {z} and Red {mirror}");
                }
            }
        }

        [Test]
        public void VoronoiAdjacency_IsSymmetric_AndAllZonesConnected()
        {
            var topo = new IslandTopology(98765, _ => 0f);
            IReadOnlyList<Vector2Int> all = topo.AllZoneCoords;

            for (int i = 0; i < all.Count; i++)
            {
                Vector2Int a = all[i];
                Assert.Less(topo.GetHopFromBlue(a), 99, $"Zone {a} disconnected from Blue");
                Assert.Less(topo.GetHopFromRed(a), 99, $"Zone {a} disconnected from Red");

                IReadOnlyList<Vector2Int> neighbors = topo.GetNeighbors(a);
                Assert.IsNotNull(neighbors);
                Assert.Greater(neighbors.Count, 0, $"Zone {a} has zero neighbors");

                for (int n = 0; n < neighbors.Count; n++)
                {
                    Vector2Int b = neighbors[n];
                    IReadOnlyList<Vector2Int> reverse = topo.GetNeighbors(b);
                    bool found = false;
                    for (int r = 0; r < reverse.Count; r++)
                    {
                        if (reverse[r] == a)
                        {
                            found = true;
                            break;
                        }
                    }
                    Assert.IsTrue(found, $"Adjacency {a}->{b} missing reverse edge");
                }
            }
        }
    }
}
