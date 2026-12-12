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

        [Test]
        public void BakedBuildingPrefabs_AreValid_NoMissingShadersOrMaterials_ApplyBothFactions()
        {
            GameObject[] prefabs = Resources.LoadAll<GameObject>("Prefabs/Buildings");
            for (int i = 0; i < prefabs.Length; i++)
            {
                GameObject prefab = prefabs[i];
                Assert.IsNotNull(prefab, "Null prefab in Resources/Prefabs/Buildings");

                var vp = prefab.GetComponent<BuildingVisualPrefab>();
                Assert.IsNotNull(vp, $"Prefab '{prefab.name}' is missing BuildingVisualPrefab component");
                Assert.IsNotNull(vp.stage0Blueprint, $"Prefab '{prefab.name}' missing stage0Blueprint");
                Assert.IsNotNull(vp.stage1Foundation, $"Prefab '{prefab.name}' missing stage1Foundation");
                Assert.IsNotNull(vp.stage2Framing, $"Prefab '{prefab.name}' missing stage2Framing");
                Assert.IsNotNull(vp.stage3Complete, $"Prefab '{prefab.name}' missing stage3Complete");

                var holder = new GameObject($"TestBaked_{prefab.name}");
                try
                {
                    BuildingVisualRefs blueRefs = ToyBuildingFactory.Build(vp.buildingType, Faction.Blue, holder.transform);
                    Assert.IsNotNull(blueRefs, $"Blue prefab build returned null for {vp.buildingType}");

                    Collider[] colliders = blueRefs.Root.GetComponentsInChildren<Collider>(true);
                    Assert.AreEqual(0, colliders.Length, $"Baked building '{prefab.name}' must have zero child colliders");

                    MeshFilter[] filters = blueRefs.Root.GetComponentsInChildren<MeshFilter>(true);
                    Assert.Greater(filters.Length, 0, $"Baked building '{prefab.name}' has no MeshFilters");
                    for (int f = 0; f < filters.Length; f++)
                    {
                        Mesh m = filters[f].sharedMesh;
                        Assert.IsNotNull(m, $"Null mesh on {filters[f].name} in '{prefab.name}'");
                        Assert.Greater(m.vertexCount, 0, $"Empty mesh on {filters[f].name} in '{prefab.name}'");
                    }

                    Renderer[] renderers = blueRefs.Root.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"Baked building '{prefab.name}' has no Renderers");
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Material[] mats = renderers[r].sharedMaterials;
                        Assert.IsNotNull(mats, $"Null sharedMaterials on {renderers[r].name} in '{prefab.name}'");
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Assert.IsNotNull(mats[m], $"Null material slot {m} on {renderers[r].name} in '{prefab.name}'");
                            Assert.AreNotEqual("Hidden/InternalErrorShader", mats[m].shader.name, $"Error shader on {renderers[r].name} in '{prefab.name}'");
                        }
                    }

                    BuildingVisualRefs redRefs = ToyBuildingFactory.Build(vp.buildingType, Faction.Red, holder.transform);
                    Assert.IsNotNull(redRefs, $"Red prefab build returned null for {vp.buildingType}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }
        }

        [Test]
        public void BakedUnitPrefabs_AreValid_NoMissingShadersOrMaterials_ApplyBothFactions()
        {
            GameObject[] prefabs = Resources.LoadAll<GameObject>("Prefabs/Units");
            for (int i = 0; i < prefabs.Length; i++)
            {
                GameObject prefab = prefabs[i];
                Assert.IsNotNull(prefab, "Null prefab in Resources/Prefabs/Units");

                var vp = prefab.GetComponent<UnitVisualPrefab>();
                Assert.IsNotNull(vp, $"Prefab '{prefab.name}' is missing UnitVisualPrefab component");
                Assert.IsNotNull(vp.bodyPivot, $"Prefab '{prefab.name}' missing bodyPivot");
                Assert.IsNotNull(vp.torso, $"Prefab '{prefab.name}' missing torso");
                Assert.IsNotNull(vp.head, $"Prefab '{prefab.name}' missing head");
                Assert.IsNotNull(vp.leftArm, $"Prefab '{prefab.name}' missing leftArm");
                Assert.IsNotNull(vp.rightArm, $"Prefab '{prefab.name}' missing rightArm");
                Assert.IsNotNull(vp.leftLeg, $"Prefab '{prefab.name}' missing leftLeg");
                Assert.IsNotNull(vp.rightLeg, $"Prefab '{prefab.name}' missing rightLeg");

                var holder = new GameObject($"TestBakedUnit_{prefab.name}");
                try
                {
                    ToyUnitRig blueRig = ToyUnitFactory.Build(vp.unitType, Faction.Blue, holder.transform);
                    Assert.IsNotNull(blueRig, $"Blue unit prefab build returned null for {vp.unitType}");

                    Collider[] colliders = blueRig.Root.GetComponentsInChildren<Collider>(true);
                    Assert.AreEqual(0, colliders.Length, $"Baked unit '{prefab.name}' must have zero child colliders");

                    MeshFilter[] filters = blueRig.Root.GetComponentsInChildren<MeshFilter>(true);
                    Assert.Greater(filters.Length, 0, $"Baked unit '{prefab.name}' has no MeshFilters");
                    for (int f = 0; f < filters.Length; f++)
                    {
                        Mesh m = filters[f].sharedMesh;
                        Assert.IsNotNull(m, $"Null mesh on {filters[f].name} in '{prefab.name}'");
                        Assert.Greater(m.vertexCount, 0, $"Empty mesh on {filters[f].name} in '{prefab.name}'");
                    }

                    Renderer[] renderers = blueRig.Root.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"Baked unit '{prefab.name}' has no Renderers");
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Material[] mats = renderers[r].sharedMaterials;
                        Assert.IsNotNull(mats, $"Null sharedMaterials on {renderers[r].name} in '{prefab.name}'");
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Assert.IsNotNull(mats[m], $"Null material slot {m} on {renderers[r].name} in '{prefab.name}'");
                            Assert.AreNotEqual("Hidden/InternalErrorShader", mats[m].shader.name, $"Error shader on {renderers[r].name} in '{prefab.name}'");
                        }
                    }

                    ToyUnitRig redRig = ToyUnitFactory.Build(vp.unitType, Faction.Red, holder.transform);
                    Assert.IsNotNull(redRig, $"Red unit prefab build returned null for {vp.unitType}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }
        }
    }
}
