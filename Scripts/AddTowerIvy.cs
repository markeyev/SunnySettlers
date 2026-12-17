using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;

public static class AddTowerIvy
{
    private const string MaterialFolder = "Assets/Art/Materials";
    private const string VineMatPath = MaterialFolder + "/M_TowerIvy_Vine.mat";
    private const string LeafDarkMatPath = MaterialFolder + "/M_TowerIvy_LeafDark.mat";
    private const string LeafBrightMatPath = MaterialFolder + "/M_TowerIvy_LeafBright.mat";

    private const string MeshFolder = "Assets/Art/Buildings/DefenseTower/Meshes";
    private const string VinesMeshPath = MeshFolder + "/M_TowerIvy_Vines.asset";
    private const string LeavesDarkMeshPath = MeshFolder + "/M_TowerIvy_LeavesDark.asset";
    private const string LeavesBrightMeshPath = MeshFolder + "/M_TowerIvy_LeavesBright.asset";

    private struct VineControlPoint
    {
        public float AngleDeg;
        public float Y;
        public float Radius;

        public VineControlPoint(float angleDeg, float y, float radius)
        {
            AngleDeg = angleDeg;
            Y = y;
            Radius = radius;
        }
    }

    public static string Apply()
    {
        GameObject towerRoot = BuildingAssetWorkbench.LoadBuildingOnWorkbench(BuildingType.DefenseTower, true);
        if (towerRoot == null)
        {
            throw new System.InvalidOperationException("Failed to load DefenseTower onto AssetWorkbench.");
        }

        Transform stage3 = null;
        BuildingVisualPrefab vp = towerRoot.GetComponent<BuildingVisualPrefab>();
        if (vp != null && vp.stage3Complete != null)
        {
            stage3 = vp.stage3Complete.transform;
        }
        if (stage3 == null)
        {
            stage3 = towerRoot.transform.Find("Stage3Complete");
        }
        if (stage3 == null)
        {
            throw new System.InvalidOperationException("Stage3Complete not found on DefenseTower workbench instance.");
        }

        Transform existingDirectIvy = stage3.Find("IvyRoot");
        if (existingDirectIvy != null)
        {
            Object.DestroyImmediate(existingDirectIvy.gameObject);
        }

        Transform variant0 = stage3.Find("Variant_0");
        if (variant0 == null)
        {
            GameObject v0Go = new GameObject("Variant_0");
            v0Go.transform.SetParent(stage3, false);
            v0Go.transform.localPosition = Vector3.zero;
            v0Go.transform.localRotation = Quaternion.identity;
            v0Go.transform.localScale = Vector3.one;
            variant0 = v0Go.transform;
        }

        Transform existingVariantIvy = variant0.Find("IvyRoot");
        if (existingVariantIvy != null)
        {
            Object.DestroyImmediate(existingVariantIvy.gameObject);
        }

        EnsureFolderTree(MaterialFolder);
        EnsureFolderTree(MeshFolder);

        Material vineMat = LoadOrCreateLitMaterial(VineMatPath, Color.Lerp(Palette.BarkWarm, Palette.FoliageDeep, 0.35f), 0.18f, 0f);
        Material leafDarkMat = LoadOrCreateLitMaterial(LeafDarkMatPath, Palette.OakDeep, 0.22f, 0f);
        Material leafBrightMat = LoadOrCreateLitMaterial(LeafBrightMatPath, Palette.FoliageBright, 0.26f, 0f);

        BuildIvyGeometry(
            out List<Vector3> vineVerts, out List<Vector2> vineUvs, out List<int> vineTris,
            out List<Vector3> darkVerts, out List<Vector2> darkUvs, out List<int> darkTris,
            out List<Vector3> brightVerts, out List<Vector2> brightUvs, out List<int> brightTris);

        Mesh vinesMesh = SaveMeshAsset(VinesMeshPath, "M_TowerIvy_Vines", vineVerts, vineUvs, vineTris);
        Mesh leavesDarkMesh = SaveMeshAsset(LeavesDarkMeshPath, "M_TowerIvy_LeavesDark", darkVerts, darkUvs, darkTris);
        Mesh leavesBrightMesh = SaveMeshAsset(LeavesBrightMeshPath, "M_TowerIvy_LeavesBright", brightVerts, brightUvs, brightTris);
        AssetDatabase.SaveAssets();

        GameObject ivyRoot = new GameObject("IvyRoot");
        ivyRoot.transform.SetParent(variant0, false);
        ivyRoot.transform.localPosition = Vector3.zero;
        ivyRoot.transform.localRotation = Quaternion.identity;
        ivyRoot.transform.localScale = Vector3.one;

        CreateIvyChild(ivyRoot.transform, "TowerIvy_Vines", vinesMesh, vineMat);
        CreateIvyChild(ivyRoot.transform, "TowerIvy_LeavesDark", leavesDarkMesh, leafDarkMat);
        CreateIvyChild(ivyRoot.transform, "TowerIvy_LeavesBright", leavesBrightMesh, leafBrightMat);

        if (vp != null)
        {
            vp.variantRoots = vp.DiscoverVariantRoots();
            if (vp.VariantCount > 0)
            {
                vp.ApplyVariant(0);
            }
        }

        EditorUtility.SetDirty(towerRoot);
        FrameFrontLeft();

        return BuildingAssetWorkbench.GetActiveAssetSummary()
            + $" | IvyVineTris={vineTris.Count / 3}, DarkLeafTris={darkTris.Count / 3}, BrightLeafTris={brightTris.Count / 3}";
    }

    public static string ApplyVariant0AndSave()
    {
        Apply();
        string saveMsg = BuildingAssetWorkbench.SaveActiveWorkbenchPrefab();
        FrameFrontLeft();
        return saveMsg
            + " | " + BuildingAssetWorkbench.GetActiveAssetSummary()
            + $" | VariantCount={BuildingAssetWorkbench.GetActiveBuildingVariantCount()}"
            + $" | ActiveVariant={BuildingAssetWorkbench.GetActiveBuildingVariantIndex()}";
    }

    public static string FrameFrontLeft()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(new Vector3(0f, 2.25f, 0f), Quaternion.Euler(22f, 35f, 0f), 4.6f);
            sv.Repaint();
        }
        return "Framed front-left";
    }

    public static string FrameFrontRight()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(new Vector3(0f, 2.25f, 0f), Quaternion.Euler(22f, -32f, 0f), 4.6f);
            sv.Repaint();
        }
        return "Framed front-right";
    }

    public static string FrameBack34()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(new Vector3(0f, 2.25f, 0f), Quaternion.Euler(22f, 155f, 0f), 4.6f);
            sv.Repaint();
        }
        return "Framed back-3/4";
    }

    private static void CreateIvyChild(Transform parent, string name, Mesh mesh, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
    }

    private static void BuildIvyGeometry(
        out List<Vector3> vineVerts, out List<Vector2> vineUvs, out List<int> vineTris,
        out List<Vector3> darkVerts, out List<Vector2> darkUvs, out List<int> darkTris,
        out List<Vector3> brightVerts, out List<Vector2> brightUvs, out List<int> brightTris)
    {
        vineVerts = new List<Vector3>();
        vineUvs = new List<Vector2>();
        vineTris = new List<int>();

        darkVerts = new List<Vector3>();
        darkUvs = new List<Vector2>();
        darkTris = new List<int>();

        brightVerts = new List<Vector3>();
        brightUvs = new List<Vector2>();
        brightTris = new List<int>();

        var rng = new System.Random(4207);

        // Strand A (Front-Left Hero Vine) + 2 branches
        VineControlPoint[] strandA =
        {
            new VineControlPoint(232f, 0.00f, 0.030f),
            new VineControlPoint(224f, 0.55f, 0.026f),
            new VineControlPoint(212f, 1.15f, 0.022f),
            new VineControlPoint(220f, 1.75f, 0.018f),
            new VineControlPoint(206f, 2.35f, 0.014f),
            new VineControlPoint(216f, 2.92f, 0.011f)
        };
        VineControlPoint[] branchA1 =
        {
            new VineControlPoint(222f, 1.05f, 0.020f),
            new VineControlPoint(238f, 1.32f, 0.016f),
            new VineControlPoint(254f, 1.52f, 0.012f),
            new VineControlPoint(262f, 1.66f, 0.009f)
        };
        VineControlPoint[] branchA2 =
        {
            new VineControlPoint(214f, 1.95f, 0.019f),
            new VineControlPoint(198f, 2.22f, 0.015f),
            new VineControlPoint(178f, 2.48f, 0.012f),
            new VineControlPoint(164f, 2.66f, 0.009f)
        };

        // Strand B (Front-Right Climbing Vine) + 2 branches
        VineControlPoint[] strandB =
        {
            new VineControlPoint(322f, 0.00f, 0.028f),
            new VineControlPoint(334f, 0.55f, 0.024f),
            new VineControlPoint(326f, 1.15f, 0.020f),
            new VineControlPoint(338f, 1.78f, 0.017f),
            new VineControlPoint(328f, 2.35f, 0.014f),
            new VineControlPoint(340f, 2.84f, 0.011f)
        };
        VineControlPoint[] branchB1 =
        {
            new VineControlPoint(326f, 0.35f, 0.018f),
            new VineControlPoint(312f, 0.65f, 0.013f),
            new VineControlPoint(300f, 0.96f, 0.009f)
        };
        VineControlPoint[] branchB2 =
        {
            new VineControlPoint(336f, 1.88f, 0.019f),
            new VineControlPoint(356f, 2.16f, 0.015f),
            new VineControlPoint(378f, 2.44f, 0.012f),
            new VineControlPoint(394f, 2.62f, 0.009f)
        };

        // Strand C (Back Wall Lush Vine) + 2 branches
        VineControlPoint[] strandC =
        {
            new VineControlPoint(108f, 0.00f, 0.030f),
            new VineControlPoint(120f, 0.60f, 0.025f),
            new VineControlPoint(105f, 1.25f, 0.021f),
            new VineControlPoint(82f, 1.88f, 0.017f),
            new VineControlPoint(70f, 2.45f, 0.014f),
            new VineControlPoint(62f, 2.94f, 0.011f)
        };
        VineControlPoint[] branchC1 =
        {
            new VineControlPoint(114f, 1.00f, 0.019f),
            new VineControlPoint(132f, 1.36f, 0.014f),
            new VineControlPoint(146f, 1.72f, 0.009f)
        };
        VineControlPoint[] branchC2 =
        {
            new VineControlPoint(86f, 1.70f, 0.018f),
            new VineControlPoint(66f, 2.02f, 0.013f),
            new VineControlPoint(48f, 2.34f, 0.009f)
        };

        AddVinePolyline(strandA, 22, true, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddVinePolyline(branchA1, 11, false, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddVinePolyline(branchA2, 11, false, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);

        AddVinePolyline(strandB, 22, true, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddVinePolyline(branchB1, 10, false, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddVinePolyline(branchB2, 11, false, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);

        AddVinePolyline(strandC, 22, true, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddVinePolyline(branchC1, 10, false, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddVinePolyline(branchC2, 10, false, rng, vineVerts, vineUvs, vineTris, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);

        // Lush rooted base leaf clusters anchoring all 3 main stems to the stone plinth/ground
        AddBaseLeafCluster(232f, rng, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddBaseLeafCluster(322f, rng, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
        AddBaseLeafCluster(108f, rng, darkVerts, darkUvs, darkTris, brightVerts, brightUvs, brightTris);
    }

    private static void AddBaseLeafCluster(
        float angleDeg,
        System.Random rng,
        List<Vector3> darkVerts, List<Vector2> darkUvs, List<int> darkTris,
        List<Vector3> brightVerts, List<Vector2> brightUvs, List<int> brightTris)
    {
        for (int i = 0; i < 6; i++)
        {
            float ang = angleDeg + (float)(rng.NextDouble() * 14.0 - 7.0);
            float y = 0.06f + (float)rng.NextDouble() * 0.22f;
            bool isBright = i >= 4;
            float offset = isBright ? 0.046f : 0.030f;
            GetTowerWallPoint(y, ang, offset, out Vector3 center, out Vector3 outN);

            Vector3 tangent = Vector3.Cross(outN, Vector3.up).normalized;
            float tiltAngle = (float)(rng.NextDouble() * 90.0 - 45.0);
            Vector3 fwd = (Quaternion.AngleAxis(tiltAngle, outN) * Vector3.up + outN * 0.18f).normalized;
            Vector3 leafOut = (outN + tangent * (float)(rng.NextDouble() * 0.30 - 0.15)).normalized;

            float len = 0.14f + (float)rng.NextDouble() * 0.05f;
            float wid = 0.11f + (float)rng.NextDouble() * 0.04f;
            float thick = 0.024f + (float)rng.NextDouble() * 0.008f;

            if (isBright)
            {
                AddLeafDiamond(brightVerts, brightUvs, brightTris, center, fwd, leafOut, len, wid, thick);
            }
            else
            {
                AddLeafDiamond(darkVerts, darkUvs, darkTris, center, fwd, leafOut, len, wid, thick);
            }
        }
    }

    private static void AddVinePolyline(
        VineControlPoint[] controlPoints,
        int sampleCount,
        bool isMainStem,
        System.Random rng,
        List<Vector3> vineVerts, List<Vector2> vineUvs, List<int> vineTris,
        List<Vector3> darkVerts, List<Vector2> darkUvs, List<int> darkTris,
        List<Vector3> brightVerts, List<Vector2> brightUvs, List<int> brightTris)
    {
        var points = new List<Vector3>(sampleCount);
        var outNormals = new List<Vector3>(sampleCount);
        var radii = new List<float>(sampleCount);
        var sampleAngles = new List<float>(sampleCount);
        var sampleYs = new List<float>(sampleCount);

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            EvaluateCatmullRom(controlPoints, t, out float ang, out float y, out float radius);
            GetTowerWallPoint(y, ang, 0.016f, out Vector3 p, out Vector3 outN);
            points.Add(p);
            outNormals.Add(outN);
            radii.Add(radius);
            sampleAngles.Add(ang);
            sampleYs.Add(y);
        }

        // 4-sided vine tube
        int baseVert = vineVerts.Count;
        for (int i = 0; i < sampleCount; i++)
        {
            Vector3 tangent;
            if (i == 0)
            {
                tangent = (points[1] - points[0]).normalized;
            }
            else if (i == sampleCount - 1)
            {
                tangent = (points[i] - points[i - 1]).normalized;
            }
            else
            {
                tangent = (points[i + 1] - points[i - 1]).normalized;
            }

            Vector3 U = outNormals[i];
            Vector3 V = Vector3.Cross(tangent, U).normalized;
            if (V.sqrMagnitude < 0.0001f)
            {
                V = Vector3.right;
            }
            U = Vector3.Cross(V, tangent).normalized;

            float rad = radii[i];
            float vCoord = i / (float)(sampleCount - 1);

            vineVerts.Add(points[i] + U * rad); vineUvs.Add(new Vector2(0.00f, vCoord));
            vineVerts.Add(points[i] + V * rad); vineUvs.Add(new Vector2(0.25f, vCoord));
            vineVerts.Add(points[i] - U * rad); vineUvs.Add(new Vector2(0.50f, vCoord));
            vineVerts.Add(points[i] - V * rad); vineUvs.Add(new Vector2(0.75f, vCoord));
        }

        for (int i = 0; i < sampleCount - 1; i++)
        {
            int r0 = baseVert + i * 4;
            int r1 = baseVert + (i + 1) * 4;
            for (int k = 0; k < 4; k++)
            {
                int kNext = (k + 1) % 4;
                vineTris.Add(r0 + k); vineTris.Add(r0 + kNext); vineTris.Add(r1 + kNext);
                vineTris.Add(r0 + k); vineTris.Add(r1 + kNext); vineTris.Add(r1 + k);
            }
        }

        Vector3 tipDir = (points[sampleCount - 1] - points[sampleCount - 2]).normalized;
        int tipIdx = vineVerts.Count;
        vineVerts.Add(points[sampleCount - 1] + tipDir * (radii[sampleCount - 1] * 1.4f));
        vineUvs.Add(new Vector2(0.5f, 1f));
        int rLast = baseVert + (sampleCount - 1) * 4;
        for (int k = 0; k < 4; k++)
        {
            int kNext = (k + 1) % 4;
            vineTris.Add(rLast + k);
            vineTris.Add(rLast + kNext);
            vineTris.Add(tipIdx);
        }

        // Leaf clusters along the vine
        for (int i = 1; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            Vector3 segDir = (points[i] - points[i - 1]).normalized;
            Vector3 outN = outNormals[i];
            Vector3 sideTangent = Vector3.Cross(segDir, outN).normalized;

            int leavesHere = isMainStem
                ? (t < 0.72f ? (i % 2 == 0 ? 3 : 2) : 1)
                : (t < 0.75f ? 2 : 1);

            for (int l = 0; l < leavesHere; l++)
            {
                bool isBright = rng.NextDouble() < 0.40;
                float sideSign = (l % 2 == 0 ? 1f : -1f) * (0.4f + (float)rng.NextDouble() * 0.6f);
                float angJitter = sampleAngles[i] + sideSign * (2.6f + (float)rng.NextDouble() * 2.2f);
                float yJitter = sampleYs[i] + (float)(rng.NextDouble() * 0.08 - 0.04);

                float wallOffset = isBright
                    ? (0.038f + (float)rng.NextDouble() * 0.022f)
                    : (0.024f + (float)rng.NextDouble() * 0.018f);

                GetTowerWallPoint(yJitter, angJitter, wallOffset, out Vector3 leafCenter, out Vector3 leafWallN);

                float tipScale = Mathf.Lerp(1.05f, 0.68f, t);
                float len = (0.11f + (float)rng.NextDouble() * 0.08f) * tipScale;
                float wid = (0.09f + (float)rng.NextDouble() * 0.06f) * tipScale;
                float thick = (0.020f + (float)rng.NextDouble() * 0.012f) * tipScale;

                float leafAngle = sideSign * (35f + (float)rng.NextDouble() * 35f);
                Vector3 fwd = (Quaternion.AngleAxis(leafAngle, leafWallN) * segDir + leafWallN * 0.16f).normalized;
                Vector3 leafOut = (leafWallN + sideTangent * (sideSign * 0.15f)).normalized;

                if (isBright)
                {
                    AddLeafDiamond(brightVerts, brightUvs, brightTris, leafCenter, fwd, leafOut, len, wid, thick);
                }
                else
                {
                    AddLeafDiamond(darkVerts, darkUvs, darkTris, leafCenter, fwd, leafOut, len, wid, thick);
                }
            }
        }
    }

    private static void AddLeafDiamond(
        List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 center, Vector3 fwd, Vector3 outN,
        float length, float width, float thickness)
    {
        Vector3 f = fwd.normalized;
        Vector3 o = outN.normalized;
        Vector3 side = Vector3.Cross(o, f).normalized;
        if (side.sqrMagnitude < 0.0001f)
        {
            side = Vector3.right;
        }
        o = Vector3.Cross(f, side).normalized;

        float halfL = length * 0.5f;
        float halfW = width * 0.5f;
        float halfT = thickness * 0.5f;

        int iBase = verts.Count;
        // 0: b, 1: l, 2: t, 3: r, 4: cTop, 5: cBot
        verts.Add(center - f * halfL);                   uvs.Add(new Vector2(0.5f, 0.0f));
        verts.Add(center - side * halfW - f * (halfL * 0.12f)); uvs.Add(new Vector2(0.0f, 0.4f));
        verts.Add(center + f * halfL);                   uvs.Add(new Vector2(0.5f, 1.0f));
        verts.Add(center + side * halfW - f * (halfL * 0.12f)); uvs.Add(new Vector2(1.0f, 0.4f));
        verts.Add(center + o * halfT);                   uvs.Add(new Vector2(0.5f, 0.5f));
        verts.Add(center - o * halfT);                   uvs.Add(new Vector2(0.5f, 0.5f));

        int b = iBase + 0;
        int l = iBase + 1;
        int t = iBase + 2;
        int r = iBase + 3;
        int cTop = iBase + 4;
        int cBot = iBase + 5;

        // Top pyramid faces
        tris.Add(cTop); tris.Add(b); tris.Add(l);
        tris.Add(cTop); tris.Add(l); tris.Add(t);
        tris.Add(cTop); tris.Add(t); tris.Add(r);
        tris.Add(cTop); tris.Add(r); tris.Add(b);

        // Bottom pyramid faces
        tris.Add(cBot); tris.Add(l); tris.Add(b);
        tris.Add(cBot); tris.Add(t); tris.Add(l);
        tris.Add(cBot); tris.Add(r); tris.Add(t);
        tris.Add(cBot); tris.Add(b); tris.Add(r);
    }

    private static void EvaluateCatmullRom(VineControlPoint[] pts, float t, out float angleDeg, out float y, out float radius)
    {
        int n = pts.Length;
        float scaled = Mathf.Clamp01(t) * (n - 1);
        int idx = Mathf.Min(Mathf.FloorToInt(scaled), n - 2);
        float u = scaled - idx;

        VineControlPoint p0 = pts[Mathf.Max(0, idx - 1)];
        VineControlPoint p1 = pts[idx];
        VineControlPoint p2 = pts[idx + 1];
        VineControlPoint p3 = pts[Mathf.Min(n - 1, idx + 2)];

        float u2 = u * u;
        float u3 = u2 * u;

        angleDeg = 0.5f * ((2f * p1.AngleDeg)
            + (-p0.AngleDeg + p2.AngleDeg) * u
            + (2f * p0.AngleDeg - 5f * p1.AngleDeg + 4f * p2.AngleDeg - p3.AngleDeg) * u2
            + (-p0.AngleDeg + 3f * p1.AngleDeg - 3f * p2.AngleDeg + p3.AngleDeg) * u3);

        y = 0.5f * ((2f * p1.Y)
            + (-p0.Y + p2.Y) * u
            + (2f * p0.Y - 5f * p1.Y + 4f * p2.Y - p3.Y) * u2
            + (-p0.Y + 3f * p1.Y - 3f * p2.Y + p3.Y) * u3);

        radius = Mathf.Lerp(p1.Radius, p2.Radius, u);
    }

    private static void GetTowerWallPoint(float y, float angleDeg, float wallOffset, out Vector3 point, out Vector3 outwardNormal)
    {
        const float bottomR = 1.18f;
        const float topR = 0.96f;
        const float height = 3.05f;
        const float y0 = -0.05f;
        float yPlinth = height * 0.22f;
        float midR = Mathf.Lerp(bottomR, topR, 0.35f);

        float clampedY = Mathf.Clamp(y, y0, height);
        float rVert = clampedY <= yPlinth
            ? Mathf.Lerp(bottomR, midR, Mathf.InverseLerp(y0, yPlinth, clampedY))
            : Mathf.Lerp(midR, topR, Mathf.InverseLerp(yPlinth, height, clampedY));

        float theta = angleDeg * Mathf.Deg2Rad;
        float sector = Mathf.PI * 2f / 10f;
        float local = ((theta % sector) + sector) % sector - sector * 0.5f;
        float rWall = rVert * (Mathf.Cos(sector * 0.5f) / Mathf.Cos(local));

        float r = rWall + wallOffset;
        point = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
        outwardNormal = new Vector3(Mathf.Cos(theta), 0.08f, Mathf.Sin(theta)).normalized;
    }

    private static Material LoadOrCreateLitMaterial(string assetPath, Color color, float smoothness, float metallic)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Standard");
            }
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, assetPath);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh SaveMeshAsset(string assetPath, string meshName, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        bool isNew = mesh == null;
        if (isNew)
        {
            mesh = new Mesh { name = meshName };
        }
        else
        {
            mesh.Clear();
            mesh.name = meshName;
        }

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew)
        {
            AssetDatabase.CreateAsset(mesh, assetPath);
        }
        else
        {
            EditorUtility.SetDirty(mesh);
        }

        return mesh;
    }

    private static void EnsureFolderTree(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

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
