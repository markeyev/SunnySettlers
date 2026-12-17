using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;

/// <summary>
/// Out-of-Assets script converting Builder to a baked prefab (if needed) and giving him
/// an unmistakable unhappy/sad facial expression (downturned frown, worried brows, droopy lids).
/// Run via: unity command --project-path SunnySettlers script run --file Scripts/MakeBuilderUnhappy.cs --entry MakeBuilderUnhappy.Apply
/// </summary>
public static class MakeBuilderUnhappy
{
    private const string PrefabPath = "Assets/Resources/Prefabs/Units/Builder.prefab";
    private const string MeshFolder = "Assets/Art/Units/Builder/Meshes";
    private const string FrownMeshPath = MeshFolder + "/UnhappyFrown.asset";

    public static string Apply()
    {
        if (!UnitAssetBaker.HasBakedPrefab(UnitType.Builder))
        {
            UnitAssetBaker.BakeUnitToPrefab(UnitType.Builder, overwrite: true);
        }

        EnsureFolderTree(MeshFolder);
        Mesh frownMesh = BuildAndPersistFrownMesh();
        AssetDatabase.SaveAssets();

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            throw new InvalidOperationException($"Failed to load {PrefabPath}");
        }

        try
        {
            Transform head = root.transform.Find("BodyPivot/Torso/Head");
            if (head == null)
            {
                throw new InvalidOperationException("Builder prefab missing BodyPivot/Torso/Head");
            }

            // 1. Replace smiling mouth mesh with downturned frown mesh & dark warm-brown material
            Transform mouthT = head.Find("WarmSmile");
            if (mouthT == null)
            {
                throw new InvalidOperationException("Builder prefab missing WarmSmile");
            }
            var mouthMf = mouthT.GetComponent<MeshFilter>();
            if (mouthMf != null) mouthMf.sharedMesh = frownMesh;
            Material darkMouthMat = null;
            Transform eyeLT = head.Find("EyeL");
            if (eyeLT != null)
            {
                var eyeMr = eyeLT.GetComponent<MeshRenderer>();
                if (eyeMr != null) darkMouthMat = eyeMr.sharedMaterial;
            }
            var mouthMr = mouthT.GetComponent<MeshRenderer>();
            if (mouthMr != null)
            {
                if (darkMouthMat != null) mouthMr.sharedMaterial = darkMouthMat;
                mouthMr.shadowCastingMode = ShadowCastingMode.Off;
                mouthMr.receiveShadows = false;
            }

            // 2. Angle eyebrows into classic sad/worried slope (inner ends UP, outer ends DOWN)
            Transform browL = head.Find("BrowL");
            if (browL != null)
            {
                browL.localPosition = new Vector3(-0.043f, 0.181f, 0.124f);
                browL.localScale = new Vector3(0.044f, 0.0115f, 0.016f);
                browL.localRotation = Quaternion.Euler(0f, 0f, 22f);
            }

            Transform browR = head.Find("BrowR");
            if (browR != null)
            {
                browR.localPosition = new Vector3(0.043f, 0.181f, 0.124f);
                browR.localScale = new Vector3(0.044f, 0.0115f, 0.016f);
                browR.localRotation = Quaternion.Euler(0f, 0f, -22f);
            }

            // 3. Add droopy upper eyelids using persisted HeadMesh skin material
            Material skinMat = null;
            Transform headMeshT = head.Find("HeadMesh");
            if (headMeshT != null)
            {
                var headMr = headMeshT.GetComponent<MeshRenderer>();
                if (headMr != null) skinMat = headMr.sharedMaterial;
            }

            DestroyChildIfExists(head, "EyelidL");
            DestroyChildIfExists(head, "EyelidR");
            if (skinMat != null)
            {
                CreateEyelid(head, "EyelidL", new Vector3(-0.043f, 0.161f, 0.121f), new Vector3(0f, 0f, 16f), skinMat);
                CreateEyelid(head, "EyelidR", new Vector3(0.043f, 0.161f, 0.121f), new Vector3(0f, 0f, -16f), skinMat);
            }

            // 4. Mute bright cheerful upper eye sparkles so gaze reads downcast/somber
            Transform glintHiL = head.Find("GlintL_Hi");
            if (glintHiL != null) glintHiL.gameObject.SetActive(false);
            Transform glintHiR = head.Find("GlintR_Hi");
            if (glintHiR != null) glintHiR.gameObject.SetActive(false);

            UnitAssetBaker.PrepareInstanceForPrefabSave(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        BuildingAssetWorkbench.LoadUnitOnWorkbench(UnitType.Builder);

        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0) view = SceneView.sceneViews[0] as SceneView;
        if (view != null)
        {
            view.LookAtDirect(new Vector3(0f, 1.00f, 0f), Quaternion.Euler(10f, 172f, 0f), 0.78f);
            view.Repaint();
        }

        return BuildingAssetWorkbench.GetActiveAssetSummary();
    }

    private static void CreateEyelid(Transform parent, string name, Vector3 pos, Vector3 euler, Material skinMat)
    {
        GameObject lid = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lid.name = name;
        lid.transform.SetParent(parent, false);
        lid.transform.localPosition = pos;
        lid.transform.localScale = new Vector3(0.044f, 0.016f, 0.022f);
        lid.transform.localRotation = Quaternion.Euler(euler);

        Collider col = lid.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);

        var mr = lid.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = skinMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    private static Mesh BuildAndPersistFrownMesh()
    {
        Vector3[] pts =
        {
            new Vector3(-0.036f, 0.072f, 0.128f),
            new Vector3(-0.019f, 0.088f, 0.139f),
            new Vector3(0.000f, 0.093f, 0.143f),
            new Vector3(0.019f, 0.088f, 0.139f),
            new Vector3(0.036f, 0.072f, 0.128f)
        };
        float[] radii = { 0.0068f, 0.0085f, 0.0092f, 0.0085f, 0.0068f };
        const int sides = 6;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        int ringStride = sides + 1;

        for (int i = 0; i < pts.Length; i++)
        {
            Vector3 tan;
            if (i == 0) tan = (pts[1] - pts[0]).normalized;
            else if (i == pts.Length - 1) tan = (pts[i] - pts[i - 1]).normalized;
            else tan = (pts[i + 1] - pts[i - 1]).normalized;

            Vector3 up = Mathf.Abs(Vector3.Dot(tan, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, tan).normalized;
            Vector3 binorm = Vector3.Cross(tan, right).normalized;
            float r = radii[i];
            float v = i / (float)(pts.Length - 1);

            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides;
                float a = u * Mathf.PI * 2f;
                Vector3 offset = (right * Mathf.Cos(a) + binorm * Mathf.Sin(a)) * r;
                verts.Add(pts[i] + offset);
                uvs.Add(new Vector2(u, v));
            }
        }

        for (int i = 0; i < pts.Length - 1; i++)
        {
            int r0 = i * ringStride;
            int r1 = (i + 1) * ringStride;
            for (int s = 0; s < sides; s++)
            {
                tris.Add(r0 + s);
                tris.Add(r1 + s);
                tris.Add(r1 + s + 1);

                tris.Add(r0 + s);
                tris.Add(r1 + s + 1);
                tris.Add(r0 + s + 1);
            }
        }

        // End caps so the frown ends are solid
        int startCenterIdx = verts.Count;
        verts.Add(pts[0]);
        uvs.Add(new Vector2(0.5f, 0f));
        for (int s = 0; s < sides; s++)
        {
            tris.Add(startCenterIdx);
            tris.Add(s + 1);
            tris.Add(s);
        }

        int endCenterIdx = verts.Count;
        int lastRing = (pts.Length - 1) * ringStride;
        verts.Add(pts[pts.Length - 1]);
        uvs.Add(new Vector2(0.5f, 1f));
        for (int s = 0; s < sides; s++)
        {
            tris.Add(endCenterIdx);
            tris.Add(lastRing + s);
            tris.Add(lastRing + s + 1);
        }

        if (AssetDatabase.LoadAssetAtPath<Mesh>(FrownMeshPath) != null)
        {
            AssetDatabase.DeleteAsset(FrownMeshPath);
        }

        var mesh = new Mesh { name = "UnhappyFrown" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, FrownMeshPath);
        return AssetDatabase.LoadAssetAtPath<Mesh>(FrownMeshPath);
    }

    private static void DestroyChildIfExists(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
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
