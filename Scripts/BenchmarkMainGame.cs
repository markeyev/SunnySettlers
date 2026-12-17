using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Gameplay;
using SunnySettlers.World;

public static class BenchmarkMainGame
{
    public static string OpenMainGame()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity", OpenSceneMode.Single);
        return "Opened Assets/Scenes/MainGame.unity";
    }

    public static string SampleStats()
    {
        float smoothDt = Time.smoothDeltaTime > 0.0001f ? Time.smoothDeltaTime : Time.unscaledDeltaTime;
        float fpsFromDelta = smoothDt > 0.0001f ? (1f / smoothDt) : 0f;

        FrameTimingManager.CaptureFrameTimings();
        var timings = new FrameTiming[1];
        uint count = FrameTimingManager.GetLatestTimings(1, timings);
        double cpuFrameMs = count > 0 ? timings[0].cpuFrameTime : (smoothDt * 1000.0);
        double gpuFrameMs = count > 0 ? timings[0].gpuFrameTime : 0.0;

        ResourceNode[] resNodes = Object.FindObjectsByType<ResourceNode>();
        int trees = 0, stones = 0;
        for (int i = 0; i < resNodes.Length; i++)
        {
            if (resNodes[i].Type == ResourceType.Wood) trees++;
            else if (resNodes[i].Type == ResourceType.Stone) stones++;
        }

        int buildings = Object.FindObjectsByType<BuildingInstance>().Length;
        int units = Object.FindObjectsByType<SettlerUnit>().Length;
        int deer = Object.FindObjectsByType<WildlifeAgent>().Length;
        int fields = Object.FindObjectsByType<FertileFieldNode>().Length;
        int shoals = Object.FindObjectsByType<FishShoalNode>().Length;
        int meshRenderers = Object.FindObjectsByType<MeshRenderer>().Length;

        return $"FPS(smoothDelta)={fpsFromDelta:F1}, CPUFrameMs={cpuFrameMs:F2}, GPUFrameMs={gpuFrameMs:F2}, " +
               $"Tris={UnityStats.triangles:N0}, Verts={UnityStats.vertices:N0}, DrawCalls={UnityStats.drawCalls:N0}, SetPass={UnityStats.setPassCalls} | " +
               $"Counts: Trees={trees}, Stones={stones}, Buildings={buildings}, Units={units}, Deer={deer}, Fields={fields}, Shoals={shoals}, ActiveMeshRenderers={meshRenderers}";
    }
}
