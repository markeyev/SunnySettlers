using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;
using SunnySettlers.World;

/// <summary>
/// Out-of-Assets live preview helper that creates Assets/Resources/BaseMaterials/BaseIslandTerrain.mat
/// and stages a realistic hilly diorama in AssetWorkbench showing Option A dynamic sandy pathways:
///   - Path A (8 passes, fresh): busy trail from Town Hall -> Stone Quarry -> Wooden Bridge
///   - Path B (4 passes, fresh): newly formed lighter trail (>3 passes) from Town Hall -> Pathfinder Lodge
///   - Path C (8 passes, fading at 168s/180s): regrowing grass trail from Town Hall -> Defense Tower
///   - Path D (3 passes, fresh): untouched green grass proving <=3 passes stays hidden
/// </summary>
public static class PreviewTerrainPathWear
{
    private const string ShowcaseRootName = "__ShowcasePathWear";
    private const string BaseTerrainMatPath = "Assets/Resources/BaseMaterials/BaseIslandTerrain.mat";

    public static string SetupPreview()
    {
        EnsureBaseTerrainMaterial();
        BuildingAssetWorkbench.OpenOrCreateWorkbenchScene();
        ClearExistingShowcases();

        GameObject activeRoot = GameObject.Find("ActiveAssetRoot");
        if (activeRoot != null)
        {
            for (int i = activeRoot.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(activeRoot.transform.GetChild(i).gameObject);
            }
        }
        GameObject ring = GameObject.Find("FootprintRing");
        if (ring != null) ring.SetActive(false);

        var root = new GameObject(ShowcaseRootName).transform;

        // Build actual game diorama terrain (seed 42) with hilly slopes, stone deposits, trees & bridges
        var wbGo = new GameObject("PreviewDioramaWorld");
        wbGo.transform.SetParent(root, false);
        var wb = wbGo.AddComponent<DioramaWorldBuilder>();
        wb.BuildWorld(42);
        wb.SetBridgesOpen(true, false);

        Vector3 blueHall = wb.BlueTownHallPos;

        // Find nearest StoneDeposit and nearest Bridge to Blue Town Hall
        Vector3 stonePos = blueHall + new Vector3(9.5f, 0f, -3.5f);
        float bestStoneDist = float.MaxValue;
        for (int i = 0; i < wb.StoneNodes.Count; i++)
        {
            var node = wb.StoneNodes[i];
            if (node == null) continue;
            float d = Vector3.Distance(blueHall, node.transform.position);
            if (d < bestStoneDist && wb.IsOnFactionHomeSide(Faction.Blue, node.transform.position))
            {
                bestStoneDist = d;
                stonePos = node.transform.position;
            }
        }

        BridgeInfo bestBridge = wb.FindBestBridge(blueHall, wb.RedTownHallPos);
        Vector3 bridgeEntry = bestBridge.BlueBankEntry;
        Vector3 bridgeFar = bestBridge.RedBankEntry + bestBridge.CrossDir * 4.5f;

        // Spread Blue village buildings & trails cleanly across hills for clear visual comparison
        Vector3 dirBridge = (bridgeEntry - blueHall);
        dirBridge.y = 0f;
        dirBridge.Normalize();
        Vector3 perpBridge = new Vector3(-dirBridge.z, 0f, dirBridge.x);

        Vector3 lodgePos = PickSpotOffset(wb, blueHall + perpBridge * 11.5f + dirBridge * 4.5f);
        Vector3 towerPos = PickSpotOffset(wb, blueHall - perpBridge * 9.0f + dirBridge * 10.5f);
        Vector3 scoutZonePos = PickSpotOffset(wb, blueHall + perpBridge * 12.5f + dirBridge * 14.0f);

        SpawnPrefabGrounded(root, "Prefabs/Buildings/TownHall", "Preview_TownHall", blueHall, wb.SampleBuildingBaseHeight(blueHall.x, blueHall.z, 2.8f), 32f);
        SpawnPrefabGrounded(root, "Prefabs/Buildings/PathfinderLodge", "Preview_PathfinderLodge", lodgePos, wb.SampleBuildingBaseHeight(lodgePos.x, lodgePos.z, 2.0f), -42f);
        SpawnPrefabGrounded(root, "Prefabs/Buildings/DefenseTower", "Preview_DefenseTower", towerPos, wb.SampleBuildingBaseHeight(towerPos.x, towerPos.z, 1.8f), 18f);

        // Place units along the worn sandy footpath for clear scale & diorama readability
        Vector3 walkerPos = Vector3.Lerp(blueHall, bridgeEntry, 0.45f);
        SpawnPrefabGrounded(root, "Prefabs/Units/Pathfinder", "Preview_Pathfinder", walkerPos, wb.SampleHeight(walkerPos.x, walkerPos.z), 48f);
        Vector3 workerPos = Vector3.Lerp(blueHall, stonePos, 0.55f);
        SpawnPrefabGrounded(root, "Prefabs/Units/Woodcutter", "Preview_Carrier", workerPos, wb.SampleHeight(workerPos.x, workerPos.z), -28f);

        // Build Option A wear mask (256x256 R8) and bind it cleanly onto the terrain mesh material
        var wear = new TerrainPathWearSystem(96f);
        const float now = 200f;

        // Path A (32 passes, fresh): well-worn busy highway from Town Hall -> Stone Quarry -> over hills across the Wooden Bridge
        Vector3 hallDoor = blueHall + new Vector3(1.8f, 0f, -1.6f);
        Vector3 midHill = Vector3.Lerp(stonePos, bridgeEntry, 0.48f) + new Vector3(-1.4f, 0f, 1.2f);
        wear.StampCurvedPreviewPath(new[]
        {
            hallDoor,
            Vector3.Lerp(hallDoor, stonePos, 0.52f) + new Vector3(0.8f, 0f, 1.1f),
            stonePos + (hallDoor - stonePos).normalized * 1.4f,
            midHill,
            bridgeEntry - bestBridge.CrossDir * 1.0f
        }, passes: 32, stepTime: 198f, lateralJitter: 0.22f);

        // Continue wear onto Red bank right beyond bridge exit so full crossing loop is visible
        wear.StampCurvedPreviewPath(new[]
        {
            bestBridge.RedBankEntry,
            bridgeFar
        }, passes: 26, stepTime: 198f, lateralJitter: 0.20f);

        // Path B (20 passes, fresh): newly visible lighter trail (20 passes) from Town Hall -> Pathfinder Lodge
        Vector3 lodgeFront = lodgePos + (blueHall - lodgePos).normalized * 1.5f;
        wear.StampCurvedPreviewPath(new[]
        {
            hallDoor,
            Vector3.Lerp(hallDoor, lodgeFront, 0.5f) + new Vector3(-1.2f, 0f, -0.9f),
            lodgeFront
        }, passes: 20, stepTime: 198f, lateralJitter: 0.14f);

        // Path C (32 passes, old t = 32 -> 168s old out of 180s): softly regrowing grass trail toward Defense Tower
        Vector3 towerFront = towerPos + (blueHall - towerPos).normalized * 1.4f;
        wear.StampCurvedPreviewPath(new[]
        {
            hallDoor,
            Vector3.Lerp(hallDoor, towerFront, 0.5f) + new Vector3(1.1f, 0f, 0.9f),
            towerFront
        }, passes: 32, stepTime: 32f, lateralJitter: 0.20f);

        // Path D (19 passes, fresh): stays grassy & hidden because < 20 passes never triggers wear
        wear.StampCurvedPreviewPath(new[]
        {
            hallDoor,
            scoutZonePos
        }, passes: 19, stepTime: 198f, lateralJitter: 0.16f);

        wear.Tick(now, 1f, forceUpload: true);

        // Swap terrain material onto SunnySettlers/SunnyIslandTerrain
        Material baseTerrainMat = AssetDatabase.LoadAssetAtPath<Material>(BaseTerrainMatPath);
        MeshRenderer groundMr = wb.GroundObject.GetComponent<MeshRenderer>();
        Texture origBaseMap = groundMr.sharedMaterial != null ? groundMr.sharedMaterial.GetTexture("_BaseMap") : null;
        var previewTerrainMat = new Material(baseTerrainMat)
        {
            name = "M_PreviewIslandTerrain_OptionA",
            hideFlags = HideFlags.DontSave
        };
        if (origBaseMap != null) previewTerrainMat.SetTexture("_BaseMap", origBaseMap);
        previewTerrainMat.SetTexture("_WearMask", wear.WearTexture);
        groundMr.sharedMaterial = previewTerrainMat;

        // Frame Scene View at gameplay distance across Town Hall, all 3 visible trails & bridge approach
        Vector3 focusCenter = Vector3.Lerp(blueHall, stonePos, 0.42f);
        focusCenter.y = wb.SampleHeight(focusCenter.x, focusCenter.z) + 0.5f;

        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0) view = SceneView.sceneViews[0] as SceneView;
        if (view != null)
        {
            view.LookAtDirect(focusCenter, Quaternion.Euler(42f, -24f, 0f), 19f);
            view.Repaint();
        }

        Selection.activeGameObject = wb.GroundObject;
        return $"Option A live preview ready (activeCells={wear.ActiveCellCount}, bridge={bestBridge.Center}, hall={blueHall}).";
    }

    public static string ClearPreview()
    {
        ClearExistingShowcases();
        GameObject ring = GameObject.Find("FootprintRing");
        if (ring != null) ring.SetActive(true);
        BuildingAssetWorkbench.LoadBuildingOnWorkbench(BuildingType.TownHall);
        return "PathWear preview cleared.";
    }

    private static void ClearExistingShowcases()
    {
        string[] names = { ShowcaseRootName, "__ShowcaseProps" };
        for (int i = 0; i < names.Length; i++)
        {
            GameObject existing = GameObject.Find(names[i]);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
        }
    }

    private static void EnsureBaseTerrainMaterial()
    {
        string dir = Path.GetDirectoryName(BaseTerrainMatPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        Shader shader = Shader.Find("SunnySettlers/SunnyIslandTerrain");
        if (shader == null)
        {
            throw new Exception("Shader 'SunnySettlers/SunnyIslandTerrain' not found. Refresh Unity assets first.");
        }

        Material existing = AssetDatabase.LoadAssetAtPath<Material>(BaseTerrainMatPath);
        if (existing == null)
        {
            var mat = new Material(shader) { name = "BaseIslandTerrain" };
            AssetDatabase.CreateAsset(mat, BaseTerrainMatPath);
            AssetDatabase.SaveAssets();
        }
        else if (existing.shader != shader)
        {
            existing.shader = shader;
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
        }
    }

    private static Vector3 PickSpotOffset(DioramaWorldBuilder wb, Vector3 candidate)
    {
        candidate = wb.KeepPosOnFactionSide(Faction.Blue, candidate, 3.2f);
        candidate = wb.ClampInsidePlayableIsland(candidate, 3.5f);
        candidate.y = wb.SampleHeight(candidate.x, candidate.z);
        return candidate;
    }

    private static GameObject SpawnPrefabGrounded(Transform parent, string resourcePath, string name, Vector3 pos, float y, float yaw)
    {
        GameObject prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null) return null;
        GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (inst == null) return null;
        inst.name = name;
        inst.transform.position = new Vector3(pos.x, y, pos.z);
        inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var bvp = inst.GetComponent<BuildingVisualPrefab>();
        if (bvp != null)
        {
            bvp.ApplyFaction(Faction.Blue);
            if (bvp.stage0Blueprint != null) bvp.stage0Blueprint.SetActive(false);
            if (bvp.stage1Foundation != null) bvp.stage1Foundation.SetActive(false);
            if (bvp.stage2Framing != null) bvp.stage2Framing.SetActive(false);
            if (bvp.stage3Complete != null) bvp.stage3Complete.SetActive(true);
            if (bvp.assaultFlagRoot != null) bvp.assaultFlagRoot.SetActive(false);
        }
        var uvp = inst.GetComponent<UnitVisualPrefab>();
        if (uvp != null) uvp.ApplyFaction(Faction.Blue);
        return inst;
    }
}
