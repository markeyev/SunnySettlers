using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;

public static class BuildAllUnitVariants
{
    private const string SharedMeshFolder = "Assets/Art/Units/Shared/Meshes";
    private const string FemaleSkirtMeshPath = SharedMeshFolder + "/M_UnitVar_FemaleSkirt.asset";
    private const string FemaleHairMeshPath = SharedMeshFolder + "/M_UnitVar_FemaleHair.asset";
    private const string SmileMeshPath = SharedMeshFolder + "/M_UnitVar_Smile.asset";

    private const string VarMatFolder = "Assets/Art/Materials/Units/Variants";

    private sealed class UnitVarMats
    {
        public Material HairChestnut;
        public Material HairBlonde;
        public Material HairAuburn;
        public Material HairDark;
        public Material HairSilver;

        public Material SkinFair;
        public Material SkinWarm;
        public Material SkinOlive;
        public Material SkinBronze;

        public Material Blush;
        public Material Lash;
        public Material Smile;
        public Material RibbonRed;
        public Material RibbonGold;
        public Material KerchiefCream;
        public Material KerchiefMoss;
        public Material Leather;
        public Material LeatherDark;
        public Material Brass;
        public Material SashBrown;
    }

    public static string ApplyAll()
    {
        EditorSceneManager.SaveOpenScenes();

        EnsureFolderTree(SharedMeshFolder);
        EnsureFolderTree(VarMatFolder);

        UnitType[] allUnits = (UnitType[])Enum.GetValues(typeof(UnitType));
        for (int i = 0; i < allUnits.Length; i++)
        {
            UnitType u = allUnits[i];
            if (!UnitAssetBaker.HasBakedPrefab(u))
            {
                UnitAssetBaker.BakeUnitToPrefab(u, false);
            }
        }

        Mesh skirtMesh = SaveMeshAsset(FemaleSkirtMeshPath, "M_UnitVar_FemaleSkirt", BuildFemaleSkirtMesh());
        Mesh femaleHairMesh = SaveMeshAsset(FemaleHairMeshPath, "M_UnitVar_FemaleHair", BuildFemaleHairMesh());
        Mesh smileMesh = SaveMeshAsset(SmileMeshPath, "M_UnitVar_Smile", MedievalUnitMeshFactory.CreateSmileMesh());

        UnitVarMats mats = CreateOrLoadVariantMaterials();
        AssetDatabase.SaveAssets();

        var summary = new List<string>(allUnits.Length);
        for (int i = 0; i < allUnits.Length; i++)
        {
            UnitType u = allUnits[i];
            int count = ApplyVariantsToUnit(u, skirtMesh, femaleHairMesh, smileMesh, mats);
            summary.Add($"{u}={count}");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BuildingAssetWorkbench.LoadUnitOnWorkbench(UnitType.Carrier, false);
        BuildingAssetWorkbench.SetUnitPreviewGender(UnitGender.Female);
        BuildingAssetWorkbench.SetUnitPreviewLook(1);
        FrameUnitFront34(148f);

        return "Unit Variants Built -> " + string.Join(", ", summary);
    }

    public static string Preview(string unitName, string genderName, int lookIndex, float yawDeg)
    {
        UnitType unitType = (UnitType)Enum.Parse(typeof(UnitType), unitName, true);
        UnitGender gender = (UnitGender)Enum.Parse(typeof(UnitGender), genderName, true);

        BuildingAssetWorkbench.LoadUnitOnWorkbench(unitType, false);
        BuildingAssetWorkbench.SetUnitPreviewGender(gender);
        int resolvedLook = BuildingAssetWorkbench.SetUnitPreviewLook(lookIndex);
        FrameUnitFront34(yawDeg);

        return $"{unitType} {gender} V{resolvedLook} | {BuildingAssetWorkbench.GetActiveAssetSummary()}";
    }

    private static void FrameUnitFront34(float yawDeg)
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(new Vector3(0f, 0.72f, 0f), Quaternion.Euler(22f, yawDeg, 0f), 1.45f);
            sv.Repaint();
        }
    }

    private static int ApplyVariantsToUnit(UnitType type, Mesh skirtMesh, Mesh femaleHairMesh, Mesh smileMesh, UnitVarMats mats)
    {
        string prefabPath = UnitAssetBaker.GetPrefabPath(type);
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null)
        {
            throw new InvalidOperationException("Failed to load unit prefab at " + prefabPath);
        }

        try
        {
            UnitVisualPrefab vp = root.GetComponent<UnitVisualPrefab>();
            if (vp == null || vp.torso == null || vp.head == null)
            {
                throw new InvalidOperationException($"Missing UnitVisualPrefab/torso/head on {type}");
            }

            // Clean previous Female_* and Look_* nodes idempotently
            RemoveTaggedChildren(vp.torso, "Female_", "Look_");
            RemoveTaggedChildren(vp.head, "Female_", "Look_");

            // Find the unit's persisted Blue Tunic material for Female_Skirt (so it auto faction-tints!)
            Material tunicBlueMat = AssetDatabase.LoadAssetAtPath<Material>(
                UnitAssetBaker.GetBlueFactionMaterialPath(type, UnitFactionMaterialStyle.Tunic));
            if (tunicBlueMat == null)
            {
                tunicBlueMat = mats.LeatherDark;
            }

            // Default hair/skin by unit archetype for V0 (matching existing identity cleanly)
            GetLookPresets(type, mats, out Material[] hairMats, out Material[] skinMats, out string[] labels);

            // ---- Female Geometry ----
            // 1. Flared Medieval Dress Skirt (in unit's tunic faction material) + subtle hem trim
            AddMeshChild(vp.torso, "Female_Skirt", skirtMesh, Vector3.zero, Quaternion.identity, tunicBlueMat);
            Material trimMat = (type == UnitType.Soldier) ? mats.Brass : mats.KerchiefCream;
            AddPrim(vp.torso, PrimitiveType.Cylinder, "Female_SkirtTrim", new Vector3(0f, -0.148f, 0f),
                new Vector3(0.415f, 0.012f, 0.340f), Vector3.zero, trimMat, false);

            // 2. Sculpted Female Braided Back Ponytail & Lower Framing Locks (strictly below hats/helmets y <= 0.13)
            AddMeshChild(vp.head, "Female_Hair", femaleHairMesh, Vector3.zero, Quaternion.identity, hairMats[0]);
            Material ribbonMat = (type == UnitType.Hunter || type == UnitType.Pathfinder) ? mats.RibbonGold : mats.RibbonRed;
            AddPrim(vp.head, PrimitiveType.Sphere, "Female_Ribbon", new Vector3(0f, 0.088f, -0.132f),
                new Vector3(0.056f, 0.042f, 0.042f), Vector3.zero, ribbonMat, false);

            // 3. Soft Female Face Accents (warm cheek blush & outer eyelash flicks)
            GameObject faceHolder = new GameObject("Female_Face");
            faceHolder.transform.SetParent(vp.head, false);
            AddPrim(faceHolder.transform, PrimitiveType.Sphere, "BlushL", new Vector3(-0.072f, 0.112f, 0.098f),
                new Vector3(0.036f, 0.022f, 0.018f), Vector3.zero, mats.Blush, false);
            AddPrim(faceHolder.transform, PrimitiveType.Sphere, "BlushR", new Vector3(0.072f, 0.112f, 0.098f),
                new Vector3(0.036f, 0.022f, 0.018f), Vector3.zero, mats.Blush, false);
            AddPrim(faceHolder.transform, PrimitiveType.Cube, "LashL", new Vector3(-0.062f, 0.158f, 0.114f),
                new Vector3(0.022f, 0.008f, 0.012f), new Vector3(0f, 0f, -24f), mats.Lash, false);
            AddPrim(faceHolder.transform, PrimitiveType.Cube, "LashR", new Vector3(0.062f, 0.158f, 0.114f),
                new Vector3(0.022f, 0.008f, 0.012f), new Vector3(0f, 0f, 24f), mats.Lash, false);

            // If this unit has a Beard (Gatherer, Fisherman), add Female_Smile so woman variant smiles cleanly when Beard hides
            if (vp.head.Find("Beard") != null)
            {
                AddMeshChild(vp.head, "Female_Smile", smileMesh, Vector3.zero, Quaternion.identity, mats.Smile);
            }

            // ---- 4 Curated Look Variations (Look_0..3) ----
            // V0: Clean classic look (no extra torso props)
            // V1: Neck kerchief + hip leather canteen
            Transform look1 = CreateTagChild(vp.torso, "Look_1");
            Material kerchiefMat = (type == UnitType.Pathfinder || type == UnitType.Hunter) ? mats.KerchiefMoss : mats.KerchiefCream;
            AddPrim(look1, PrimitiveType.Cube, "NeckKerchief", new Vector3(0f, 0.435f, 0.112f),
                new Vector3(0.090f, 0.085f, 0.035f), new Vector3(12f, 0f, 45f), kerchiefMat, false);
            AddPrim(look1, PrimitiveType.Cylinder, "HipCanteen", new Vector3(-0.165f, 0.075f, 0.035f),
                new Vector3(0.075f, 0.055f, 0.048f), new Vector3(0f, 10f, 8f), mats.LeatherDark, false);
            AddPrim(look1, PrimitiveType.Cylinder, "CanteenPlug", new Vector3(-0.172f, 0.135f, 0.035f),
                new Vector3(0.026f, 0.020f, 0.026f), Vector3.zero, mats.Brass, false);

            // V2: Hip leather satchel + collarbone brass brooch
            Transform look2 = CreateTagChild(vp.torso, "Look_2");
            AddPrim(look2, PrimitiveType.Cube, "HipSatchel", new Vector3(-0.155f, 0.075f, -0.045f),
                new Vector3(0.058f, 0.098f, 0.095f), new Vector3(-6f, -15f, -8f), mats.Leather, false);
            AddPrim(look2, PrimitiveType.Cube, "SatchelFlap", new Vector3(-0.178f, 0.095f, -0.045f),
                new Vector3(0.024f, 0.055f, 0.098f), new Vector3(-6f, -15f, -12f), mats.LeatherDark, false);
            AddPrim(look2, PrimitiveType.Sphere, "CollarBrooch", new Vector3(0.082f, 0.410f, 0.116f),
                new Vector3(0.042f, 0.042f, 0.024f), Vector3.zero, mats.Brass, false);

            // V3: Contrasting waist sash tie + brass belt medallion
            Transform look3 = CreateTagChild(vp.torso, "Look_3");
            AddPrim(look3, PrimitiveType.Cylinder, "WaistSash", new Vector3(0f, 0.092f, 0f),
                new Vector3(0.326f, 0.022f, 0.252f), Vector3.zero, mats.SashBrown, false);
            AddPrim(look3, PrimitiveType.Cube, "SashTailA", new Vector3(-0.145f, 0.020f, 0.075f),
                new Vector3(0.046f, 0.125f, 0.026f), new Vector3(-6f, 18f, -10f), mats.SashBrown, false);
            AddPrim(look3, PrimitiveType.Sphere, "BeltMedallion", new Vector3(0.095f, 0.115f, 0.122f),
                new Vector3(0.044f, 0.044f, 0.022f), Vector3.zero, mats.Brass, false);

            vp.lookVariants = new UnitLookVariant[4];
            for (int v = 0; v < 4; v++)
            {
                GameObject[] parts = v == 0
                    ? Array.Empty<GameObject>()
                    : new[] { (v == 1 ? look1 : (v == 2 ? look2 : look3)).gameObject };
                vp.lookVariants[v] = new UnitLookVariant
                {
                    label = labels[v],
                    hairMaterial = hairMats[v],
                    skinMaterial = skinMats[v],
                    activeParts = parts
                };
            }

            UnitAssetBaker.PrepareInstanceForPrefabSave(root);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return 4;
    }

    private static void GetLookPresets(UnitType type, UnitVarMats m, out Material[] hair, out Material[] skin, out string[] labels)
    {
        labels = new[] { "Classic", "Kerchief & Canteen", "Satchel & Brooch", "Waist Sash" };

        switch (type)
        {
            case UnitType.Hunter:
            case UnitType.Farmer:
                hair = new[] { m.HairBlonde, m.HairChestnut, m.HairAuburn, m.HairSilver };
                skin = type == UnitType.Hunter
                    ? new[] { m.SkinOlive, m.SkinWarm, m.SkinFair, m.SkinBronze }
                    : new[] { m.SkinFair, m.SkinWarm, m.SkinOlive, m.SkinFair };
                break;
            case UnitType.Fisherman:
                hair = new[] { m.HairSilver, m.HairChestnut, m.HairDark, m.HairBlonde };
                skin = new[] { m.SkinOlive, m.SkinWarm, m.SkinBronze, m.SkinFair };
                break;
            case UnitType.Gatherer:
                hair = new[] { m.HairAuburn, m.HairChestnut, m.HairDark, m.HairBlonde };
                skin = new[] { m.SkinFair, m.SkinWarm, m.SkinOlive, m.SkinWarm };
                break;
            case UnitType.Soldier:
                hair = new[] { m.HairDark, m.HairChestnut, m.HairAuburn, m.HairSilver };
                skin = new[] { m.SkinFair, m.SkinOlive, m.SkinWarm, m.SkinBronze };
                break;
            default:
                hair = new[] { m.HairChestnut, m.HairBlonde, m.HairDark, m.HairAuburn };
                skin = new[] { m.SkinFair, m.SkinWarm, m.SkinOlive, m.SkinBronze };
                break;
        }
    }

    // =========================================================================
    // SCULPTED FEMALE MESHES (SKIRT + BRAIDED HAIR)
    // =========================================================================

    private static Mesh BuildFemaleSkirtMesh()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        const int segs = 14;
        int stride = segs + 1;

        float[] ys = { 0.11f, 0.03f, -0.06f, -0.155f };
        float[] rxs = { 0.158f, 0.180f, 0.204f, 0.222f };
        float[] rzs = { 0.120f, 0.142f, 0.162f, 0.178f };

        for (int r = 0; r < ys.Length; r++)
        {
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                float pleat = 1f + 0.025f * Mathf.Cos(a * 7f) * (r / 3f);
                verts.Add(new Vector3(Mathf.Cos(a) * rxs[r] * pleat, ys[r], Mathf.Sin(a) * rzs[r] * pleat));
                uvs.Add(new Vector2(s / (float)segs, r / 3f));
            }
        }

        // Outer faces (using Cos/Sin CCW ring around +Y -> (r0+s, r1+s, r1+s+1) faces outward)
        for (int r = 0; r < ys.Length - 1; r++)
        {
            int r0 = r * stride;
            int r1 = (r + 1) * stride;
            for (int s = 0; s < segs; s++)
            {
                // r1 is LOWER than r0 (ys descends from +0.11 to -0.155), so r1->r0 is +Y!
                // With s increasing CCW around +Y, (r0+s, r0+s+1, r1+s+1) gives outward normal!
                int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                tris.Add(v00); tris.Add(v01); tris.Add(v11);
                tris.Add(v00); tris.Add(v11); tris.Add(v10);
            }
        }

        // Bottom underside cap so upward camera angles never see hollow inside
        int botIdx = verts.Count;
        verts.Add(new Vector3(0f, ys[ys.Length - 1], 0f));
        uvs.Add(new Vector2(0.5f, 1f));
        int rLast = (ys.Length - 1) * stride;
        for (int s = 0; s < segs; s++)
        {
            tris.Add(rLast + s);
            tris.Add(rLast + s + 1);
            tris.Add(botIdx);
        }

        Mesh m = new Mesh { name = "M_UnitVar_FemaleSkirt" };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildFemaleHairMesh()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // Back braid descending cleanly from nape (y=0.11, z=-0.125) to mid-back (y=-0.075, z=-0.175)
        // Strictly y <= 0.13 so ZERO overlap with any hat, hood, or kettle helmet!
        Vector3[] braidPts =
        {
            new Vector3(0f, 0.115f, -0.118f),
            new Vector3(0f, 0.080f, -0.145f),
            new Vector3(0f, 0.025f, -0.165f),
            new Vector3(0f, -0.030f, -0.172f),
            new Vector3(0f, -0.085f, -0.165f)
        };
        float[] braidRx = { 0.068f, 0.048f, 0.042f, 0.032f, 0.014f };
        float[] braidRz = { 0.038f, 0.042f, 0.038f, 0.028f, 0.014f };
        AddTaperedTube(verts, uvs, tris, braidPts, braidRx, braidRz, 10, true);

        // Twin soft side-framing hair locks curling along lower cheeks (y=0.125 -> 0.025, z=+0.05..+0.07)
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3[] lockPts =
            {
                new Vector3(side * 0.105f, 0.125f, 0.035f),
                new Vector3(side * 0.114f, 0.082f, 0.052f),
                new Vector3(side * 0.104f, 0.040f, 0.064f),
                new Vector3(side * 0.088f, 0.015f, 0.068f)
            };
            float[] lRx = { 0.024f, 0.026f, 0.022f, 0.010f };
            float[] lRz = { 0.028f, 0.028f, 0.022f, 0.010f };
            AddTaperedTube(verts, uvs, tris, lockPts, lRx, lRz, 8, false);
        }

        Mesh m = new Mesh { name = "M_UnitVar_FemaleHair" };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static void AddTaperedTube(
        List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3[] pts, float[] rxs, float[] rzs, int segs, bool bumpSegments)
    {
        int stride = segs + 1;
        int baseVert = verts.Count;

        for (int r = 0; r < pts.Length; r++)
        {
            Vector3 tangent = r == 0 ? (pts[1] - pts[0]).normalized
                : (r == pts.Length - 1 ? (pts[r] - pts[r - 1]).normalized : (pts[r + 1] - pts[r - 1]).normalized);
            Vector3 right = Vector3.Cross(tangent, Vector3.forward).normalized;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            Vector3 fwd = Vector3.Cross(right, tangent).normalized;

            float bump = bumpSegments ? (1f + 0.08f * Mathf.Sin(r * Mathf.PI)) : 1f;
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                Vector3 offset = right * (Mathf.Cos(a) * rxs[r] * bump) + fwd * (Mathf.Sin(a) * rzs[r] * bump);
                verts.Add(pts[r] + offset);
                uvs.Add(new Vector2(s / (float)segs, r / (float)(pts.Length - 1)));
            }
        }

        for (int r = 0; r < pts.Length - 1; r++)
        {
            int r0 = baseVert + r * stride;
            int r1 = baseVert + (r + 1) * stride;
            for (int s = 0; s < segs; s++)
            {
                // Verify outward normal: tangent is along descending pts (roughly -Y), Cross(tangent, forward) = right
                // With Cos*right + Sin*fwd as s increases, Cross(right, tangent) = fwd.
                // Check Cross(v01 - v00, v11 - v00) vs outward: at a=0 (+right), d(s)=+fwd, d(r)=+tangent.
                // Cross(+fwd, +tangent) = -right (INWARD!). So use (v00, v11, v01) and (v00, v10, v11) for +right OUTWARD!
                int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                tris.Add(v00); tris.Add(v11); tris.Add(v01);
                tris.Add(v00); tris.Add(v10); tris.Add(v11);
            }
        }

        Vector3 tipDir = (pts[pts.Length - 1] - pts[pts.Length - 2]).normalized;
        int tipIdx = verts.Count;
        verts.Add(pts[pts.Length - 1] + tipDir * 0.014f);
        uvs.Add(new Vector2(0.5f, 1f));
        int rLast = baseVert + (pts.Length - 1) * stride;
        for (int s = 0; s < segs; s++)
        {
            tris.Add(rLast + s);
            tris.Add(tipIdx);
            tris.Add(rLast + s + 1);
        }
    }

    // =========================================================================
    // HELPERS & PERSISTED MATERIALS
    // =========================================================================

    private static UnitVarMats CreateOrLoadVariantMaterials()
    {
        return new UnitVarMats
        {
            HairChestnut = LoadOrCreateMat("M_UnitVar_HairChestnut.mat", Palette.HairChestnut, 0.22f, 0f),
            HairBlonde = LoadOrCreateMat("M_UnitVar_HairBlonde.mat", Palette.HairBlonde, 0.22f, 0f),
            HairAuburn = LoadOrCreateMat("M_UnitVar_HairAuburn.mat", Palette.HairAuburn, 0.22f, 0f),
            HairDark = LoadOrCreateMat("M_UnitVar_HairDark.mat", Palette.HairDarkBrown, 0.22f, 0f),
            HairSilver = LoadOrCreateMat("M_UnitVar_HairSilver.mat", Palette.HairSilver, 0.24f, 0f),

            SkinFair = LoadOrCreateMat("M_UnitVar_SkinFair.mat", Palette.SkinLight, 0.26f, 0f),
            SkinWarm = LoadOrCreateMat("M_UnitVar_SkinWarm.mat", Color.Lerp(Palette.SkinLight, Palette.SkinOlive, 0.45f), 0.26f, 0f),
            SkinOlive = LoadOrCreateMat("M_UnitVar_SkinOlive.mat", Palette.SkinOlive, 0.26f, 0f),
            SkinBronze = LoadOrCreateMat("M_UnitVar_SkinBronze.mat", Color.Lerp(Palette.SkinOlive, Palette.OakWeathered, 0.35f), 0.26f, 0f),

            Blush = LoadOrCreateMat("M_UnitVar_Blush.mat", new Color(0.92f, 0.52f, 0.48f, 1f), 0.20f, 0f),
            Lash = LoadOrCreateMat("M_UnitVar_Lash.mat", Palette.WarmEyeBrown, 0.30f, 0f),
            Smile = LoadOrCreateMat("M_UnitVar_Smile.mat", Palette.SmileWarm, 0.28f, 0f),
            RibbonRed = LoadOrCreateMat("M_UnitVar_RibbonRed.mat", Palette.HeraldicRedLight, 0.24f, 0f),
            RibbonGold = LoadOrCreateMat("M_UnitVar_RibbonGold.mat", Palette.AccentGold, 0.32f, 0.1f),
            KerchiefCream = LoadOrCreateMat("M_UnitVar_KerchiefCream.mat", Palette.PlasterCream, 0.20f, 0f),
            KerchiefMoss = LoadOrCreateMat("M_UnitVar_KerchiefMoss.mat", Palette.ScoutCloakMoss, 0.22f, 0f),
            Leather = LoadOrCreateMat("M_UnitVar_Leather.mat", Palette.LeatherTanned, 0.24f, 0f),
            LeatherDark = LoadOrCreateMat("M_UnitVar_LeatherDark.mat", Palette.LeatherDark, 0.26f, 0f),
            Brass = LoadOrCreateMat("M_UnitVar_Brass.mat", Palette.BronzeAged, 0.56f, 0.62f),
            SashBrown = LoadOrCreateMat("M_UnitVar_SashBrown.mat", Palette.WoolBrown, 0.20f, 0f),
        };
    }

    private static Material LoadOrCreateMat(string fileName, Color color, float smoothness, float metallic)
    {
        string path = VarMatFolder + "/" + fileName;
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh SaveMeshAsset(string assetPath, string meshName, Mesh source)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing == null)
        {
            source.name = meshName;
            AssetDatabase.CreateAsset(source, assetPath);
            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }

        existing.Clear();
        existing.name = meshName;
        existing.SetVertices(source.vertices);
        existing.SetUVs(0, source.uv);
        existing.SetTriangles(source.triangles, 0);
        existing.RecalculateNormals();
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        UnityEngine.Object.DestroyImmediate(source);
        return existing;
    }

    private static Transform CreateTagChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static void RemoveTaggedChildren(Transform root, string prefixA, string prefixB)
    {
        if (root == null) return;
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform ch = root.GetChild(i);
            if (ch == null) continue;
            if (ch.name.StartsWith(prefixA, StringComparison.OrdinalIgnoreCase)
                || ch.name.StartsWith(prefixB, StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }
        }
    }

    private static GameObject AddMeshChild(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
        return go;
    }

    private static GameObject AddPrim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool castShadows)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    private static void EnsureFolderTree(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
