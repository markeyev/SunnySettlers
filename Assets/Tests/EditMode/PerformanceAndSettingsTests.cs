using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SunnySettlers.Tests.EditMode
{
    public class PerformanceAndSettingsTests
    {
        [Test]
        public void DisplaySettings_ResolveFramePacing_CapsRefreshAndEnforces30OnTitleAndUnfocused()
        {
            Assert.AreEqual(60, DisplaySettingsService.ResolveMonitorRefreshCap(0));
            Assert.AreEqual(60, DisplaySettingsService.ResolveMonitorRefreshCap(double.NaN));
            Assert.AreEqual(60, DisplaySettingsService.ResolveMonitorRefreshCap(60.0));
            Assert.AreEqual(144, DisplaySettingsService.ResolveMonitorRefreshCap(144.0));
            Assert.AreEqual(144, DisplaySettingsService.ResolveMonitorRefreshCap(240.0));

            // Title screen caps at 30 FPS with vSyncCount=0 (since Unity ignores targetFrameRate when vSyncCount > 0)
            FramePacingDecision titleVSync = DisplaySettingsService.ResolveFramePacing(FramePacingMode.VSync, GameState.Title, true, 144.0);
            Assert.AreEqual(0, titleVSync.VSyncCount);
            Assert.AreEqual(30, titleVSync.TargetFrameRate);

            FramePacingDecision titleCap144 = DisplaySettingsService.ResolveFramePacing(FramePacingMode.Cap144, GameState.Title, true, 144.0);
            Assert.AreEqual(0, titleCap144.VSyncCount);
            Assert.AreEqual(30, titleCap144.TargetFrameRate);

            // Unfocused Playing caps at 30 FPS with vSyncCount=0
            FramePacingDecision unfocusedPlaying = DisplaySettingsService.ResolveFramePacing(FramePacingMode.VSync, GameState.Playing, false, 60.0);
            Assert.AreEqual(0, unfocusedPlaying.VSyncCount);
            Assert.AreEqual(30, unfocusedPlaying.TargetFrameRate);

            // Focused Playing honors selected mode
            FramePacingDecision focusedVSync = DisplaySettingsService.ResolveFramePacing(FramePacingMode.VSync, GameState.Playing, true, 120.0);
            Assert.AreEqual(1, focusedVSync.VSyncCount);
            Assert.AreEqual(120, focusedVSync.TargetFrameRate);

            FramePacingDecision focused60 = DisplaySettingsService.ResolveFramePacing(FramePacingMode.Cap60, GameState.Playing, true, 144.0);
            Assert.AreEqual(0, focused60.VSyncCount);
            Assert.AreEqual(60, focused60.TargetFrameRate);

            FramePacingDecision focused120 = DisplaySettingsService.ResolveFramePacing(FramePacingMode.Cap120, GameState.Playing, true, 144.0);
            Assert.AreEqual(0, focused120.VSyncCount);
            Assert.AreEqual(120, focused120.TargetFrameRate);

            FramePacingDecision focused144 = DisplaySettingsService.ResolveFramePacing(FramePacingMode.Cap144, GameState.Playing, true, 240.0);
            Assert.AreEqual(0, focused144.VSyncCount);
            Assert.AreEqual(144, focused144.TargetFrameRate);

            // Quality preset resolution accounts for Editor vs Standalone quality lists
            Assert.AreEqual(2, DisplaySettingsService.ResolveQualityLevelIndex("Medium", new[] { "Mobile", "Low", "Medium", "High" }));
            Assert.AreEqual(1, DisplaySettingsService.ResolveQualityLevelIndex("Medium", new[] { "Low", "Medium", "High" }));
            Assert.AreEqual(0, DisplaySettingsService.ResolveQualityLevelIndex("Low", new[] { "Low", "Medium", "High" }));
            Assert.AreEqual(2, DisplaySettingsService.ResolveQualityLevelIndex("High", new[] { "Low", "Medium", "High" }));
        }

        [Test]
        public void UrpPcAssets_EnforcePerformanceGuardrails()
        {
            var mediumRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            Assert.IsNotNull(mediumRp, "PC_RPAsset.asset must load as UniversalRenderPipelineAsset");
            Assert.LessOrEqual(mediumRp.shadowCascadeCount, 2);
            Assert.LessOrEqual(mediumRp.shadowDistance, 70f);
            Assert.LessOrEqual(mediumRp.mainLightShadowmapResolution, 1024);
            Assert.IsFalse(mediumRp.supportsAdditionalLightShadows, "PC default should disable additional-light shadows");
            Assert.IsTrue(mediumRp.supportsLightCookies, "PC Medium enables directional light cookies for cloud shadows");

            var lowRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_Low_RPAsset.asset");
            var highRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_High_RPAsset.asset");
            Assert.IsNotNull(lowRp, "PC_Low_RPAsset.asset must load");
            Assert.IsNotNull(highRp, "PC_High_RPAsset.asset must load");
            Assert.IsFalse(lowRp.supportsLightCookies, "PC Low disables light cookies for performance");
            Assert.IsTrue(highRp.supportsLightCookies, "PC High enables directional light cookies for cloud shadows");
            Assert.LessOrEqual(lowRp.mainLightShadowmapResolution, 512);

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string rendererYaml = File.ReadAllText(Path.Combine(projectRoot, "Assets", "Settings", "PC_Renderer.asset"));
            Match activeMatch = Regex.Match(rendererYaml, @"^\s*m_Active:\s*(\d+)", RegexOptions.Multiline);
            Assert.IsTrue(activeMatch.Success);
            if (activeMatch.Groups[1].Value != "0")
            {
                Assert.IsTrue(Regex.IsMatch(rendererYaml, @"^\s*Downsample:\s*1\b", RegexOptions.Multiline), "Active SSAO on PC_Renderer must be downsampled");
                Assert.IsTrue(Regex.IsMatch(rendererYaml, @"^\s*AfterOpaque:\s*1\b", RegexOptions.Multiline), "Active SSAO on PC_Renderer should run AfterOpaque");
            }

            string[] qualityNames = QualitySettings.names;
            CollectionAssert.Contains(qualityNames, "Low");
            CollectionAssert.Contains(qualityNames, "Medium");
            CollectionAssert.Contains(qualityNames, "High");

            string qualityYaml = File.ReadAllText(Path.Combine(projectRoot, "ProjectSettings", "QualitySettings.asset"));
            Assert.IsTrue(Regex.IsMatch(qualityYaml, @"name:\s*Low[\s\S]*?vSyncCount:\s*1", RegexOptions.Multiline));
            Assert.IsTrue(Regex.IsMatch(qualityYaml, @"name:\s*Medium[\s\S]*?vSyncCount:\s*1", RegexOptions.Multiline));
            Assert.IsTrue(Regex.IsMatch(qualityYaml, @"name:\s*High[\s\S]*?vSyncCount:\s*1", RegexOptions.Multiline));
        }

        [Test]
        public void SpatialHashGrid_InsertMoveQuery_MatchesBruteForceOn500RandomPoints()
        {
            const int pointCount = 500;
            var rng = new System.Random(42);
            var xs = new float[pointCount];
            var zs = new float[pointCount];
            var grid = new SpatialHashGrid<int>(4f, pointCount);

            for (int i = 0; i < pointCount; i++)
            {
                xs[i] = (float)(rng.NextDouble() * 120.0 - 60.0);
                zs[i] = (float)(rng.NextDouble() * 120.0 - 60.0);
                grid.Insert(i, xs[i], zs[i]);
            }

            float[] radii = { 0.95f, 4.0f, 10.0f, 18.0f };
            var gridResults = new List<int>(128);
            var bruteSet = new HashSet<int>();
            var gridSet = new HashSet<int>();

            void AssertMatchesBrute(int queryCount)
            {
                for (int q = 0; q < queryCount; q++)
                {
                    float qx = (float)(rng.NextDouble() * 120.0 - 60.0);
                    float qz = (float)(rng.NextDouble() * 120.0 - 60.0);
                    float rad = radii[q % radii.Length];
                    float rSq = rad * rad;

                    grid.QueryRadius(qx, qz, rad, gridResults);
                    gridSet.Clear();
                    for (int i = 0; i < gridResults.Count; i++) gridSet.Add(gridResults[i]);

                    bruteSet.Clear();
                    for (int i = 0; i < pointCount; i++)
                    {
                        float dx = qx - xs[i];
                        float dz = qz - zs[i];
                        if (dx * dx + dz * dz <= rSq) bruteSet.Add(i);
                    }

                    Assert.AreEqual(bruteSet.Count, gridResults.Count, $"Duplicate or missing entries for query {q} r={rad}");
                    Assert.IsTrue(bruteSet.SetEquals(gridSet), $"SpatialHashGrid mismatch vs brute force for query {q} r={rad}");
                }
            }

            AssertMatchesBrute(50);

            // Move half of the points, rebuild, and re-verify equivalence
            grid.Clear();
            for (int i = 0; i < pointCount; i++)
            {
                if (i < pointCount / 2)
                {
                    xs[i] = (float)(rng.NextDouble() * 120.0 - 60.0);
                    zs[i] = (float)(rng.NextDouble() * 120.0 - 60.0);
                }
                grid.Insert(i, xs[i], zs[i]);
            }

            AssertMatchesBrute(20);
        }

        [Test]
        public void WebGL_UrpPipelineAndBuildScript_GuaranteeMobilePipelineIncluded()
        {
            var mobileRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            Assert.IsNotNull(mobileRp, "Mobile_RPAsset.asset must load as UniversalRenderPipelineAsset for WebGL");
            Assert.IsTrue(mobileRp.supportsLightCookies, "Mobile_RPAsset must support light cookies for sun/cloud shadows");

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;

            string graphicsYaml = File.ReadAllText(Path.Combine(projectRoot, "ProjectSettings", "GraphicsSettings.asset"));
            Assert.IsTrue(
                graphicsYaml.Contains("m_CustomRenderPipeline: {fileID: 11400000, guid: 5e6cbd92db86f4b18aec3ed561671858, type: 2}"),
                "GraphicsSettings.m_CustomRenderPipeline must point to Mobile_RPAsset so WebGL never boots without a fallback URP asset");

            string qualityYaml = File.ReadAllText(Path.Combine(projectRoot, "ProjectSettings", "QualitySettings.asset"));
            Assert.IsTrue(
                Regex.IsMatch(qualityYaml, @"m_PerPlatformDefaultQuality:[\s\S]*?^\s*WebGL:\s*0\b", RegexOptions.Multiline),
                "QualitySettings must map WebGL default quality to index 0 (Mobile)");
            Match mobileBlock = Regex.Match(qualityYaml, @"name:\s*Mobile[\s\S]*?excludedTargetPlatforms:([\s\S]*?)-\s*serializedVersion:\s*5\s*\r?\n\s*name:\s*Low");
            Assert.IsTrue(mobileBlock.Success, "Could not locate Mobile quality block in QualitySettings.asset");
            Assert.IsFalse(mobileBlock.Groups[1].Value.Contains("WebGL"), "Mobile quality tier must NOT exclude WebGL");

            string sceneBuilderCs = File.ReadAllText(Path.Combine(projectRoot, "Assets", "Editor", "SunnySettlersSceneBuilder.cs"));
            Match webglMethod = Regex.Match(sceneBuilderCs, @"BuildWebGLBatch\(\)[\s\S]*?BuildPipeline\.BuildPlayer\(options\)");
            Assert.IsTrue(webglMethod.Success, "Could not locate BuildWebGLBatch() up to BuildPipeline.BuildPlayer(options)");
            Assert.IsTrue(
                webglMethod.Value.Contains("SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL)"),
                "BuildWebGLBatch must switch active build target to WebGL before BuildPipeline.BuildPlayer so URP includes Mobile_RPAsset");
        }
    }
}
