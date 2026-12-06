using System;
using System.Collections.Generic;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.Visuals;
using SunnySettlers.World;
using UnityEngine;

namespace SunnySettlers.Tests.EditMode
{
    public class ProceduralVisualIntegrityTests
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

        [Test]
        public void ToyBuildingFactory_AllTypes_HaveValidMeshes_NoArtificialPads_NoChildColliders()
        {
            BuildingType[] allTypes = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            for (int t = 0; t < allTypes.Length; t++)
            {
                BuildingType type = allTypes[t];
                var root = new GameObject($"TestBldg_{type}");
                try
                {
                    BuildingVisualRefs refs = ToyBuildingFactory.Build(type, Faction.Blue, root.transform);
                    Assert.IsNotNull(refs, $"Missing BuildingVisualRefs for {type}");

                    Transform[] children = root.GetComponentsInChildren<Transform>(true);
                    for (int c = 0; c < children.Length; c++)
                    {
                        Assert.IsFalse(
                            ForbiddenPadNames.Contains(children[c].name),
                            $"Forbidden artificial foundation/pad '{children[c].name}' found in {type}");
                    }

                    Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
                    Assert.AreEqual(0, colliders.Length, $"Building visual {type} must contain zero child colliders");

                    MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
                    Assert.Greater(filters.Length, 0, $"Building visual {type} has no MeshFilters");
                    for (int f = 0; f < filters.Length; f++)
                    {
                        Mesh mesh = filters[f].sharedMesh;
                        Assert.IsNotNull(mesh, $"Null mesh on {filters[f].name} in {type}");
                        Assert.Greater(mesh.vertexCount, 0, $"Empty mesh on {filters[f].name} in {type}");
                        Vector3[] verts = mesh.vertices;
                        for (int v = 0; v < verts.Length; v++)
                        {
                            Assert.IsFalse(
                                float.IsNaN(verts[v].x) || float.IsNaN(verts[v].y) || float.IsNaN(verts[v].z),
                                $"NaN vertex in {type}/{filters[f].name}");
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ToyUnitFactory_AllTypes_HaveValidMeshes_NoChildColliders()
        {
            UnitType[] allUnits = (UnitType[])Enum.GetValues(typeof(UnitType));
            for (int u = 0; u < allUnits.Length; u++)
            {
                UnitType type = allUnits[u];
                var root = new GameObject($"TestUnit_{type}");
                try
                {
                    ToyUnitRig rig = ToyUnitFactory.Build(type, Faction.Blue, root.transform);
                    Assert.IsNotNull(rig, $"Missing ToyUnitRig for {type}");

                    Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
                    Assert.AreEqual(0, colliders.Length, $"Unit rig {type} must contain zero child colliders");

                    MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
                    Assert.Greater(filters.Length, 0, $"Unit rig {type} has no MeshFilters");
                    for (int f = 0; f < filters.Length; f++)
                    {
                        Mesh mesh = filters[f].sharedMesh;
                        Assert.IsNotNull(mesh, $"Null mesh on {filters[f].name} in unit {type}");
                        Assert.Greater(mesh.vertexCount, 0, $"Empty mesh on {filters[f].name} in unit {type}");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ToyTerrainMeshFactory_OrganicIslandMeshAndAlbedo_AreValid()
        {
            var topo = new IslandTopology(12345, _ => 0f);
            Mesh mesh = null;
            Texture2D tex = null;
            try
            {
                mesh = ToyTerrainMeshFactory.CreateOrganicIslandTerrainMesh(
                    32,
                    96f,
                    topo.SamplePlayableRadius,
                    topo.SampleShoalRadius,
                    (x, z) => Mathf.Sin(x * 0.08f) * Mathf.Cos(z * 0.08f) * 0.8f);

                Assert.IsNotNull(mesh);
                Assert.Greater(mesh.vertexCount, 0);
                Assert.Greater(mesh.triangles.Length, 0);

                Vector3[] verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    Assert.IsFalse(float.IsNaN(verts[i].x) || float.IsNaN(verts[i].y) || float.IsNaN(verts[i].z));
                }

                tex = ToyTerrainMeshFactory.CreateOrganicIslandAlbedoTexture(
                    128,
                    96f,
                    topo.SamplePlayableRadius,
                    (x, z) =>
                    {
                        float r = Mathf.Sqrt(x * x + z * z);
                        return r < 45f ? 1.2f : -1.2f;
                    },
                    (x, z) => Mathf.Abs(z),
                    12345);

                Assert.IsNotNull(tex);
                Assert.AreEqual(128, tex.width);
                Assert.AreEqual(128, tex.height);
                Assert.Greater(tex.mipmapCount, 1);
                Assert.AreEqual(FilterMode.Bilinear, tex.filterMode);
                Assert.AreEqual(TextureWrapMode.Clamp, tex.wrapMode);
                Assert.IsFalse(tex.isReadable, "Albedo texture should release CPU pixel memory after upload");
            }
            finally
            {
                if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
