using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.UI;
using SunnySettlers.World;
using Unity.PerformanceTesting;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace SunnySettlers.Tests.PlayMode
{
    public class PerformanceBudgetTests
    {
        private const int BenchmarkSeed = 1337;

        private static bool TryFindValidSpotInZone(
            SettlementDirector director,
            Faction faction,
            BuildingType type,
            Vector2Int zone,
            out Vector3 chosenSpot)
        {
            DioramaWorldBuilder world = director.World;
            TerritorySystem territory = director.Territory;
            Vector3 center = territory.GetZoneCenter(zone);

            for (float r = 0f; r <= 24f; r += 2f)
            {
                int steps = r < 0.1f ? 1 : 12;
                for (int k = 0; k < steps; k++)
                {
                    float ang = (k / (float)steps) * Mathf.PI * 2f;
                    Vector3 cand = new Vector3(center.x + Mathf.Cos(ang) * r, 0f, center.z + Mathf.Sin(ang) * r);
                    if (territory.WorldToZone(cand) != zone) continue;
                    if (!world.IsInsidePlayableIsland(cand, 2.5f)) continue;
                    if (territory.IsValidBuildSpot(type, faction, cand, director.Buildings, director.ActiveAssaults, out _, out _))
                    {
                        chosenSpot = cand;
                        return true;
                    }
                }
            }

            chosenSpot = center;
            return false;
        }

        private static void PlaceAndCompleteIfPossible(
            SettlementDirector director,
            Faction faction,
            BuildingType type,
            Vector2Int zone)
        {
            if (!TryFindValidSpotInZone(director, faction, type, zone, out Vector3 spot)) return;
            if (!director.TryPlaceBuilding(faction, type, spot, out _)) return;

            BuildingInstance b = director.Buildings[director.Buildings.Count - 1];
            for (int w = 0; w < b.RequiredWood; w++) b.DeliverMaterial(ResourceType.Wood);
            for (int s = 0; s < b.RequiredStone; s++) b.DeliverMaterial(ResourceType.Stone);
            b.AdvanceBuildWork(999f, out _);
            director.OnBuildingCompleted(b);
        }

        private static double Percentile(List<double> sorted, double p)
        {
            if (sorted.Count == 0) return 0d;
            double idx = (sorted.Count - 1) * p;
            int lo = (int)Math.Floor(idx);
            int hi = (int)Math.Ceiling(idx);
            if (lo == hi) return sorted[lo];
            double frac = idx - lo;
            return sorted[lo] * (1d - frac) + sorted[hi] * frac;
        }

        [UnityTest, Performance]
        public IEnumerator MidGamePopulation_FrameTimeAndGcBudget()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            float deadline = Time.realtimeSinceStartup + 15f;
            SettlementDirector director = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                director = Object.FindAnyObjectByType<SettlementDirector>();
                if (GameManager.Instance != null && director != null && director.World != null && director.Buildings.Count >= 2)
                {
                    break;
                }
                yield return null;
            }
            Assert.IsNotNull(director, "Timed out waiting for MainGame bootstrap.");

            GameManager.Instance.StartNewGame();
            yield return new WaitForSecondsRealtime(0.45f);
            GameShellUI.Instance?.ApplyStateImmediate(GameState.Playing);

            director.ResetForSeed(BenchmarkSeed, Faction.Blue, authoritativeSim: true);
            yield return null;

            director.BlueEconomy.AddResource(ResourceType.Wood, 200);
            director.BlueEconomy.AddResource(ResourceType.Stone, 200);
            director.BlueEconomy.AddResource(ResourceType.Food, 200);
            director.RedEconomy.AddResource(ResourceType.Wood, 200);
            director.RedEconomy.AddResource(ResourceType.Stone, 200);
            director.RedEconomy.AddResource(ResourceType.Food, 200);

            Vector2Int blueHome = new Vector2Int(0, 0);
            Vector2Int redHome = new Vector2Int(4, 4);
            director.Fog.RevealZone(Faction.Blue, new Vector2Int(1, 0));
            director.Fog.RevealZone(Faction.Blue, new Vector2Int(0, 1));
            director.Fog.RevealZone(Faction.Red, new Vector2Int(3, 4));
            director.Fog.RevealZone(Faction.Red, new Vector2Int(4, 3));

            // Expand one neighbor per side and build ~12 total completed structures
            PlaceAndCompleteIfPossible(director, Faction.Blue, BuildingType.DefenseTower, new Vector2Int(1, 0));
            PlaceAndCompleteIfPossible(director, Faction.Blue, BuildingType.Woodcutter, blueHome);
            PlaceAndCompleteIfPossible(director, Faction.Blue, BuildingType.StoneQuarry, blueHome);
            PlaceAndCompleteIfPossible(director, Faction.Blue, BuildingType.Barracks, blueHome);
            PlaceAndCompleteIfPossible(director, Faction.Blue, BuildingType.Farm, blueHome);

            PlaceAndCompleteIfPossible(director, Faction.Red, BuildingType.DefenseTower, new Vector2Int(3, 4));
            PlaceAndCompleteIfPossible(director, Faction.Red, BuildingType.Woodcutter, redHome);
            PlaceAndCompleteIfPossible(director, Faction.Red, BuildingType.StoneQuarry, redHome);
            PlaceAndCompleteIfPossible(director, Faction.Red, BuildingType.Barracks, redHome);
            PlaceAndCompleteIfPossible(director, Faction.Red, BuildingType.Farm, redHome);

            // Spawn deterministic mid-game population: ~40 units per side (~80+ total)
            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance redHall = director.GetTownHall(Faction.Red);
            Assert.IsNotNull(blueHall);
            Assert.IsNotNull(redHall);

            UnitType[] mix = { UnitType.Carrier, UnitType.Builder, UnitType.Gatherer, UnitType.Soldier, UnitType.Soldier };
            while (director.CountUnits(Faction.Blue) < 40)
            {
                int idx = director.CountUnits(Faction.Blue);
                float angle = idx * 0.45f;
                Vector3 pos = blueHall.GetFrontEntryPoint() + new Vector3(Mathf.Cos(angle) * 4.5f, 0f, Mathf.Sin(angle) * 4.5f);
                director.SpawnUnit(mix[idx % mix.Length], Faction.Blue, pos, blueHall);
            }
            while (director.CountUnits(Faction.Red) < 40)
            {
                int idx = director.CountUnits(Faction.Red);
                float angle = idx * 0.45f;
                Vector3 pos = redHall.GetFrontEntryPoint() + new Vector3(Mathf.Cos(angle) * 4.5f, 0f, Mathf.Sin(angle) * 4.5f);
                director.SpawnUnit(mix[idx % mix.Length], Faction.Red, pos, redHall);
            }

            Assert.GreaterOrEqual(director.Buildings.Count, 8, "Expected mid-game building count >= 8");
            Assert.GreaterOrEqual(director.Units.Count, 80, "Expected mid-game unit count >= 80");

            bool prevSuppress = DisplaySettingsService.SuppressFrameCapForBenchmark;
            int prevVsync = QualitySettings.vSyncCount;
            int prevTargetFps = Application.targetFrameRate;

            try
            {
                // Disable frame cap so CPU cost is never masked by frame-pacing sleeps
                DisplaySettingsService.SuppressFrameCapForBenchmark = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;

                yield return Measure.Frames()
                    .WarmupCount(60)
                    .MeasurementCount(300)
                    .Run();

                var frameTimesMs = new List<double>(300);
                var gcAllocBytes = new List<double>(300);
                var gcSampleGroup = new SampleGroup("GC.Alloc/frame", SampleUnit.Byte);

                using (var gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
                {
                    // Warm up 10 frames after starting recorder so initial UI/counters settle
                    for (int w = 0; w < 10; w++) yield return null;

                    var sw = new Stopwatch();
                    for (int i = 0; i < 300; i++)
                    {
                        sw.Restart();
                        yield return null;
                        sw.Stop();

                        double ms = sw.Elapsed.TotalMilliseconds;
                        double gc = gcRecorder.LastValue;
                        frameTimesMs.Add(ms);
                        gcAllocBytes.Add(gc);
                        Measure.Custom(gcSampleGroup, gc);
                    }
                }

                frameTimesMs.Sort();
                gcAllocBytes.Sort();

                double medianMs = Percentile(frameTimesMs, 0.50);
                double p95Ms = Percentile(frameTimesMs, 0.95);
                double sumMs = 0d;
                for (int i = 0; i < frameTimesMs.Count; i++) sumMs += frameTimesMs[i];
                double meanMs = sumMs / frameTimesMs.Count;

                double medianGc = Percentile(gcAllocBytes, 0.50);
                double p95Gc = Percentile(gcAllocBytes, 0.95);
                double sumGc = 0d;
                for (int i = 0; i < gcAllocBytes.Count; i++) sumGc += gcAllocBytes[i];
                double meanGc = sumGc / gcAllocBytes.Count;

                // Measure warmed-up Paused frames to isolate simulation/HUD Update GC vs Engine/Editor PlayerLoop GC
                GameManager.Instance.TogglePause();
                var pausedGcSamples = new List<double>(60);
                using (var pausedGc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
                {
                    for (int w = 0; w < 10; w++) yield return null;
                    for (int i = 0; i < 60; i++)
                    {
                        yield return null;
                        pausedGcSamples.Add(pausedGc.LastValue);
                    }
                }
                GameManager.Instance.TogglePause();
                pausedGcSamples.Sort();
                double pausedMedianGc = Percentile(pausedGcSamples, 0.50);
                double netSimGc = Math.Max(0d, medianGc - pausedMedianGc);

                Debug.Log($"[PerfMetrics] buildings={director.Buildings.Count} units={director.Units.Count} medianMs={medianMs:F3} meanMs={meanMs:F3} p95Ms={p95Ms:F3} medianGcBytes={medianGc:F0} meanGcBytes={meanGc:F0} p95GcBytes={p95Gc:F0} pausedMedianGcBytes={pausedMedianGc:F0} netSimGcBytes={netSimGc:F0}");

                Assert.Greater(medianMs, 0d);
                double gcBudget = Application.isEditor && !Application.isBatchMode ? 12288d : 2500d;
                Assert.Less(netSimGc, gcBudget, $"Net steady-state simulation GC allocation ({netSimGc:F0} B/frame) exceeded budget");
            }
            finally
            {
                DisplaySettingsService.SuppressFrameCapForBenchmark = prevSuppress;
                QualitySettings.vSyncCount = prevVsync;
                Application.targetFrameRate = prevTargetFps;
            }
        }

        [UnityTest]
        public IEnumerator SteadyStateHotPaths_AllocateZeroBytes()
        {
            SceneManager.LoadScene("MainGame");
            yield return null;

            float deadline = Time.realtimeSinceStartup + 15f;
            SettlementDirector director = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                director = Object.FindAnyObjectByType<SettlementDirector>();
                if (GameManager.Instance != null && director != null && director.World != null && director.Buildings.Count >= 2)
                {
                    break;
                }
                yield return null;
            }
            Assert.IsNotNull(director);

            GameManager.Instance.StartNewGame();
            yield return new WaitForSecondsRealtime(0.45f);
            GameShellUI.Instance?.ApplyStateImmediate(GameState.Playing);

            director.ResetForSeed(BenchmarkSeed, Faction.Blue, authoritativeSim: true);
            yield return null;

            BuildingInstance blueHall = director.GetTownHall(Faction.Blue);
            BuildingInstance redHall = director.GetTownHall(Faction.Red);
            for (int i = 0; i < 30; i++)
            {
                director.SpawnUnit(UnitType.Soldier, Faction.Blue, blueHall.GetFrontEntryPoint(), blueHall);
                director.SpawnUnit(UnitType.Soldier, Faction.Red, redHall.GetFrontEntryPoint(), redHall);
            }
            yield return null;

            var scratch = new List<SettlerUnit>(64);
            SettlerUnit sampleUnit = director.Units[0];
            Vector3 samplePos = sampleUnit.transform.position;

            // Warm up all hot paths once
            director.RebuildUnitSpatialGrid();
            director.ComputeSeparationVector(sampleUnit);
            director.FindNearestEnemySoldier(Faction.Blue, samplePos, 12f, true);
            director.FindGuardPostForSoldier(Faction.Blue, 1);
            director.CountAvailableSoldiers(Faction.Blue);
            director.GetAvailableSoldiers(Faction.Blue, scratch);
            director.GetArmyGrowthStatusText(Faction.Blue);
            director.RefreshFogVisibility(false);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int iter = 0; iter < 50; iter++)
            {
                director.RebuildUnitSpatialGrid();
                director.ComputeSeparationVector(sampleUnit);
                director.FindNearestEnemySoldier(Faction.Blue, samplePos, 12f, true);
                director.FindGuardPostForSoldier(Faction.Blue, iter);
                director.CountAvailableSoldiers(Faction.Blue);
                director.GetAvailableSoldiers(Faction.Blue, scratch);
                director.GetArmyGrowthStatusText(Faction.Blue);
                director.RefreshFogVisibility(false);
            }
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.AreEqual(0L, after - before, $"Core steady-state hot paths allocated {after - before} bytes across 50 iterations");
        }
    }
}
