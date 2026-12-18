using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;

/// <summary>
/// Out-of-Assets Workbench script (AGENTS.md workflow) to ground MilitiaGarrison belfry
/// pillars into the lower roof beams and add a timber belfry sill curb.
/// </summary>
public static class FixMilitiaBelfryPillars
{
    public static string ApplyAndStage()
    {
        GameObject root = BuildingAssetWorkbench.LoadBuildingOnWorkbench(BuildingType.MilitiaGarrison, false);
        if (root == null) return "FAILED: Could not load MilitiaGarrison on AssetWorkbench.";

        var vp = root.GetComponent<BuildingVisualPrefab>();
        if (vp == null || vp.stage3Complete == null) return "FAILED: Missing BuildingVisualPrefab / stage3Complete.";

        Transform stage3 = vp.stage3Complete.transform;
        Material timberMat = null;
        Mesh cubeMesh = null;
        int postsUpdated = 0;

        string[] postNames = { "BelfryPost_1_1", "BelfryPost_1_-1", "BelfryPost_-1_1", "BelfryPost_-1_-1" };
        for (int i = 0; i < postNames.Length; i++)
        {
            Transform post = stage3.Find(postNames[i]);
            if (post == null) continue;

            Vector3 lp = post.localPosition;
            Vector3 ls = post.localScale;
            lp.y = 2.14f;
            ls.y = 1.68f;
            post.localPosition = lp;
            post.localScale = ls;
            postsUpdated++;

            if (timberMat == null)
            {
                var mr = post.GetComponent<MeshRenderer>();
                if (mr != null) timberMat = mr.sharedMaterial;
            }
            if (cubeMesh == null)
            {
                var mf = post.GetComponent<MeshFilter>();
                if (mf != null) cubeMesh = mf.sharedMesh;
            }
        }

        Transform curb = stage3.Find("BelfrySillCurb");
        GameObject curbGo = curb != null ? curb.gameObject : null;
        if (curbGo == null)
        {
            curbGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            curbGo.name = "BelfrySillCurb";
            curbGo.transform.SetParent(stage3, false);
        }

        var curbCol = curbGo.GetComponent<Collider>();
        if (curbCol != null) Object.DestroyImmediate(curbCol);

        curbGo.transform.localPosition = new Vector3(0f, 1.82f, 0f);
        curbGo.transform.localRotation = Quaternion.identity;
        curbGo.transform.localScale = new Vector3(1.06f, 0.14f, 1.06f);

        if (cubeMesh != null)
        {
            var mf = curbGo.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = cubeMesh;
        }
        if (timberMat != null)
        {
            var mr = curbGo.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = timberMat;
        }

        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.LookAtDirect(new Vector3(0f, 1.95f, 0f), Quaternion.Euler(22f, -35f, 0f), 4.2f);
            SceneView.lastActiveSceneView.Repaint();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return $"Staged MilitiaGarrison belfry fix: updated {postsUpdated}/4 posts (y=2.14, h=1.68) + BelfrySillCurb.";
    }

    public static string Save()
    {
        return BuildingAssetWorkbench.SaveActiveWorkbenchPrefab();
    }
}
