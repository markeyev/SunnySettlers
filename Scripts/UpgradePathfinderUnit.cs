using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;

/// <summary>
/// Out-of-Assets upgrade script giving Pathfinder.prefab a distinct Explorer silhouette & palette:
/// wide-brimmed leather hat + compass pin, warm cream-parchment coat + diagonal bandolier,
/// structured leather pack with bedroll & map scrolls, and a taller lantern-and-pennant guide staff.
/// Run via: unity command --project-path SunnySettlers script run --file Scripts/UpgradePathfinderUnit.cs --entry UpgradePathfinderUnit.Apply
/// </summary>
public static class UpgradePathfinderUnit
{
    private const string PrefabPath = "Assets/Resources/Prefabs/Units/Pathfinder.prefab";
    private const string MeshFolder = "Assets/Art/Units/Pathfinder/Meshes";

    public static string Apply()
    {
        var allMats = LoadPersistedMaterials();
        Material leatherMat = RequireMat(allMats, "M_LeatherTanned_");
        Material darkLeatherMat = RequireMat(allMats, "M_TurnshoeBoot_");
        Material parchmentMat = RequireMat(allMats, "M_ScoutMap_");
        Material scrollMat = RequireMat(allMats, "M_ScoutScroll_");
        Material factionMat = RequireMat(allMats, "M_Unit_Pathfinder_Cowl_Blue");
        Material darkWoodMat = RequireMat(allMats, "M_DarkWood_");
        Material brassMat = RequireMat(allMats, "M_BrassGold_");
        Material goldMat = RequireMat(allMats, "M_Gold_");
        Material ironMat = RequireMat(allMats, "M_IronForged_");
        Material glowMat = RequireMat(allMats, "M_WindowWarm_");
        Material redBandMat = RequireMat(allMats, "M_ShutterRed_");
        Material greenBandMat = RequireMat(allMats, "M_ShutterGreen_");

        EnsureFolderTree(MeshFolder);
        Mesh brimHatMesh = PersistOrLoadMesh("Upgrade_ExplorerHatBrim", () => MedievalUnitMeshFactory.CreateStrawHarvestHatMesh(0.27f, 0.14f));
        Mesh staffPennantMesh = PersistOrLoadMesh("Upgrade_StaffPennant", () => MedievalBuildingMeshFactory.CreateWavingPennantMesh(0.28f, 0.12f, true));
        AssetDatabase.SaveAssets();

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            throw new InvalidOperationException($"Could not load prefab at {PrefabPath}");
        }

        try
        {
            Transform torso = root.transform.Find("BodyPivot/Torso");
            Transform head = root.transform.Find("BodyPivot/Torso/Head");
            Transform staffObj = root.transform.Find("BodyPivot/Torso/LeftArm/WalkingStaffObj");
            Transform spyglassObj = root.transform.Find("BodyPivot/Torso/RightArm/SpyglassObj");
            if (torso == null || head == null || staffObj == null || spyglassObj == null)
            {
                throw new InvalidOperationException("Pathfinder prefab is missing expected ToyUnitRig hierarchy nodes.");
            }

            // 1. Head: swap green pointy bycocket + feather for wide-brimmed leather explorer hat + faction band + brass compass badge
            DestroyChildIfExists(head, "ScoutHat");
            DestroyChildIfExists(head, "ScoutPlume");
            DestroyChildIfExists(head, "ExplorerHat");

            var hat = new GameObject("ExplorerHat").transform;
            hat.SetParent(head, false);
            CreateMeshPart(hat, "ExplorerHatBrim", brimHatMesh, new Vector3(0f, 0.205f, -0.01f), Quaternion.Euler(-7f, 0f, 0f), leatherMat, new Vector3(1.06f, 1.05f, 1.06f));
            GameObject hatBand = AddPrimitive(hat, PrimitiveType.Cylinder, "ExplorerHatBand", new Vector3(0f, 0.244f, -0.01f), new Vector3(0.266f, 0.024f, 0.266f), new Vector3(-7f, 0f, 0f), factionMat);
            ProceduralMeshCombiner.SetShadowMode(hatBand, ShadowCastingMode.Off, false);
            AddPrimitive(hat, PrimitiveType.Cylinder, "HatCompassRim", new Vector3(0f, 0.252f, 0.130f), new Vector3(0.056f, 0.014f, 0.056f), new Vector3(83f, 0f, 0f), goldMat);
            AddPrimitive(hat, PrimitiveType.Cylinder, "HatCompassFace", new Vector3(0f, 0.252f, 0.137f), new Vector3(0.036f, 0.008f, 0.036f), new Vector3(83f, 0f, 0f), darkLeatherMat);

            // 2. Torso: remove Hunter-like green cloak & old satchel, apply warm parchment coat + faction neckerchief + bandolier + explorer rucksack
            DestroyChildIfExists(torso, "ScoutCloak");
            DestroyChildIfExists(torso, "TrailSatchel");
            DestroyChildIfExists(torso, "MapScroll");
            DestroyChildIfExists(torso, "ExplorerBandolier");
            DestroyChildIfExists(torso, "ExplorerPack");

            Transform tunicT = torso.Find("Tunic");
            if (tunicT != null)
            {
                Renderer tunicR = tunicT.GetComponent<Renderer>();
                if (tunicR != null) tunicR.sharedMaterial = parchmentMat;
            }

            Transform cowlT = torso.Find("NeckCowl");
            if (cowlT != null)
            {
                Renderer cowlR = cowlT.GetComponent<Renderer>();
                if (cowlR != null) cowlR.sharedMaterial = factionMat;
            }

            // Diagonal chest bandolier + brass compass medallion
            var bandolier = new GameObject("ExplorerBandolier").transform;
            bandolier.SetParent(torso, false);
            AddPrimitive(bandolier, PrimitiveType.Cube, "ChestStrapFront", new Vector3(0f, 0.29f, 0.130f), new Vector3(0.052f, 0.42f, 0.025f), new Vector3(0f, 0f, -38f), leatherMat);
            AddPrimitive(bandolier, PrimitiveType.Cube, "ShoulderStrapTop", new Vector3(0.11f, 0.455f, 0f), new Vector3(0.052f, 0.025f, 0.26f), new Vector3(0f, 0f, -12f), leatherMat);
            AddPrimitive(bandolier, PrimitiveType.Cylinder, "ChestCompassMedallion", new Vector3(-0.06f, 0.25f, 0.145f), new Vector3(0.072f, 0.016f, 0.072f), new Vector3(90f, 0f, 0f), goldMat);

            // Structured explorer rucksack + rolled bedroll + angled map scrolls
            var pack = new GameObject("ExplorerPack").transform;
            pack.SetParent(torso, false);
            pack.localPosition = new Vector3(0f, 0.24f, -0.17f);
            AddPrimitive(pack, PrimitiveType.Cube, "RucksackBody", Vector3.zero, new Vector3(0.24f, 0.27f, 0.13f), Vector3.zero, darkLeatherMat);
            AddPrimitive(pack, PrimitiveType.Cube, "RucksackFlap", new Vector3(0f, 0.075f, -0.015f), new Vector3(0.25f, 0.13f, 0.135f), new Vector3(8f, 0f, 0f), leatherMat);
            AddPrimitive(pack, PrimitiveType.Cube, "BuckleL", new Vector3(-0.07f, 0.015f, -0.08f), new Vector3(0.032f, 0.042f, 0.018f), Vector3.zero, brassMat);
            AddPrimitive(pack, PrimitiveType.Cube, "BuckleR", new Vector3(0.07f, 0.015f, -0.08f), new Vector3(0.032f, 0.042f, 0.018f), Vector3.zero, brassMat);

            // Rolled cream canvas bedroll strapped across top of rucksack
            AddPrimitive(pack, PrimitiveType.Cylinder, "Bedroll", new Vector3(0f, 0.175f, -0.01f), new Vector3(0.092f, 0.145f, 0.092f), new Vector3(0f, 0f, 90f), parchmentMat);
            AddPrimitive(pack, PrimitiveType.Cylinder, "BedrollStrapL", new Vector3(-0.075f, 0.175f, -0.01f), new Vector3(0.098f, 0.014f, 0.098f), new Vector3(0f, 0f, 90f), darkLeatherMat);
            AddPrimitive(pack, PrimitiveType.Cylinder, "BedrollStrapR", new Vector3(0.075f, 0.175f, -0.01f), new Vector3(0.098f, 0.014f, 0.098f), new Vector3(0f, 0f, 90f), darkLeatherMat);

            // Two angled map scrolls protruding from pack side
            AddScrollTube(pack, "PackScrollA", new Vector3(0.11f, 0.19f, 0.02f), new Vector3(-16f, 0f, -28f), 0.13f, scrollMat, redBandMat);
            AddScrollTube(pack, "PackScrollB", new Vector3(0.06f, 0.21f, 0.04f), new Vector3(-22f, 12f, -14f), 0.11f, scrollMat, greenBandMat);

            // 3. Left Hand: rebuild WalkingStaffObj as tall Explorer's Lantern Guide-Staff + mini faction pennant
            for (int i = staffObj.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(staffObj.GetChild(i).gameObject);
            }
            staffObj.localPosition = new Vector3(0f, -0.295f, 0.065f);
            staffObj.localRotation = Quaternion.Euler(10f, 0f, 0f);

            AddPrimitive(staffObj, PrimitiveType.Cylinder, "GuideStaffShaft", new Vector3(0f, 0.30f, 0f), new Vector3(0.038f, 0.68f, 0.038f), Vector3.zero, darkWoodMat);
            AddPrimitive(staffObj, PrimitiveType.Cylinder, "StaffIronFerrule", new Vector3(0f, -0.36f, 0f), new Vector3(0.046f, 0.06f, 0.046f), Vector3.zero, ironMat);
            AddPrimitive(staffObj, PrimitiveType.Cylinder, "StaffLeatherGrip", new Vector3(0f, 0.02f, 0f), new Vector3(0.044f, 0.09f, 0.044f), Vector3.zero, leatherMat);

            // Forged iron lantern crook & glowing trail lantern
            AddPrimitive(staffObj, PrimitiveType.Cube, "LanternHookPost", new Vector3(0f, 0.99f, 0f), new Vector3(0.032f, 0.08f, 0.032f), Vector3.zero, ironMat);
            AddPrimitive(staffObj, PrimitiveType.Cube, "LanternHookArm", new Vector3(0f, 1.02f, 0.055f), new Vector3(0.028f, 0.028f, 0.12f), new Vector3(12f, 0f, 0f), ironMat);
            AddPrimitive(staffObj, PrimitiveType.Cylinder, "LanternChain", new Vector3(0f, 0.96f, 0.10f), new Vector3(0.012f, 0.04f, 0.012f), Vector3.zero, ironMat);
            AddPrimitive(staffObj, PrimitiveType.Cube, "LanternCap", new Vector3(0f, 0.915f, 0.10f), new Vector3(0.095f, 0.028f, 0.095f), Vector3.zero, ironMat);
            GameObject lanternGlass = AddPrimitive(staffObj, PrimitiveType.Cube, "LanternGlow", new Vector3(0f, 0.855f, 0.10f), new Vector3(0.068f, 0.09f, 0.068f), Vector3.zero, glowMat);
            ProceduralMeshCombiner.SetShadowMode(lanternGlass, ShadowCastingMode.Off, false);
            AddPrimitive(staffObj, PrimitiveType.Cube, "LanternBase", new Vector3(0f, 0.80f, 0.10f), new Vector3(0.09f, 0.024f, 0.09f), Vector3.zero, ironMat);

            // Mini faction pennant fluttering below lantern hook
            CreateMeshPart(staffObj, "StaffPennant", staffPennantMesh, new Vector3(0f, 0.78f, -0.015f), Quaternion.Euler(0f, 90f, 0f), factionMat);

            // 4. Right Hand Spyglass: slightly bolder brass silhouette
            spyglassObj.localScale = new Vector3(1.15f, 1.15f, 1.15f);

            var vp = root.GetComponent<UnitVisualPrefab>();
            if (vp != null) vp.factionTintSlots = null;
            UnitAssetBaker.PrepareInstanceForPrefabSave(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        BuildingAssetWorkbench.LoadUnitOnWorkbench(UnitType.Pathfinder);
        SpawnCompareHunter();
        FrameBothUnits();
        SceneView.RepaintAll();
        return BuildingAssetWorkbench.GetActiveAssetSummary();
    }

    private static void SpawnCompareHunter()
    {
        GameObject scaleRef = GameObject.Find("ScaleRef_Settler");
        if (scaleRef != null) scaleRef.transform.position = new Vector3(2.4f, 0f, 0f);

        GameObject existing = GameObject.Find("Compare_Hunter");
        if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

        var compareGo = new GameObject("Compare_Hunter");
        compareGo.transform.position = new Vector3(0.90f, 0f, 0f);
        compareGo.transform.rotation = Quaternion.Euler(0f, -12f, 0f);
        ToyUnitFactory.Build(UnitType.Hunter, Faction.Blue, compareGo.transform, preferPrefab: false, combineJoints: false);
    }

    private static void FrameBothUnits()
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0)
        {
            view = SceneView.sceneViews[0] as SceneView;
        }
        if (view == null) return;
        view.LookAtDirect(new Vector3(0.42f, 0.72f, 0f), Quaternion.Euler(18f, 165f, 0f), 2.35f);
        view.Repaint();
    }

    private static void AddScrollTube(Transform parent, string name, Vector3 pos, Vector3 euler, float halfLength, Material scrollMat, Material bandMat)
    {
        var tube = new GameObject(name).transform;
        tube.SetParent(parent, false);
        tube.localPosition = pos;
        tube.localRotation = Quaternion.Euler(euler);
        AddPrimitive(tube, PrimitiveType.Cylinder, "Scroll", Vector3.zero, new Vector3(0.044f, halfLength, 0.044f), Vector3.zero, scrollMat);
        AddPrimitive(tube, PrimitiveType.Cylinder, "Band", Vector3.zero, new Vector3(0.049f, 0.016f, 0.049f), Vector3.zero, bandMat);
    }

    private static void DestroyChildIfExists(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
    }

    private static Dictionary<string, Material> LoadPersistedMaterials()
    {
        var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Art/Materials" });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
            {
                map[Path.GetFileNameWithoutExtension(path)] = mat;
            }
        }
        return map;
    }

    private static Material RequireMat(Dictionary<string, Material> map, string prefix)
    {
        foreach (var kv in map)
        {
            if (kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return kv.Value;
            }
        }
        throw new InvalidOperationException($"Missing persisted material with prefix '{prefix}' in Assets/Art/Materials/");
    }

    private static Mesh PersistOrLoadMesh(string name, Func<Mesh> factory)
    {
        string path = $"{MeshFolder}/{name}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        Mesh mesh = factory();
        Mesh copy = UnityEngine.Object.Instantiate(mesh);
        copy.name = name;
        AssetDatabase.CreateAsset(copy, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    private static GameObject AddPrimitive(
        Transform parent,
        PrimitiveType primitive,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Vector3 localEuler,
        Material material)
    {
        GameObject go = GameObject.CreatePrimitive(primitive);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.transform.localRotation = Quaternion.Euler(localEuler);

        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);

        Renderer r = go.GetComponent<Renderer>();
        if (r != null && material != null) r.sharedMaterial = material;
        return go;
    }

    private static GameObject CreateMeshPart(
        Transform parent,
        string name,
        Mesh mesh,
        Vector3 localPos,
        Quaternion localRot,
        Material material,
        Vector3? localScale = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        if (localScale.HasValue) go.transform.localScale = localScale.Value;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static void EnsureFolderTree(string assetFolderPath)
    {
        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
