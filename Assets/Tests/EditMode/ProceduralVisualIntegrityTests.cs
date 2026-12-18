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

                    for (int af = 0; af < FactionUtility.AllPlayableFactions.Length; af++)
                    {
                        Faction testFaction = FactionUtility.AllPlayableFactions[af];
                        if (testFaction == Faction.Blue) continue;
                        BuildingVisualRefs facRefs = ToyBuildingFactory.Build(vp.buildingType, testFaction, holder.transform);
                        Assert.IsNotNull(facRefs, $"{testFaction} prefab build returned null for {vp.buildingType}");
                    }

                    if (vp.buildingType == BuildingType.DefenseTower
                        || vp.buildingType == BuildingType.TownHall
                        || vp.buildingType == BuildingType.MilitiaGarrison)
                    {
                        for (int af = 0; af < FactionUtility.AllPlayableFactions.Length; af++)
                        {
                            Faction testFaction = FactionUtility.AllPlayableFactions[af];
                            BuildingVisualRefs uncombined = ToyBuildingFactory.Build(vp.buildingType, testFaction, holder.transform, true, false);
                            AssertRoofMatchesFaction(uncombined.Root.GetComponent<BuildingVisualPrefab>(), testFaction);
                        }
                    }

                    if (vp.VariantCount > 0)
                    {
                        for (int v = 0; v < vp.VariantCount; v++)
                        {
                            BuildingVisualRefs vRefs = ToyBuildingFactory.Build(vp.buildingType, Faction.Blue, holder.transform, true, false, v);
                            Assert.AreEqual(v, vRefs.VariantIndex, $"Expected VariantIndex={v} on {vp.buildingType}");
                            BuildingVisualPrefab instVp = vRefs.Root.GetComponent<BuildingVisualPrefab>();
                            Assert.IsNotNull(instVp, $"Missing BuildingVisualPrefab on variant {v} of {vp.buildingType}");
                            Assert.AreEqual(vp.VariantCount, instVp.VariantCount, $"VariantCount mismatch on {vp.buildingType}");
                            for (int k = 0; k < instVp.VariantCount; k++)
                            {
                                Assert.IsNotNull(instVp.variantRoots[k], $"Null variantRoots[{k}] on {vp.buildingType}");
                                Assert.AreEqual(k == v, instVp.variantRoots[k].activeSelf, $"Variant {k} activeSelf mismatch when Variant {v} selected on {vp.buildingType}");
                            }
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }
        }

        private static void AssertRoofMatchesFaction(BuildingVisualPrefab instanceVp, Faction faction)
        {
            Assert.IsNotNull(instanceVp, $"Missing BuildingVisualPrefab on instantiated {faction} building");
            Assert.IsNotNull(instanceVp.factionTintSlots, $"Missing factionTintSlots on {instanceVp.buildingType}");

            Color expected = Palette.GetFactionRoofColor(faction);
            int roofSlots = 0;
            for (int i = 0; i < instanceVp.factionTintSlots.Length; i++)
            {
                FactionTintSlot slot = instanceVp.factionTintSlots[i];
                if (slot.style != FactionMaterialStyle.FactionRoof || slot.renderer == null) continue;
                roofSlots++;
                Material mat = slot.renderer.sharedMaterials[slot.materialIndex];
                Assert.IsNotNull(mat, $"Null roof material on {instanceVp.buildingType}");
                Color actual = mat.GetColor("_BaseColor");
                Assert.Less(Vector4.Distance(expected, actual), 0.01f, $"Roof color mismatch for {instanceVp.buildingType} ({faction})");
            }
            Assert.Greater(roofSlots, 0, $"Expected FactionRoof tint slots on {instanceVp.buildingType}");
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

                    for (int af = 0; af < FactionUtility.AllPlayableFactions.Length; af++)
                    {
                        Faction testFaction = FactionUtility.AllPlayableFactions[af];
                        if (testFaction == Faction.Blue) continue;
                        ToyUnitRig facRig = ToyUnitFactory.Build(vp.unitType, testFaction, holder.transform);
                        Assert.IsNotNull(facRig, $"{testFaction} unit prefab build returned null for {vp.unitType}");
                        Renderer[] facRenderers = facRig.Root.GetComponentsInChildren<Renderer>(true);
                        for (int r = 0; r < facRenderers.Length; r++)
                        {
                            Material[] mats = facRenderers[r].sharedMaterials;
                            for (int m = 0; m < mats.Length; m++)
                            {
                                Assert.IsNotNull(mats[m], $"Null {testFaction} material slot {m} on {facRenderers[r].name} in '{prefab.name}'");
                                Assert.AreNotEqual("Hidden/InternalErrorShader", mats[m].shader.name, $"Error shader on {testFaction} {facRenderers[r].name} in '{prefab.name}'");
                            }
                        }
                    }

                    if (vp.LookVariantCount > 0 || vp.HasGenderParts)
                    {
                        int checkCount = Mathf.Max(1, vp.LookVariantCount);
                        UnitGender[] genders = { UnitGender.Male, UnitGender.Female };
                        for (int g = 0; g < genders.Length; g++)
                        {
                            UnitGender gender = genders[g];
                            for (int l = 0; l < checkCount; l++)
                            {
                                ToyUnitRig appRig = ToyUnitFactory.Build(vp.unitType, Faction.Blue, holder.transform, true, false, gender, l);
                                Assert.IsNotNull(appRig, $"Appearance build returned null for {vp.unitType} ({gender}, {l})");
                                Assert.AreEqual(gender, appRig.Gender, $"Gender mismatch on {vp.unitType}");
                                int expectedLook = vp.LookVariantCount > 0 ? l : -1;
                                Assert.AreEqual(expectedLook, appRig.LookVariantIndex, $"LookVariantIndex mismatch on {vp.unitType}");

                                UnitVisualPrefab instVp = appRig.Root.GetComponent<UnitVisualPrefab>();
                                Assert.IsNotNull(instVp, $"Missing UnitVisualPrefab on {vp.unitType} ({gender}, {l})");
                                Assert.AreEqual(0, appRig.Root.GetComponentsInChildren<Collider>(true).Length, $"Zero child colliders on {vp.unitType} ({gender}, {l})");

                                if (instVp.maleOnlyParts != null)
                                {
                                    for (int mp = 0; mp < instVp.maleOnlyParts.Length; mp++)
                                    {
                                        if (instVp.maleOnlyParts[mp] != null)
                                        {
                                            Assert.AreEqual(gender == UnitGender.Male, instVp.maleOnlyParts[mp].activeSelf,
                                                $"Male part {instVp.maleOnlyParts[mp].name} state mismatch on {vp.unitType} ({gender})");
                                        }
                                    }
                                }

                                if (instVp.femaleOnlyParts != null)
                                {
                                    for (int fp = 0; fp < instVp.femaleOnlyParts.Length; fp++)
                                    {
                                        if (instVp.femaleOnlyParts[fp] != null)
                                        {
                                            Assert.AreEqual(gender == UnitGender.Female, instVp.femaleOnlyParts[fp].activeSelf,
                                                $"Female part {instVp.femaleOnlyParts[fp].name} state mismatch on {vp.unitType} ({gender})");
                                        }
                                    }
                                }

                                if (instVp.lookVariants != null)
                                {
                                    for (int k = 0; k < instVp.lookVariants.Length; k++)
                                    {
                                        GameObject[] parts = instVp.lookVariants[k].activeParts;
                                        if (parts == null) continue;
                                        for (int pIdx = 0; pIdx < parts.Length; pIdx++)
                                        {
                                            if (parts[pIdx] != null)
                                            {
                                                Assert.AreEqual(k == l, parts[pIdx].activeSelf,
                                                    $"Look part {parts[pIdx].name} active mismatch for Look {l} on {vp.unitType}");
                                            }
                                        }
                                    }
                                }

                                Renderer[] appRenderers = appRig.Root.GetComponentsInChildren<Renderer>(true);
                                for (int r = 0; r < appRenderers.Length; r++)
                                {
                                    Material[] mats = appRenderers[r].sharedMaterials;
                                    for (int m = 0; m < mats.Length; m++)
                                    {
                                        Assert.IsNotNull(mats[m], $"Null material on {vp.unitType} ({gender}, {l}) {appRenderers[r].name}");
                                        Assert.AreNotEqual("Hidden/InternalErrorShader", mats[m].shader.name, $"Error shader on {vp.unitType} ({gender}, {l}) {appRenderers[r].name}");
                                    }
                                }

                                MeshFilter[] appFilters = appRig.Root.GetComponentsInChildren<MeshFilter>(true);
                                for (int f = 0; f < appFilters.Length; f++)
                                {
                                    Assert.IsNotNull(appFilters[f].sharedMesh, $"Null mesh on {vp.unitType} ({gender}, {l}) {appFilters[f].name}");
                                    Assert.Greater(appFilters[f].sharedMesh.vertexCount, 0, $"Empty mesh on {vp.unitType} ({gender}, {l}) {appFilters[f].name}");
                                }
                            }
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }
        }

        [Test]
        public void BakedWorldPropPrefabs_AreValid_NoMissingShadersOrMaterials_AndStoneDepletionSwapsVisuals()
        {
            string[] worldPaths =
            {
                "Prefabs/World/WoodenBridge",
                "Prefabs/World/StoneDeposit_Large",
                "Prefabs/World/StoneDeposit_Small",
                "Prefabs/World/Tree_Pine",
                "Prefabs/World/Tree_Oak",
                "Prefabs/World/Tree_AutumnOak",
                "Prefabs/World/Tree_Birch"
            };

            for (int p = 0; p < worldPaths.Length; p++)
            {
                GameObject prefab = Resources.Load<GameObject>(worldPaths[p]);
                Assert.IsNotNull(prefab, $"Missing world prop prefab at Resources/{worldPaths[p]}");

                var holder = new GameObject($"TestWorldProp_{p}");
                try
                {
                    GameObject inst = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
                    Collider[] colliders = inst.GetComponentsInChildren<Collider>(true);
                    Assert.AreEqual(0, colliders.Length, $"World prop '{worldPaths[p]}' must have zero child colliders");

                    MeshFilter[] filters = inst.GetComponentsInChildren<MeshFilter>(true);
                    Assert.Greater(filters.Length, 0, $"World prop '{worldPaths[p]}' has no MeshFilters");
                    for (int f = 0; f < filters.Length; f++)
                    {
                        Mesh m = filters[f].sharedMesh;
                        Assert.IsNotNull(m, $"Null mesh on {filters[f].name} in '{worldPaths[p]}'");
                        Assert.Greater(m.vertexCount, 0, $"Empty mesh on {filters[f].name} in '{worldPaths[p]}'");
                    }

                    Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"World prop '{worldPaths[p]}' has no Renderers");
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Material[] mats = renderers[r].sharedMaterials;
                        Assert.IsNotNull(mats, $"Null sharedMaterials on {renderers[r].name} in '{worldPaths[p]}'");
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Assert.IsNotNull(mats[m], $"Null material slot {m} on {renderers[r].name} in '{worldPaths[p]}'");
                            Assert.AreNotEqual("Hidden/InternalErrorShader", mats[m].shader.name, $"Error shader on {renderers[r].name} in '{worldPaths[p]}'");
                        }
                    }

                    var stoneVp = inst.GetComponent<StoneDepositVisualPrefab>();
                    if (stoneVp != null)
                    {
                        Assert.IsNotNull(stoneVp.activeBaseGroup, $"Missing activeBaseGroup on '{worldPaths[p]}'");
                        Assert.IsNotNull(stoneVp.depletedBaseGroup, $"Missing depletedBaseGroup on '{worldPaths[p]}'");
                        Assert.IsNotNull(stoneVp.rockChunks, $"Missing rockChunks on '{worldPaths[p]}'");
                        Assert.Greater(stoneVp.rockChunks.Length, 0, $"Empty rockChunks on '{worldPaths[p]}'");

                        stoneVp.ApplyRemainingState(8, 8);
                        Assert.IsTrue(stoneVp.activeBaseGroup.activeSelf, "Full deposit must show activeBaseGroup");
                        Assert.IsFalse(stoneVp.depletedBaseGroup.activeSelf, "Full deposit must hide depletedBaseGroup");
                        for (int c = 0; c < stoneVp.rockChunks.Length; c++)
                        {
                            Assert.IsTrue(stoneVp.rockChunks[c].gameObject.activeSelf, $"Full deposit chunk {c} should be active");
                        }

                        stoneVp.ApplyRemainingState(1, 8);
                        Assert.IsTrue(stoneVp.activeBaseGroup.activeSelf, "Partial (1/8) deposit must show activeBaseGroup");
                        Assert.IsFalse(stoneVp.depletedBaseGroup.activeSelf, "Partial (1/8) deposit must hide depletedBaseGroup");
                        Assert.IsTrue(stoneVp.rockChunks[0].gameObject.activeSelf, "Partial (1/8) deposit must keep chunk 0 standing");

                        stoneVp.ApplyRemainingState(0, 8);
                        Assert.IsFalse(stoneVp.activeBaseGroup.activeSelf, "Depleted deposit must hide activeBaseGroup");
                        Assert.IsTrue(stoneVp.depletedBaseGroup.activeSelf, "Depleted deposit must show depletedBaseGroup");
                        for (int c = 0; c < stoneVp.rockChunks.Length; c++)
                        {
                            Assert.IsFalse(stoneVp.rockChunks[c].gameObject.activeSelf, $"Depleted deposit chunk {c} must be inactive");
                        }

                        Assert.GreaterOrEqual(stoneVp.VariantCount, 3, $"Expected >= 3 variants on '{worldPaths[p]}'");
                        stoneVp.ApplyRemainingState(8, 8);
                        for (int sv = 0; sv < stoneVp.VariantCount; sv++)
                        {
                            int sResolved = stoneVp.ApplyVariant(sv);
                            Assert.AreEqual(sv, sResolved, $"Stone ApplyVariant({sv}) mismatch on '{worldPaths[p]}'");
                            for (int sk = 0; sk < stoneVp.VariantCount; sk++)
                            {
                                Assert.IsNotNull(stoneVp.variantOverlays[sk], $"Null stone variantOverlays[{sk}] on '{worldPaths[p]}'");
                                Assert.AreEqual(sk == sv, stoneVp.variantOverlays[sk].activeSelf, $"Stone variant {sk} active mismatch when {sv} active on '{worldPaths[p]}'");
                            }
                        }
                        stoneVp.ApplyRemainingState(0, 8);
                        Assert.IsFalse(stoneVp.activeBaseGroup.activeSelf, "Depleted deposit must still hide activeBaseGroup after variant toggles");
                    }

                    var propVp = inst.GetComponent<WorldPropVariantPrefab>();
                    if (propVp != null)
                    {
                        Assert.GreaterOrEqual(propVp.VariantCount, 3, $"Expected >= 3 variants on '{worldPaths[p]}'");
                        for (int pv = 0; pv < propVp.VariantCount; pv++)
                        {
                            int pResolved = propVp.ApplyVariant(pv);
                            Assert.AreEqual(pv, pResolved, $"Prop ApplyVariant({pv}) mismatch on '{worldPaths[p]}'");
                            for (int pk = 0; pk < propVp.VariantCount; pk++)
                            {
                                Assert.IsNotNull(propVp.variantRoots[pk], $"Null prop variantRoots[{pk}] on '{worldPaths[p]}'");
                                Assert.AreEqual(pk == pv, propVp.variantRoots[pk].activeSelf, $"Prop variant {pk} active mismatch when {pv} active on '{worldPaths[p]}'");
                            }
                        }
                    }

                    var treeVp = inst.GetComponent<TreeVisualPrefab>();
                    if (treeVp != null)
                    {
                        Assert.GreaterOrEqual(treeVp.VariantCount, 4, $"Expected >= 4 variants on '{worldPaths[p]}'");
                        for (int v = 0; v < treeVp.VariantCount; v++)
                        {
                            int resolved = treeVp.ApplyVariant(v);
                            Assert.AreEqual(v, resolved, $"ApplyVariant({v}) mismatch on '{worldPaths[p]}'");
                            Assert.AreEqual(v, treeVp.ActiveVariantIndex, $"ActiveVariantIndex mismatch on '{worldPaths[p]}'");
                            for (int k = 0; k < treeVp.VariantCount; k++)
                            {
                                Assert.IsNotNull(treeVp.variantRoots[k], $"Null variantRoots[{k}] on '{worldPaths[p]}'");
                                Assert.AreEqual(k == v, treeVp.variantRoots[k].activeSelf, $"Variant {k} active state mismatch when {v} active on '{worldPaths[p]}'");
                            }
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }
        }

        [Test]
        public void FertileFieldNode_BuildsGrounded3DSoil_ConformingToSlope_NoChildColliders()
        {
            var worldGo = new GameObject("TestWorld_Fertile3D");
            try
            {
                var world = worldGo.AddComponent<DioramaWorldBuilder>();
                world.BuildWorld(4242, 4);

                Assert.GreaterOrEqual(world.FertileFields.Count, 4, "Expected 4 FertileFields in 4P world");
                for (int i = 0; i < world.FertileFields.Count; i++)
                {
                    FertileFieldNode field = world.FertileFields[i];
                    Assert.IsNotNull(field);

                    Collider[] cols = field.GetComponentsInChildren<Collider>(true);
                    Assert.AreEqual(1, cols.Length, $"FertileField {i} should only have its single root interaction collider");
                    Assert.AreEqual(field.gameObject, cols[0].gameObject);

                    Transform soilTf = field.transform.Find("SoilBed");
                    Assert.IsNotNull(soilTf, $"FertileField {i} missing SoilBed");
                    MeshFilter soilMf = soilTf.GetComponent<MeshFilter>();
                    Assert.IsNotNull(soilMf);
                    Assert.IsNotNull(soilMf.sharedMesh);
                    Assert.GreaterOrEqual(soilMf.sharedMesh.bounds.size.y, 0.45f,
                        $"SoilBed on FertileField {i} must be solid 3D terrain-conforming geometry, not a flat quad");

                    Vector3[] verts = soilMf.sharedMesh.vertices;
                    float minVertWorldY = float.MaxValue;
                    float maxVertWorldY = float.MinValue;
                    float minGroundY = float.MaxValue;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 wp = soilTf.TransformPoint(verts[v]);
                        if (wp.y < minVertWorldY) minVertWorldY = wp.y;
                        if (wp.y > maxVertWorldY) maxVertWorldY = wp.y;
                        float gy = world.SampleHeight(wp.x, wp.z);
                        if (gy < minGroundY) minGroundY = gy;
                    }

                    Assert.LessOrEqual(minVertWorldY, minGroundY - 0.35f,
                        $"SoilBed embankment skirt on FertileField {i} must extend cleanly below local hillside");
                    Assert.GreaterOrEqual(maxVertWorldY, field.transform.position.y + 0.08f,
                        $"SoilBed furrowed crown on FertileField {i} must rise naturally above terrain");

                    // Static props + fence posts/rails combine into StaticBatch_Wood etc.; verify zero Renderers missing materials
                    Renderer[] renderers = field.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Material[] mats = renderers[r].sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Assert.IsNotNull(mats[m]);
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(worldGo);
            }
        }
    }
}
