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
/// Out-of-Assets upgrade script for PathfinderLodge.prefab's Lookout Tower and Cartography Station.
/// Run via: unity command --project-path SunnySettlers script run --file Scripts/UpgradePathfinderLodge.cs --entry UpgradePathfinderLodge.Apply
/// </summary>
public static class UpgradePathfinderLodge
{
    private const string PrefabPath = "Assets/Resources/Prefabs/Buildings/PathfinderLodge.prefab";
    private const string MeshFolder = "Assets/Art/Buildings/PathfinderLodge/Meshes";

    public static string Apply()
    {
        var materials = LoadPersistedMaterials();
        Material timberMat = RequireMat(materials, "M_OakBeamDark_");
        Material plankMat = RequireMat(materials, "M_OakPlankWarm_");
        Material logMat = RequireMat(materials, "M_ScoutLogs_");
        Material roofMat = RequireMat(materials, "M_ScoutRoof_");
        Material canopyMat = RequireMat(materials, "M_ScoutCanopy_");
        Material parchmentMat = RequireMat(materials, "M_ScoutMap_");
        Material brassMat = RequireMat(materials, "M_BrassGear_");
        Material ironMat = RequireMat(materials, "M_IronForged_");
        Material goldMat = RequireMat(materials, "M_Gold_");
        Material winMat = RequireMat(materials, "M_WindowWarm_");
        Material bannerMat = RequireMat(materials, "M_Banner_Blue");
        Material darkShadowMat = RequireMat(materials, "M_DoorShadow_");
        Material shutterGreenMat = RequireMat(materials, "M_ShutterGreen_");
        Material shutterRedMat = RequireMat(materials, "M_ShutterRed_");

        EnsureFolderTree(MeshFolder);

        Mesh postMesh = PersistOrLoadMesh("Upgrade_TowerPost", () => MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.14f, 2.74f, 0.14f, 0.022f));
        Mesh footingMesh = PersistOrLoadMesh("Upgrade_TowerFooting", () => MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.24f, 0.20f, 0.24f, 0.03f));
        Mesh spireRoofMesh = PersistOrLoadMesh("Upgrade_LookoutRoof", () => MedievalBuildingMeshFactory.CreatePyramidalSpireMesh(1.60f, 1.60f, 0.78f, 4, 0.14f));
        Mesh shieldMesh = PersistOrLoadMesh("Upgrade_TowerShield", () => MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.40f, 0.46f, 0.055f));
        AssetDatabase.SaveAssets();

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            throw new InvalidOperationException($"Could not load prefab at {PrefabPath}");
        }

        try
        {
            Transform stage3 = root.transform.Find("Stage3_Complete");
            if (stage3 == null)
            {
                throw new InvalidOperationException("PathfinderLodge prefab missing Stage3_Complete");
            }

            RemoveOldTowerAndTable(stage3);

            BuildLookoutTower(
                stage3,
                postMesh,
                footingMesh,
                spireRoofMesh,
                shieldMesh,
                timberMat,
                plankMat,
                logMat,
                roofMat,
                brassMat,
                ironMat,
                goldMat,
                winMat,
                bannerMat,
                darkShadowMat);

            BuildCartographyStation(
                stage3,
                timberMat,
                plankMat,
                canopyMat,
                parchmentMat,
                brassMat,
                ironMat,
                goldMat,
                darkShadowMat,
                shutterGreenMat,
                shutterRedMat);

            RepositionFlagpole(stage3, new Vector3(0.96f, 0f, 0.24f));

            BuildingAssetBaker.PrepareInstanceForPrefabSave(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        BuildingAssetWorkbench.LoadBuildingOnWorkbench(BuildingType.PathfinderLodge);
        FrameTowerAndTable();
        SceneView.RepaintAll();
        return BuildingAssetWorkbench.GetActiveBuildingSummary();
    }

    private static void RemoveOldTowerAndTable(Transform stage3)
    {
        var toDelete = new List<GameObject>();
        for (int i = 0; i < stage3.childCount; i++)
        {
            Transform child = stage3.GetChild(i);
            string n = child.name;
            if (n.StartsWith("LookoutStilt_", StringComparison.Ordinal)
                || n == "LookoutDeck"
                || n == "RailN" || n == "RailS" || n == "RailE" || n == "RailW"
                || n == "LookoutRoof"
                || n == "LadderL" || n == "LadderR"
                || n.StartsWith("LadderRung_", StringComparison.Ordinal)
                || n == "ParapetSpyglass"
                || n == "MapTableTop" || n == "MapTableLegs"
                || n == "MapSheet" || n == "MapCompass"
                || n == "LookoutTower"
                || n == "CartographyStation")
            {
                toDelete.Add(child.gameObject);
            }
        }

        for (int i = 0; i < toDelete.Count; i++)
        {
            UnityEngine.Object.DestroyImmediate(toDelete[i]);
        }
    }

    private static void BuildLookoutTower(
        Transform stage3,
        Mesh postMesh,
        Mesh footingMesh,
        Mesh spireRoofMesh,
        Mesh shieldMesh,
        Material timberMat,
        Material plankMat,
        Material logMat,
        Material roofMat,
        Material brassMat,
        Material ironMat,
        Material goldMat,
        Material winMat,
        Material bannerMat,
        Material darkShadowMat)
    {
        var towerGo = new GameObject("LookoutTower");
        Transform t = towerGo.transform;
        t.SetParent(stage3, false);
        t.localPosition = new Vector3(0.96f, 0f, 0.24f);

        const float postOffset = 0.46f;
        const float deckY = 1.64f;
        const float deckSize = 1.34f;
        const float halfDeck = deckSize * 0.5f;

        // 4 corner footings, iron collars, and beveled corner posts
        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iz = -1; iz <= 1; iz += 2)
            {
                float px = ix * postOffset;
                float pz = iz * postOffset;
                CreateMeshPart(t, $"Footing_{ix}_{iz}", footingMesh, new Vector3(px, 0.10f, pz), Quaternion.identity, timberMat);
                AddPrimitive(t, PrimitiveType.Cube, $"BaseCollar_{ix}_{iz}", new Vector3(px, 0.22f, pz), new Vector3(0.18f, 0.055f, 0.18f), Vector3.zero, ironMat);
                CreateMeshPart(t, $"CornerPost_{ix}_{iz}", postMesh, new Vector3(px, 1.41f, pz), Quaternion.identity, timberMat);
                AddPrimitive(t, PrimitiveType.Cube, $"MidStrap_{ix}_{iz}", new Vector3(px, 0.88f, pz), new Vector3(0.165f, 0.045f, 0.165f), Vector3.zero, ironMat);
                AddPrimitive(t, PrimitiveType.Cube, $"DeckStrap_{ix}_{iz}", new Vector3(px, 1.59f, pz), new Vector3(0.165f, 0.05f, 0.165f), Vector3.zero, ironMat);
            }
        }

        // Ground cross-sill beams (N, E, W; front S kept open for ladder approach)
        AddPrimitive(t, PrimitiveType.Cube, "GroundSillN", new Vector3(0f, 0.08f, postOffset), new Vector3(postOffset * 2f - 0.14f, 0.11f, 0.11f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "GroundSillE", new Vector3(postOffset, 0.08f, 0f), new Vector3(0.11f, 0.11f, postOffset * 2f - 0.14f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "GroundSillW", new Vector3(-postOffset, 0.08f, 0f), new Vector3(0.11f, 0.11f, postOffset * 2f - 0.14f), Vector3.zero, timberMat);

        // Mid-height horizontal tie girts (N, E, W)
        AddPrimitive(t, PrimitiveType.Cube, "MidGirtN", new Vector3(0f, 0.88f, postOffset), new Vector3(postOffset * 2f - 0.12f, 0.09f, 0.09f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "MidGirtE", new Vector3(postOffset, 0.88f, 0f), new Vector3(0.09f, 0.09f, postOffset * 2f - 0.12f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "MidGirtW", new Vector3(-postOffset, 0.88f, 0f), new Vector3(0.09f, 0.09f, postOffset * 2f - 0.12f), Vector3.zero, timberMat);

        // Lower bay X cross-braces on N, E, W (slightly offset along depth axis to prevent Z-fighting)
        AddXBracePair(t, "BraceN", new Vector3(0f, 0.48f, postOffset), Vector3.right, 0.78f, 0.72f, 0.06f, 0.022f, logMat);
        AddXBracePair(t, "BraceE", new Vector3(postOffset, 0.48f, 0f), Vector3.forward, 0.78f, 0.72f, 0.06f, 0.022f, logMat);
        AddXBracePair(t, "BraceW", new Vector3(-postOffset, 0.48f, 0f), Vector3.forward, 0.78f, 0.72f, 0.06f, 0.022f, logMat);

        // Under-deck joists + cantilevered knee-brace corbels
        AddPrimitive(t, PrimitiveType.Cube, "DeckJoistL", new Vector3(-0.34f, deckY - 0.08f, 0f), new Vector3(0.09f, 0.09f, deckSize - 0.10f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "DeckJoistC", new Vector3(0f, deckY - 0.08f, 0f), new Vector3(0.09f, 0.09f, deckSize - 0.10f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "DeckJoistR", new Vector3(0.34f, deckY - 0.08f, 0f), new Vector3(0.09f, 0.09f, deckSize - 0.10f), Vector3.zero, timberMat);

        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iz = -1; iz <= 1; iz += 2)
            {
                Vector3 bracePos = new Vector3(ix * (postOffset + 0.06f), deckY - 0.18f, iz * (postOffset + 0.06f));
                float yaw = Mathf.Atan2(ix, iz) * Mathf.Rad2Deg;
                AddPrimitive(t, PrimitiveType.Cube, $"DeckKnee_{ix}_{iz}", bracePos, new Vector3(0.075f, 0.34f, 0.075f), new Vector3(38f, yaw, 0f), timberMat);
            }
        }

        // Planked deck + perimeter oak fascia rim
        AddPrimitive(t, PrimitiveType.Cube, "DeckPlanks", new Vector3(0f, deckY, 0f), new Vector3(deckSize, 0.10f, deckSize), Vector3.zero, plankMat);
        AddPrimitive(t, PrimitiveType.Cube, "DeckFasciaN", new Vector3(0f, deckY - 0.015f, halfDeck + 0.02f), new Vector3(deckSize + 0.08f, 0.12f, 0.05f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "DeckFasciaS", new Vector3(0f, deckY - 0.015f, -halfDeck - 0.02f), new Vector3(deckSize + 0.08f, 0.12f, 0.05f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "DeckFasciaE", new Vector3(halfDeck + 0.02f, deckY - 0.015f, 0f), new Vector3(0.05f, 0.12f, deckSize), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "DeckFasciaW", new Vector3(-halfDeck - 0.02f, deckY - 0.015f, 0f), new Vector3(0.05f, 0.12f, deckSize), Vector3.zero, timberMat);

        // Sculpted timber parapet: wainscoting + balusters + top handrail (front-right left open for ladder)
        float wainY = deckY + 0.18f;
        float railTopY = deckY + 0.49f;
        float railPos = halfDeck - 0.04f;

        // North, East, West full sides
        AddParapetSide(t, "N", new Vector3(0f, 0f, railPos), Vector3.right, deckSize - 0.08f, wainY, deckY + 0.36f, railTopY, plankMat, timberMat, logMat);
        AddParapetSide(t, "E", new Vector3(railPos, 0f, 0f), Vector3.forward, deckSize - 0.08f, wainY, deckY + 0.36f, railTopY, plankMat, timberMat, logMat);
        AddParapetSide(t, "W", new Vector3(-railPos, 0f, 0f), Vector3.forward, deckSize - 0.08f, wainY, deckY + 0.36f, railTopY, plankMat, timberMat, logMat);

        // South front-left partial parapet (x from -0.63 to -0.02, leaving +0.02..+0.56 open for ladder)
        AddPrimitive(t, PrimitiveType.Cube, "WainscotS_L", new Vector3(-0.33f, wainY, -railPos), new Vector3(0.62f, 0.24f, 0.055f), Vector3.zero, plankMat);
        AddPrimitive(t, PrimitiveType.Cube, "BalusterS_0", new Vector3(-0.56f, deckY + 0.36f, -railPos), new Vector3(0.055f, 0.20f, 0.055f), Vector3.zero, logMat);
        AddPrimitive(t, PrimitiveType.Cube, "BalusterS_1", new Vector3(-0.32f, deckY + 0.36f, -railPos), new Vector3(0.055f, 0.20f, 0.055f), Vector3.zero, logMat);
        AddPrimitive(t, PrimitiveType.Cube, "BalusterS_2", new Vector3(-0.08f, deckY + 0.36f, -railPos), new Vector3(0.065f, 0.44f, 0.065f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "HandrailS_L", new Vector3(-0.33f, railTopY, -railPos), new Vector3(0.64f, 0.065f, 0.095f), Vector3.zero, timberMat);

        // Parapet corner iron brackets
        AddPrimitive(t, PrimitiveType.Cube, "ParapetBracketNW", new Vector3(-railPos, railTopY, railPos), new Vector3(0.11f, 0.075f, 0.11f), Vector3.zero, ironMat);
        AddPrimitive(t, PrimitiveType.Cube, "ParapetBracketNE", new Vector3(railPos, railTopY, railPos), new Vector3(0.11f, 0.075f, 0.11f), Vector3.zero, ironMat);
        AddPrimitive(t, PrimitiveType.Cube, "ParapetBracketSW", new Vector3(-railPos, railTopY, -railPos), new Vector3(0.11f, 0.075f, 0.11f), Vector3.zero, ironMat);
        AddPrimitive(t, PrimitiveType.Cube, "ParapetBracketSE", new Vector3(railPos, railTopY, -railPos), new Vector3(0.11f, 0.075f, 0.11f), Vector3.zero, ironMat);

        // Heraldic Scout Shield mounted on front-left parapet
        CreateMeshPart(t, "TowerShield", shieldMesh, new Vector3(-0.33f, deckY + 0.22f, -railPos - 0.055f), Quaternion.identity, bannerMat);

        // Mounted Brass Spyglass on swivel post + iron yoke at front-left rail
        Vector3 sgBase = new Vector3(-0.36f, railTopY + 0.02f, -railPos);
        AddPrimitive(t, PrimitiveType.Cylinder, "SpyglassPost", sgBase + Vector3.up * 0.07f, new Vector3(0.035f, 0.07f, 0.035f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "SpyglassYoke", sgBase + Vector3.up * 0.15f, new Vector3(0.085f, 0.045f, 0.055f), new Vector3(0f, 22f, 0f), ironMat);
        var sgPivot = new GameObject("SpyglassAssembly").transform;
        sgPivot.SetParent(t, false);
        sgPivot.localPosition = sgBase + Vector3.up * 0.19f;
        sgPivot.localRotation = Quaternion.Euler(-12f, -158f, 0f);
        AddPrimitive(sgPivot, PrimitiveType.Cylinder, "SpyglassTubeMain", new Vector3(0f, 0f, 0.02f), new Vector3(0.068f, 0.14f, 0.068f), new Vector3(90f, 0f, 0f), brassMat);
        AddPrimitive(sgPivot, PrimitiveType.Cylinder, "SpyglassTubeMid", new Vector3(0f, 0f, 0.18f), new Vector3(0.052f, 0.09f, 0.052f), new Vector3(90f, 0f, 0f), goldMat);
        AddPrimitive(sgPivot, PrimitiveType.Cylinder, "SpyglassObjectiveRim", new Vector3(0f, 0f, -0.13f), new Vector3(0.082f, 0.028f, 0.082f), new Vector3(90f, 0f, 0f), ironMat);
        AddPrimitive(sgPivot, PrimitiveType.Cylinder, "SpyglassLens", new Vector3(0f, 0f, -0.155f), new Vector3(0.062f, 0.008f, 0.062f), new Vector3(90f, 0f, 0f), darkShadowMat);

        // Crafted angled wooden ladder on front-right ascending to open deck bay (x = +0.26)
        const float ladX = 0.26f;
        Vector3 ladBot = new Vector3(ladX, 0.02f, -0.94f);
        Vector3 ladTop = new Vector3(ladX, deckY + 0.08f, -halfDeck + 0.02f);
        Vector3 ladDir = (ladTop - ladBot).normalized;
        float ladLen = Vector3.Distance(ladBot, ladTop);
        Quaternion ladRot = Quaternion.FromToRotation(Vector3.up, ladDir);
        Vector3 ladMid = (ladBot + ladTop) * 0.5f;

        AddPrimitive(t, PrimitiveType.Cube, "LadderRailL", ladMid + new Vector3(-0.17f, 0f, 0f), new Vector3(0.055f, ladLen, 0.07f), ladRot.eulerAngles, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "LadderRailR", ladMid + new Vector3(0.17f, 0f, 0f), new Vector3(0.055f, ladLen, 0.07f), ladRot.eulerAngles, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "LadderShoeL", ladBot + new Vector3(-0.17f, 0.04f, 0f), new Vector3(0.08f, 0.08f, 0.10f), Vector3.zero, ironMat);
        AddPrimitive(t, PrimitiveType.Cube, "LadderShoeR", ladBot + new Vector3(0.17f, 0.04f, 0f), new Vector3(0.08f, 0.08f, 0.10f), Vector3.zero, ironMat);
        AddPrimitive(t, PrimitiveType.Cube, "LadderHookL", ladTop + new Vector3(-0.17f, 0.02f, 0.03f), new Vector3(0.07f, 0.08f, 0.10f), Vector3.zero, ironMat);
        AddPrimitive(t, PrimitiveType.Cube, "LadderHookR", ladTop + new Vector3(0.17f, 0.02f, 0.03f), new Vector3(0.07f, 0.08f, 0.10f), Vector3.zero, ironMat);
        for (int r = 0; r < 6; r++)
        {
            float frac = (r + 0.8f) / 6.6f;
            Vector3 rungPos = Vector3.Lerp(ladBot, ladTop, frac);
            AddPrimitive(t, PrimitiveType.Cube, $"LadderRung_{r}", rungPos, new Vector3(0.34f, 0.045f, 0.055f), ladRot.eulerAngles, plankMat);
        }

        // Upper eave tie-beams + 4 diagonal eave braces + pyramidal cedar roof + finial
        const float eaveY = 2.68f;
        AddPrimitive(t, PrimitiveType.Cube, "EaveBeamN", new Vector3(0f, eaveY, postOffset), new Vector3(postOffset * 2f + 0.18f, 0.11f, 0.11f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "EaveBeamS", new Vector3(0f, eaveY, -postOffset), new Vector3(postOffset * 2f + 0.18f, 0.11f, 0.11f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "EaveBeamE", new Vector3(postOffset, eaveY, 0f), new Vector3(0.11f, 0.11f, postOffset * 2f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Cube, "EaveBeamW", new Vector3(-postOffset, eaveY, 0f), new Vector3(0.11f, 0.11f, postOffset * 2f), Vector3.zero, timberMat);

        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iz = -1; iz <= 1; iz += 2)
            {
                AddPrimitive(t, PrimitiveType.Cube, $"EaveBraceX_{ix}_{iz}", new Vector3(ix * (postOffset - 0.14f), eaveY - 0.14f, iz * postOffset), new Vector3(0.065f, 0.30f, 0.065f), new Vector3(0f, 0f, ix * -42f), timberMat);
                AddPrimitive(t, PrimitiveType.Cube, $"EaveBraceZ_{ix}_{iz}", new Vector3(ix * postOffset, eaveY - 0.14f, iz * (postOffset - 0.14f)), new Vector3(0.065f, 0.30f, 0.065f), new Vector3(iz * 42f, 0f, 0f), timberMat);
            }
        }

        CreateMeshPart(t, "LookoutRoof", spireRoofMesh, new Vector3(0f, eaveY, 0f), Quaternion.identity, roofMat);
        AddPrimitive(t, PrimitiveType.Cylinder, "RoofFinialCollar", new Vector3(0f, eaveY + 0.76f, 0f), new Vector3(0.14f, 0.06f, 0.14f), Vector3.zero, timberMat);
        AddPrimitive(t, PrimitiveType.Sphere, "RoofFinialTip", new Vector3(0f, eaveY + 0.87f, 0f), new Vector3(0.15f, 0.15f, 0.15f), Vector3.zero, brassMat);

        // Hanging trail lantern suspended from front-left eave bracket
        Vector3 lPos = new Vector3(-0.62f, eaveY - 0.10f, -0.60f);
        AddPrimitive(t, PrimitiveType.Cube, "LanternArm", lPos + new Vector3(0.10f, 0.08f, 0.08f), new Vector3(0.045f, 0.045f, 0.24f), new Vector3(0f, 45f, 0f), ironMat);
        AddPrimitive(t, PrimitiveType.Cylinder, "LanternChain", lPos + new Vector3(0f, 0.01f, 0f), new Vector3(0.02f, 0.07f, 0.02f), Vector3.zero, ironMat);
        AddPrimitive(t, PrimitiveType.Cube, "LanternCap", lPos + new Vector3(0f, -0.07f, 0f), new Vector3(0.16f, 0.045f, 0.16f), Vector3.zero, ironMat);
        GameObject glass = AddPrimitive(t, PrimitiveType.Cube, "LanternGlow", lPos + new Vector3(0f, -0.15f, 0f), new Vector3(0.11f, 0.13f, 0.11f), Vector3.zero, winMat);
        ProceduralMeshCombiner.SetShadowMode(glass, ShadowCastingMode.Off, false);
        AddPrimitive(t, PrimitiveType.Cube, "LanternBase", lPos + new Vector3(0f, -0.23f, 0f), new Vector3(0.15f, 0.04f, 0.15f), Vector3.zero, ironMat);
    }

    private static void AddParapetSide(
        Transform parent,
        string tag,
        Vector3 centerXZ,
        Vector3 spanAxis,
        float spanLen,
        float wainY,
        float balY,
        float railTopY,
        Material plankMat,
        Material timberMat,
        Material logMat)
    {
        bool alongX = Mathf.Abs(spanAxis.x) > 0.5f;
        Vector3 wainScale = alongX ? new Vector3(spanLen, 0.24f, 0.055f) : new Vector3(0.055f, 0.24f, spanLen);
        Vector3 railScale = alongX ? new Vector3(spanLen + 0.04f, 0.065f, 0.095f) : new Vector3(0.095f, 0.065f, spanLen + 0.04f);

        AddPrimitive(parent, PrimitiveType.Cube, $"Wainscot_{tag}", new Vector3(centerXZ.x, wainY, centerXZ.z), wainScale, Vector3.zero, plankMat);
        AddPrimitive(parent, PrimitiveType.Cube, $"Handrail_{tag}", new Vector3(centerXZ.x, railTopY, centerXZ.z), railScale, Vector3.zero, timberMat);

        for (int b = -1; b <= 1; b++)
        {
            Vector3 bPos = centerXZ + spanAxis * (b * spanLen * 0.28f) + Vector3.up * balY;
            AddPrimitive(parent, PrimitiveType.Cube, $"Baluster_{tag}_{b + 1}", bPos, new Vector3(0.055f, 0.20f, 0.055f), Vector3.zero, logMat);
        }
    }

    private static void AddXBracePair(
        Transform parent,
        string name,
        Vector3 center,
        Vector3 spanAxis,
        float spanW,
        float spanH,
        float thickness,
        float depthOffset,
        Material mat)
    {
        float len = Mathf.Sqrt(spanW * spanW + spanH * spanH);
        float angle = Mathf.Atan2(spanW, spanH) * Mathf.Rad2Deg;
        bool alongX = Mathf.Abs(spanAxis.x) > 0.5f;
        Vector3 normal = alongX ? Vector3.forward : Vector3.right;

        Vector3 rotA = alongX ? new Vector3(0f, 0f, angle) : new Vector3(angle, 0f, 0f);
        Vector3 rotB = alongX ? new Vector3(0f, 0f, -angle) : new Vector3(-angle, 0f, 0f);

        AddPrimitive(parent, PrimitiveType.Cube, $"{name}_A", center + normal * depthOffset, new Vector3(thickness, len, thickness), rotA, mat);
        AddPrimitive(parent, PrimitiveType.Cube, $"{name}_B", center - normal * depthOffset, new Vector3(thickness, len, thickness), rotB, mat);
    }

    private static void BuildCartographyStation(
        Transform stage3,
        Material timberMat,
        Material plankMat,
        Material canopyMat,
        Material parchmentMat,
        Material brassMat,
        Material ironMat,
        Material goldMat,
        Material darkShadowMat,
        Material shutterGreenMat,
        Material shutterRedMat)
    {
        var stationGo = new GameObject("CartographyStation");
        Transform s = stationGo.transform;
        s.SetParent(stage3, false);
        s.localPosition = new Vector3(0.76f, 0f, -1.08f);
        s.localRotation = Quaternion.Euler(0f, -16f, 0f);

        // Timber trestle runners, splayed A-frame legs, stretcher beam & lower map-scroll shelf
        AddPrimitive(s, PrimitiveType.Cube, "FootRunnerL", new Vector3(-0.38f, 0.035f, 0f), new Vector3(0.085f, 0.07f, 0.56f), Vector3.zero, timberMat);
        AddPrimitive(s, PrimitiveType.Cube, "FootRunnerR", new Vector3(0.38f, 0.035f, 0f), new Vector3(0.085f, 0.07f, 0.56f), Vector3.zero, timberMat);
        AddPrimitive(s, PrimitiveType.Cube, "LowerStretcher", new Vector3(0f, 0.16f, 0f), new Vector3(0.80f, 0.06f, 0.07f), Vector3.zero, timberMat);
        AddPrimitive(s, PrimitiveType.Cube, "LowerShelf", new Vector3(0f, 0.205f, 0f), new Vector3(0.68f, 0.035f, 0.26f), Vector3.zero, plankMat);

        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iz = -1; iz <= 1; iz += 2)
            {
                AddPrimitive(s, PrimitiveType.Cube, $"TrestleLeg_{ix}_{iz}",
                    new Vector3(ix * 0.38f, 0.27f, iz * 0.14f),
                    new Vector3(0.065f, 0.48f, 0.065f),
                    new Vector3(iz * -18f, 0f, 0f),
                    timberMat);
            }
        }

        // Rolled map tubes stored on the lower shelf
        AddMapTube(s, "ShelfScrollA", new Vector3(-0.08f, 0.255f, 0.04f), new Vector3(0f, 8f, 90f), 0.24f, parchmentMat, shutterRedMat);
        AddMapTube(s, "ShelfScrollB", new Vector3(0.10f, 0.255f, -0.04f), new Vector3(0f, -12f, 90f), 0.22f, parchmentMat, shutterGreenMat);

        // Joined 3-plank tabletop + breadboard end cleats
        const float topY = 0.52f;
        AddPrimitive(s, PrimitiveType.Cube, "TablePlankFront", new Vector3(0f, topY, -0.19f), new Vector3(0.88f, 0.055f, 0.185f), Vector3.zero, plankMat);
        AddPrimitive(s, PrimitiveType.Cube, "TablePlankMid", new Vector3(0f, topY, 0f), new Vector3(0.88f, 0.055f, 0.185f), Vector3.zero, plankMat);
        AddPrimitive(s, PrimitiveType.Cube, "TablePlankBack", new Vector3(0f, topY, 0.19f), new Vector3(0.88f, 0.055f, 0.185f), Vector3.zero, plankMat);
        AddPrimitive(s, PrimitiveType.Cube, "TableCleatL", new Vector3(-0.46f, topY, 0f), new Vector3(0.065f, 0.06f, 0.60f), Vector3.zero, timberMat);
        AddPrimitive(s, PrimitiveType.Cube, "TableCleatR", new Vector3(0.46f, topY, 0f), new Vector3(0.065f, 0.06f, 0.60f), Vector3.zero, timberMat);

        // Unrolled parchment map scroll + edge rolls + brass compass/astrolabe + inkwell & quill + weight
        GameObject sheet = AddPrimitive(s, PrimitiveType.Cube, "MapScrollSheet", new Vector3(-0.04f, topY + 0.036f, 0f), new Vector3(0.64f, 0.016f, 0.42f), Vector3.zero, parchmentMat);
        ProceduralMeshCombiner.SetShadowMode(sheet, ShadowCastingMode.Off, true);
        AddPrimitive(s, PrimitiveType.Cylinder, "MapRollL", new Vector3(-0.36f, topY + 0.055f, 0f), new Vector3(0.055f, 0.22f, 0.055f), new Vector3(90f, 0f, 0f), parchmentMat);
        AddPrimitive(s, PrimitiveType.Cylinder, "MapRollR", new Vector3(0.28f, topY + 0.055f, 0f), new Vector3(0.055f, 0.22f, 0.055f), new Vector3(90f, 0f, 0f), parchmentMat);

        // Stepped brass compass
        Vector3 compPos = new Vector3(0.11f, topY + 0.052f, -0.06f);
        GameObject compRim = AddPrimitive(s, PrimitiveType.Cylinder, "CompassRim", compPos, new Vector3(0.13f, 0.014f, 0.13f), Vector3.zero, brassMat);
        GameObject compDial = AddPrimitive(s, PrimitiveType.Cylinder, "CompassDial", compPos + Vector3.up * 0.006f, new Vector3(0.095f, 0.012f, 0.095f), Vector3.zero, darkShadowMat);
        GameObject compNeedle = AddPrimitive(s, PrimitiveType.Cube, "CompassNeedle", compPos + Vector3.up * 0.016f, new Vector3(0.016f, 0.008f, 0.085f), new Vector3(0f, 34f, 0f), goldMat);
        ProceduralMeshCombiner.SetShadowMode(compRim, ShadowCastingMode.Off, false);
        ProceduralMeshCombiner.SetShadowMode(compDial, ShadowCastingMode.Off, false);
        ProceduralMeshCombiner.SetShadowMode(compNeedle, ShadowCastingMode.Off, false);

        // Inkwell, quill & brass paperweight
        AddPrimitive(s, PrimitiveType.Cylinder, "Inkwell", new Vector3(-0.24f, topY + 0.062f, -0.12f), new Vector3(0.055f, 0.038f, 0.055f), Vector3.zero, ironMat);
        AddPrimitive(s, PrimitiveType.Cube, "QuillFeather", new Vector3(-0.21f, topY + 0.13f, -0.10f), new Vector3(0.022f, 0.14f, 0.012f), new Vector3(14f, 12f, -28f), parchmentMat);
        AddPrimitive(s, PrimitiveType.Cylinder, "BrassWeight", new Vector3(-0.26f, topY + 0.062f, 0.13f), new Vector3(0.06f, 0.025f, 0.06f), Vector3.zero, brassMat);

        // 3-legged wooden scout stool tucked beside front-left of the table
        var stool = new GameObject("ScoutStool").transform;
        stool.SetParent(s, false);
        stool.localPosition = new Vector3(-0.56f, 0f, -0.22f);
        AddPrimitive(stool, PrimitiveType.Cylinder, "StoolSeat", new Vector3(0f, 0.30f, 0f), new Vector3(0.28f, 0.032f, 0.28f), Vector3.zero, plankMat);
        for (int i = 0; i < 3; i++)
        {
            float rad = (i * 120f + 20f) * Mathf.Deg2Rad;
            Vector3 legOff = new Vector3(Mathf.Cos(rad) * 0.10f, 0.145f, Mathf.Sin(rad) * 0.10f);
            Quaternion legRot = Quaternion.LookRotation(new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad))) * Quaternion.Euler(14f, 0f, 0f);
            AddPrimitive(stool, PrimitiveType.Cylinder, $"StoolLeg_{i}", legOff, new Vector3(0.042f, 0.155f, 0.042f), legRot.eulerAngles, timberMat);
        }

        // Compact sloped field canvas sun-awning over the map desk
        AddPrimitive(s, PrimitiveType.Cylinder, "AwningPoleL", new Vector3(-0.42f, 0.62f, 0.26f), new Vector3(0.042f, 0.62f, 0.042f), Vector3.zero, timberMat);
        AddPrimitive(s, PrimitiveType.Cylinder, "AwningPoleR", new Vector3(0.42f, 0.62f, 0.26f), new Vector3(0.042f, 0.62f, 0.042f), Vector3.zero, timberMat);
        AddPrimitive(s, PrimitiveType.Cylinder, "AwningRidge", new Vector3(0f, 1.24f, 0.26f), new Vector3(0.038f, 0.50f, 0.038f), new Vector3(0f, 0f, 90f), timberMat);
        AddPrimitive(s, PrimitiveType.Cube, "AwningBracketL", new Vector3(-0.42f, 1.15f, 0.08f), new Vector3(0.045f, 0.045f, 0.38f), new Vector3(14f, 0f, 0f), timberMat);
        AddPrimitive(s, PrimitiveType.Cube, "AwningBracketR", new Vector3(0.42f, 1.15f, 0.08f), new Vector3(0.045f, 0.045f, 0.38f), new Vector3(14f, 0f, 0f), timberMat);
        AddPrimitive(s, PrimitiveType.Cube, "AwningCanopy", new Vector3(0f, 1.17f, -0.02f), new Vector3(1.04f, 0.035f, 0.66f), new Vector3(14f, 0f, 0f), canopyMat);
        AddPrimitive(s, PrimitiveType.Cube, "AwningValanceF", new Vector3(0f, 1.04f, -0.34f), new Vector3(1.04f, 0.11f, 0.025f), Vector3.zero, canopyMat);
        AddPrimitive(s, PrimitiveType.Cube, "AwningValanceB", new Vector3(0f, 1.20f, 0.29f), new Vector3(1.04f, 0.09f, 0.025f), Vector3.zero, canopyMat);
    }

    private static void AddMapTube(Transform parent, string name, Vector3 pos, Vector3 euler, float halfLength, Material parchmentMat, Material tieMat)
    {
        var tube = new GameObject(name).transform;
        tube.SetParent(parent, false);
        tube.localPosition = pos;
        tube.localRotation = Quaternion.Euler(euler);
        AddPrimitive(tube, PrimitiveType.Cylinder, "Scroll", Vector3.zero, new Vector3(0.068f, halfLength, 0.068f), Vector3.zero, parchmentMat);
        AddPrimitive(tube, PrimitiveType.Cylinder, "Tie", Vector3.zero, new Vector3(0.074f, 0.022f, 0.074f), Vector3.zero, tieMat);
    }

    private static void RepositionFlagpole(Transform stage3, Vector3 twr)
    {
        Vector3 basePos = twr + new Vector3(0.48f, 2.74f, 0.48f);
        const float height = 1.35f;

        MoveIfPresent(stage3, "Flagpole", basePos + Vector3.up * (height * 0.5f));
        MoveIfPresent(stage3, "FlagpoleCollar", basePos + Vector3.up * 0.08f);
        MoveIfPresent(stage3, "Finial", basePos + Vector3.up * height);
        MoveIfPresent(stage3, "PennantPivot", basePos + Vector3.up * (height - 0.28f));
    }

    private static void MoveIfPresent(Transform parent, string name, Vector3 pos)
    {
        Transform t = parent.Find(name);
        if (t != null) t.localPosition = pos;
    }

    private static void FrameTowerAndTable()
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0)
        {
            view = SceneView.sceneViews[0] as SceneView;
        }
        if (view == null) return;
        view.LookAt(new Vector3(0.55f, 1.35f, -0.30f), Quaternion.Euler(24f, -32f, 0f), 4.6f);
        view.Repaint();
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
        Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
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
