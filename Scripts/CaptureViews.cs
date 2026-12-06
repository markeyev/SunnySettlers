using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SunnySettlers.CameraRig;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tier 3 reusable visual snapshot runner kept OUTSIDE Assets/ so running or editing it
/// compiles in memory via `unity command script run` with zero domain reload or asset import.
/// </summary>
public static class CaptureViews
{
    public static async Task<string> Capture(string presetsCsv = "townhall", string outputDir = "")
    {
        if (string.IsNullOrWhiteSpace(outputDir))
        {
            outputDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Captures");
        }
        Directory.CreateDirectory(outputDir);

        bool startedPlayMode = false;
        if (!EditorApplication.isPlaying)
        {
            startedPlayMode = true;
            EditorApplication.isPlaying = true;
            await WaitUntilAsync(() => EditorApplication.isPlaying, 15f, "Play Mode start");
        }

        if (GameManager.Instance == null && SceneManager.GetActiveScene().name != "MainGame")
        {
            SceneManager.LoadScene("MainGame");
            await DelayFramesAsync(2);
        }

        SettlementDirector director = null;
        GameManager gm = null;
        await WaitUntilAsync(() =>
        {
            gm = GameManager.Instance;
            director = UnityEngine.Object.FindAnyObjectByType<SettlementDirector>();
            return gm != null && director != null && director.World != null && director.Buildings.Count >= 2;
        }, 15f, "MainGame readiness");

        if (gm.State != GameState.Playing)
        {
            gm.StartNewGame();
            await DelayFramesAsync(45);
        }

        var camCtrl = UnityEngine.Object.FindAnyObjectByType<DioramaCameraController>();
        string[] presets = (presetsCsv ?? "townhall").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var savedPaths = new List<string>();

        for (int i = 0; i < presets.Length; i++)
        {
            string preset = presets[i].Trim().ToLowerInvariant();
            FocusPreset(preset, director, camCtrl);
            await DelayFramesAsync(6);

            string filePath = Path.Combine(outputDir, $"capture_{preset}.png");
            if (File.Exists(filePath)) File.Delete(filePath);
            ScreenCapture.CaptureScreenshot(filePath);

            await WaitUntilAsync(() => File.Exists(filePath) && new FileInfo(filePath).Length > 0, 5f, $"screenshot {preset}");
            savedPaths.Add(filePath);
        }

        if (startedPlayMode && EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
        }

        return string.Join("\n", savedPaths);
    }

    private static void FocusPreset(string preset, SettlementDirector director, DioramaCameraController camCtrl)
    {
        if (camCtrl == null || director == null || director.World == null) return;

        switch (preset)
        {
            case "townhall":
                camCtrl.FocusOn(director.World.BlueTownHallPos + new Vector3(0.4f, 0f, -0.4f), 14f, 32f, 24f);
                break;

            case "overview":
                camCtrl.FocusOn(Vector3.zero, 115f, 32f, 54f);
                break;

            case "river":
                Vector3 bridgeTarget = director.World.Bridges.Count > 0 ? director.World.Bridges[0].Center : Vector3.zero;
                camCtrl.FocusOn(bridgeTarget, 20f, 35f, 28f);
                break;

            case "hillside":
                Vector3 hillFocus = EnsureHillsideBuilding(director);
                camCtrl.FocusOn(hillFocus, 15f, 38f, 24f);
                break;

            case "village":
                Vector3 villageCenter = SetupRotatedHomeVillage(director);
                camCtrl.FocusOn(villageCenter, 34f, 32f, 44f);
                break;

            case "zoom_in":
                camCtrl.FocusOn(
                    director.World.BlueTownHallPos,
                    DioramaCameraController.MinZoomDistance,
                    32f,
                    DioramaCameraController.ComputeBasePitchForDistance(DioramaCameraController.MinZoomDistance));
                break;

            case "zoom_out":
                for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
                {
                    for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                    {
                        if (gx + gz <= 4) director.Fog.RevealZone(Faction.Blue, new Vector2Int(gx, gz));
                    }
                }
                camCtrl.FocusOn(
                    director.World.BlueTownHallPos * 0.45f,
                    DioramaCameraController.MaxZoomDistance,
                    32f,
                    DioramaCameraController.ComputeBasePitchForDistance(DioramaCameraController.MaxZoomDistance));
                break;

            default:
                camCtrl.FocusOn(director.World.BlueTownHallPos, 28f, 32f, 40f);
                break;
        }
    }

    private static Vector3 EnsureHillsideBuilding(SettlementDirector director)
    {
        Vector3 bestSpot = director.World.BlueTownHallPos;
        float bestSlope = -1f;

        director.BlueEconomy.AddResource(ResourceType.Wood, 40);
        director.BlueEconomy.AddResource(ResourceType.Stone, 40);

        DioramaWorldBuilder world = director.World;
        TerritorySystem territory = director.Territory;
        for (float z = -44f; z <= 32f; z += 2.0f)
        {
            for (float x = -44f; x <= 32f; x += 2.0f)
            {
                Vector3 cand = new Vector3(x, 0f, z);
                if (!world.IsInsidePlayableIsland(cand, 2.5f)) continue;
                float slope = world.SampleSlopeDegrees(x, z);
                if (slope <= bestSlope) continue;
                if (territory.IsValidBuildSpot(BuildingType.Woodcutter, Faction.Blue, cand, director.Buildings, director.ActiveAssaults, out _, out _))
                {
                    bestSlope = slope;
                    bestSpot = cand;
                }
            }
        }

        if (bestSlope > 0f && director.TryPlaceBuilding(Faction.Blue, BuildingType.Woodcutter, bestSpot, out _))
        {
            BuildingInstance created = director.Buildings[director.Buildings.Count - 1];
            for (int w = 0; w < created.RequiredWood; w++) created.DeliverMaterial(ResourceType.Wood);
            for (int s = 0; s < created.RequiredStone; s++) created.DeliverMaterial(ResourceType.Stone);
            created.AdvanceBuildWork(999f, out _);
            director.OnBuildingCompleted(created);
            return created.transform.position;
        }

        return bestSpot;
    }

    private static Vector3 SetupRotatedHomeVillage(SettlementDirector director)
    {
        Vector2Int home = new Vector2Int(0, 0);
        Vector3 center = director.Territory.GetZoneCenter(home);
        director.BlueEconomy.AddResource(ResourceType.Wood, 60);
        director.BlueEconomy.AddResource(ResourceType.Stone, 60);

        BuildingType[] demoTypes = { BuildingType.Barracks, BuildingType.Woodcutter, BuildingType.StoneQuarry, BuildingType.PathfinderLodge };
        Vector3[] preferredDirs =
        {
            new Vector3(0f, 0f, 10.5f),
            new Vector3(10.5f, 0f, 0f),
            new Vector3(-10.5f, 0f, 0f),
            new Vector3(6.5f, 0f, -8.5f)
        };

        for (int t = 0; t < demoTypes.Length; t++)
        {
            Vector3 anchor = center + preferredDirs[t];
            Vector3 bestSpot = anchor;
            bool found = false;
            for (float radius = 0f; radius <= 8f && !found; radius += 2f)
            {
                for (int a = 0; a < 8 && !found; a++)
                {
                    float ang = a * (Mathf.PI * 0.25f);
                    Vector3 cand = anchor + new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                    if (director.TryPlaceBuilding(Faction.Blue, demoTypes[t], cand, out _))
                    {
                        BuildingInstance created = director.Buildings[director.Buildings.Count - 1];
                        for (int w = 0; w < created.RequiredWood; w++) created.DeliverMaterial(ResourceType.Wood);
                        for (int s = 0; s < created.RequiredStone; s++) created.DeliverMaterial(ResourceType.Stone);
                        created.AdvanceBuildWork(999f, out _);
                        director.OnBuildingCompleted(created);
                        found = true;
                    }
                }
            }
        }
        return center;
    }

    private static async Task DelayFramesAsync(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            await Task.Yield();
        }
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, float timeoutSeconds, string label)
    {
        double deadline = EditorApplication.timeSinceStartup + timeoutSeconds;
        while (EditorApplication.timeSinceStartup < deadline)
        {
            if (predicate()) return;
            await Task.Yield();
        }
        throw new TimeoutException($"CaptureViews timed out waiting for {label}");
    }
}
