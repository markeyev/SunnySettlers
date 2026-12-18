using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SunnySettlers.CameraRig;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Networking;
using SunnySettlers.World;
using UnityEngine;

namespace SunnySettlers.Tests.EditMode
{
    public class EconomyAndConfigTests
    {
        [Test]
        public void FactionEconomy_ReserveConsumeRefund_MaintainsInvariants()
        {
            var econ = new FactionEconomy(Faction.Blue, 12, 6, 8);
            int notifications = 0;
            econ.OnChanged += _ => notifications++;

            Assert.IsTrue(econ.CanAfford(4, 3, 2));
            Assert.IsFalse(econ.CanAfford(13, 0, 0));

            Assert.IsTrue(econ.TryReserve(4, 3, 2));
            Assert.AreEqual(8, econ.Wood);
            Assert.AreEqual(3, econ.Stone);
            Assert.AreEqual(6, econ.Food);
            Assert.AreEqual(4, econ.ReservedWood);
            Assert.AreEqual(3, econ.ReservedStone);

            econ.ConsumeReserved(2, 1);
            Assert.AreEqual(2, econ.ReservedWood);
            Assert.AreEqual(2, econ.ReservedStone);

            econ.RefundReserved(2, 2);
            Assert.AreEqual(0, econ.ReservedWood);
            Assert.AreEqual(0, econ.ReservedStone);
            Assert.AreEqual(10, econ.Wood);
            Assert.AreEqual(5, econ.Stone);

            Assert.IsFalse(econ.TryConsumeImmediate(99, 0, 0));
            Assert.IsTrue(econ.TryConsumeImmediate(2, 1, 2));
            Assert.AreEqual(8, econ.Wood);
            Assert.AreEqual(4, econ.Stone);
            Assert.AreEqual(4, econ.Food);

            econ.AddResource(ResourceType.Wood, 5);
            Assert.AreEqual(13, econ.Wood);
            Assert.GreaterOrEqual(notifications, 5);
        }

        [Test]
        public void GameConfig_BuildingCaps_EnforcePathfinderMaxOneAndZoneScaling()
        {
            BuildingType[] allTypes = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            for (int z = 1; z <= 10; z++)
            {
                for (int i = 0; i < allTypes.Length; i++)
                {
                    BuildingType t = allTypes[i];
                    int cap = GameConfig.GetMaxBuildingsAllowed(t, z);
                    if (t == BuildingType.PathfinderLodge || t == BuildingType.TownHall)
                    {
                        Assert.AreEqual(1, cap, $"{t} cap must stay 1 regardless of zones ({z})");
                    }
                    else
                    {
                        Assert.AreEqual(z, cap, $"{t} cap should match occupied zones ({z})");
                    }
                }
            }
        }

        [Test]
        public void GameConfig_ResourceBudget_AndMultipliers_AreValid()
        {
            GameConfig.MapResourceBudget budget = GameConfig.ComputeMapResourceBudget();
            Assert.AreEqual(GameConfig.TotalZones, budget.TotalZones);
            Assert.Greater(budget.HeartlandStone, 0);
            Assert.Greater(budget.TargetTotalTrees, budget.HeartlandTrees * 2);
            Assert.GreaterOrEqual(budget.NeutralRockyPairCount, 1);
            Assert.GreaterOrEqual(budget.FishShoalCount, 2);
            Assert.GreaterOrEqual(budget.FertileFieldPairs, 1);

            Assert.AreEqual(25, GameConfig.GetStorageCap(1));
            Assert.AreEqual(80, GameConfig.GetStorageCap(20));

            Assert.Greater(GameConfig.GetForestDensityMultiplier(10), GameConfig.GetForestDensityMultiplier(0));
            Assert.Greater(GameConfig.GetFarmTreeMultiplier(0), GameConfig.GetFarmTreeMultiplier(10));
            Assert.Greater(GameConfig.GetFishingBridgeMultiplier(false), GameConfig.GetFishingBridgeMultiplier(true));
            Assert.AreEqual(0, GameConfig.GetArmyFoodUpkeep(0));
            Assert.Greater(GameConfig.GetArmyFoodUpkeep(4), 0);
        }

        [Test]
        public void BuildingRotation_ComputeFacingZoneCenter_AlignsFrontDoorMinusZ()
        {
            Vector3 center = new Vector3(-25f, 1.5f, -25f);
            Assert.AreEqual(Quaternion.identity, SunnySettlers.World.TerritorySystem.ComputeFacingZoneCenterRotation(center, center));

            Vector3[] offsets =
            {
                new Vector3(0f, 0f, 8f),
                new Vector3(0f, 0f, -8f),
                new Vector3(8f, 0f, 0f),
                new Vector3(-8f, 0f, 0f),
                new Vector3(6f, 0f, -5f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 pos = center + offsets[i];
                Quaternion rot = SunnySettlers.World.TerritorySystem.ComputeFacingZoneCenterRotation(pos, center);
                Vector3 doorDir = -(rot * Vector3.forward);
                Vector3 expected = new Vector3(center.x - pos.x, 0f, center.z - pos.z).normalized;
                Assert.Greater(Vector3.Dot(doorDir, expected), 0.999f, $"Front door -Z mismatch for offset {offsets[i]}");
            }
        }

        [Test]
        public void PathfinderForage_ConfigAndRollHelper_EnforceRespawnPeriodAnd50PercentChance()
        {
            Assert.AreEqual(95f, GameConfig.TreeRegrowDuration, 0.001f);
            Assert.AreEqual(46f, GameConfig.DeerBaseRespawnDuration, 0.001f);
            Assert.AreEqual(GameConfig.DeerBaseRespawnDuration, GameConfig.PathfinderForageInterval, 0.001f);
            Assert.AreEqual(0.50f, GameConfig.PathfinderForageSuccessChance, 0.001f);

            Assert.IsTrue(GameConfig.TryRollPathfinderForage(0.00f, 0, out ResourceType r0));
            Assert.AreEqual(ResourceType.Wood, r0);
            Assert.IsTrue(GameConfig.TryRollPathfinderForage(0.49f, 1, out ResourceType r1));
            Assert.AreEqual(ResourceType.Stone, r1);
            Assert.IsTrue(GameConfig.TryRollPathfinderForage(0.25f, 2, out ResourceType r2));
            Assert.AreEqual(ResourceType.Food, r2);

            Assert.IsFalse(GameConfig.TryRollPathfinderForage(0.50f, 0, out _));
            Assert.IsFalse(GameConfig.TryRollPathfinderForage(0.99f, 1, out _));
        }

        [Test]
        public void DioramaCamera_ZoomMath_NormalizesScrollScalesProportionallyAndClamps()
        {
            Assert.AreEqual(0f, DioramaCameraController.NormalizeScrollDelta(0f), 1e-4f);
            Assert.AreEqual(1f, DioramaCameraController.NormalizeScrollDelta(1f), 1e-4f);
            Assert.AreEqual(-1f, DioramaCameraController.NormalizeScrollDelta(-1f), 1e-4f);
            Assert.AreEqual(0.25f, DioramaCameraController.NormalizeScrollDelta(0.25f), 1e-4f);
            Assert.AreEqual(1f, DioramaCameraController.NormalizeScrollDelta(120f), 1e-4f);
            Assert.AreEqual(-1f, DioramaCameraController.NormalizeScrollDelta(-120f), 1e-4f);
            Assert.AreEqual(4f, DioramaCameraController.NormalizeScrollDelta(20f), 1e-4f);

            float dIn = DioramaCameraController.ComputeNextZoomDistance(30f, 1f);
            Assert.LessOrEqual(dIn, 27.0f, "Single +1 scroll notch from 30m should zoom in noticeably (>= 3m)");

            float dOut = DioramaCameraController.ComputeNextZoomDistance(30f, -1f);
            Assert.GreaterOrEqual(dOut, 33.5f, "Single -1 scroll notch from 30m should zoom out noticeably");

            float dMin = 30f;
            for (int i = 0; i < 30; i++) dMin = DioramaCameraController.ComputeNextZoomDistance(dMin, 1f);
            Assert.AreEqual(DioramaCameraController.MinZoomDistance, dMin, 1e-3f);

            float dMax = 30f;
            for (int i = 0; i < 30; i++) dMax = DioramaCameraController.ComputeNextZoomDistance(dMax, -1f);
            Assert.AreEqual(DioramaCameraController.MaxZoomDistance, dMax, 1e-3f);

            float lowPitch = DioramaCameraController.ComputeBasePitchForDistance(DioramaCameraController.MinZoomDistance);
            float highPitch = DioramaCameraController.ComputeBasePitchForDistance(DioramaCameraController.MaxZoomDistance);
            Assert.AreEqual(28f, lowPitch, 0.1f);
            Assert.AreEqual(52f, highPitch, 0.1f);
        }

        [Test]
        public void FactionUtility_GetEnemy_IsSymmetric()
        {
            Assert.AreEqual(Faction.Red, FactionUtility.GetEnemy(Faction.Blue));
            Assert.AreEqual(Faction.Blue, FactionUtility.GetEnemy(Faction.Red));
            Assert.AreEqual(Faction.None, FactionUtility.GetEnemy(Faction.None));
            Assert.AreEqual("Blue", FactionUtility.GetDisplayName(Faction.Blue));
            Assert.AreEqual("Red", FactionUtility.GetDisplayName(Faction.Red));
        }

        [Test]
        public void GameConfig_StartingBalance_IsSymmetricBetweenBlueAndRed()
        {
            Assert.AreEqual(GameConfig.StartingBlueWood, GameConfig.StartingRedWood);
            Assert.AreEqual(GameConfig.StartingBlueStone, GameConfig.StartingRedStone);
            Assert.AreEqual(GameConfig.StartingBlueFood, GameConfig.StartingRedFood);
            Assert.AreEqual(GameConfig.GetStartingSoldiers(Faction.Blue), GameConfig.GetStartingSoldiers(Faction.Red));
            Assert.AreEqual(GameConfig.GetMaxSoldiers(Faction.Blue), GameConfig.GetMaxSoldiers(Faction.Red));
            Assert.AreEqual(GameConfig.GetSoldierTrainDuration(Faction.Blue), GameConfig.GetSoldierTrainDuration(Faction.Red), 1e-4f);
        }

        [Test]
        public void PvPConfig_BudgetsAndSnapshotSize_MatchNetworkingDecisionRecord()
        {
            Assert.AreEqual(4, PvPConfig.MaxPlayers);
            Assert.LessOrEqual(PvPConfig.MaxRelevantObjects, 240);
            Assert.GreaterOrEqual(PvPConfig.UnitSnapshotRateHz, 10f);
            Assert.LessOrEqual(PvPConfig.UnitSnapshotRateHz, 20f);
            Assert.LessOrEqual(PvPConfig.TargetMaxBandwidthKBps, 40f);
            Assert.LessOrEqual(Marshal.SizeOf<PvPEconomySnapshot>(), 128);
        }

        [Test]
        public void FogOfWar_BitmaskPackUnpack_CoversAll25Zones()
        {
            var go = new GameObject("TempFogBitmaskTest");
            try
            {
                var fog = go.AddComponent<FogOfWarSystem>();
                fog.Initialize(null, null, Faction.Blue);
                fog.RevealZone(Faction.Blue, new Vector2Int(0, 0));
                fog.RevealZone(Faction.Blue, new Vector2Int(2, 2));
                fog.RevealZone(Faction.Blue, new Vector2Int(4, 4));

                uint blueMask = fog.PackExploredBitmask(Faction.Blue);
                Assert.AreNotEqual(0u, blueMask);

                fog.ApplyExploredBitmask(Faction.Red, blueMask);
                Assert.IsTrue(fog.IsZoneExplored(Faction.Red, new Vector2Int(0, 0)));
                Assert.IsTrue(fog.IsZoneExplored(Faction.Red, new Vector2Int(2, 2)));
                Assert.IsTrue(fog.IsZoneExplored(Faction.Red, new Vector2Int(4, 4)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PvPBuildingSnapshot_TrainProgressEncoding_RoundTripsCleanly()
        {
            byte notTraining = PvPBuildingSnapshot.EncodeTrainProgress(false, 0.75f);
            Assert.AreEqual(255, notTraining);
            PvPBuildingSnapshot.DecodeTrainProgress(notTraining, out bool isT, out float prog);
            Assert.IsFalse(isT);
            Assert.AreEqual(0f, prog, 1e-4f);

            foreach (float sample in new[] { 0f, 0.25f, 0.50f, 0.85f, 1f })
            {
                byte enc = PvPBuildingSnapshot.EncodeTrainProgress(true, sample);
                Assert.LessOrEqual(enc, 254);
                PvPBuildingSnapshot.DecodeTrainProgress(enc, out isT, out prog);
                Assert.IsTrue(isT);
                Assert.AreEqual(sample, prog, 0.005f);
            }
        }

        [Test]
        public void PvPNetworkController_TryResolveClientVictory_HandlesPendingAndBothWinners()
        {
            Assert.IsFalse(PvPConfig.TryResolveClientVictory(Faction.None, Faction.Red, out bool pendingWon));
            Assert.IsFalse(pendingWon);

            Assert.IsTrue(PvPConfig.TryResolveClientVictory(Faction.Red, Faction.Red, out bool redClientWon));
            Assert.IsTrue(redClientWon, "Red client must receive Victory when WinnerFaction is Red");

            Assert.IsTrue(PvPConfig.TryResolveClientVictory(Faction.Blue, Faction.Red, out bool blueWonVsRedClient));
            Assert.IsFalse(blueWonVsRedClient, "Red client must receive Defeat when WinnerFaction is Blue");

            Assert.IsTrue(PvPConfig.TryResolveClientVictory(Faction.Blue, Faction.Blue, out bool blueHostWon));
            Assert.IsTrue(blueHostWon);

            Assert.IsTrue(PvPConfig.TryResolveClientVictory(Faction.Red, Faction.Blue, out bool redWonVsBlueHost));
            Assert.IsFalse(redWonVsBlueHost);
        }

        [Test]
        public void ApplicationVersion_MatchesSemVerAndProjectSettingsBundleVersion()
        {
            Assert.IsTrue(
                Regex.IsMatch(Application.version, @"^\d+\.\d+\.\d+$"),
                $"Application.version '{Application.version}' must match SemVer X.Y.Z");

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string settingsPath = Path.Combine(projectRoot, "ProjectSettings", "ProjectSettings.asset");
            Assert.IsTrue(File.Exists(settingsPath), $"Missing ProjectSettings.asset at {settingsPath}");

            string content = File.ReadAllText(settingsPath);
            Match m = Regex.Match(content, @"^\s*bundleVersion:\s*(\S+)\s*$", RegexOptions.Multiline);
            Assert.IsTrue(m.Success, "Could not find bundleVersion in ProjectSettings.asset");
            Assert.AreEqual(m.Groups[1].Value, Application.version, "Application.version must match ProjectSettings bundleVersion");
        }

        [Test]
        public void SoldierCap_ScalesWithPopulationAt1Per2Point3()
        {
            Assert.AreEqual(0, GameConfig.GetMaxSoldiersForPopulation(0));
            Assert.AreEqual(0, GameConfig.GetMaxSoldiersForPopulation(2));
            Assert.AreEqual(1, GameConfig.GetMaxSoldiersForPopulation(3));
            Assert.AreEqual(2, GameConfig.GetMaxSoldiersForPopulation(5));
            Assert.AreEqual(3, GameConfig.GetMaxSoldiersForPopulation(7));
            Assert.AreEqual(3, GameConfig.GetMaxSoldiersForPopulation(9));
            Assert.AreEqual(4, GameConfig.GetMaxSoldiersForPopulation(10));
            Assert.AreEqual(8, GameConfig.GetMaxSoldiersForPopulation(19));
            Assert.AreEqual(10, GameConfig.GetMaxSoldiersForPopulation(23));
            Assert.AreEqual(20, GameConfig.GetMaxSoldiersForPopulation(46));
        }

        [Test]
        public void DefenseTower_StrongerDefensiveStats_AreBalanced()
        {
            BuildingSpec tower = GameConfig.GetSpec(BuildingType.DefenseTower);
            Assert.AreEqual(320f, tower.MaxHp, 0.01f);
            Assert.AreEqual(28f, GameConfig.TowerArrowDamage, 0.01f);
            Assert.AreEqual(1.45f, GameConfig.TowerArrowCooldown, 0.01f);
            Assert.AreEqual(19.5f, GameConfig.TowerDefenseRange, 0.01f);
            Assert.AreEqual(21.0f, GameConfig.TownHallDefenseRange, 0.01f);
            Assert.Less(GameConfig.TowerArrowDamage, GameConfig.SoldierMaxHp);
        }

        [Test]
        public void AttackCursorTexture_IsReadable32x32WithVisiblePixels()
        {
            Texture2D tex = SunnySettlers.UI.ToyIconGenerator.GetAttackCursorTexture();
            Assert.IsNotNull(tex);
            Assert.AreEqual(32, tex.width);
            Assert.AreEqual(32, tex.height);
            Assert.IsTrue(tex.isReadable, "Attack cursor texture must remain CPU readable for Cursor.SetCursor");

            Color corner = tex.GetPixel(0, 31);
            Assert.Less(corner.a, 0.05f, "Background corners of cursor texture should be transparent");

            int opaqueCount = 0;
            Color[] pixels = tex.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > 0.8f) opaqueCount++;
            }
            Assert.Greater(opaqueCount, 60, "Crossed-swords cursor icon must draw clearly visible opaque artwork");
        }

        [Test]
        public void BridgesOpenConfig_IsTenMinutesInGameAndFormatsCountdown()
        {
            Assert.AreEqual(600f, GameConfig.BridgesOpenMatchSeconds, 0.01f);
            Assert.AreEqual("10:00", GameConfig.FormatCountdownMMSS(600f));
            Assert.AreEqual("5:00", GameConfig.FormatCountdownMMSS(300f));
            Assert.AreEqual("0:05", GameConfig.FormatCountdownMMSS(4.2f));
            Assert.AreEqual("0:00", GameConfig.FormatCountdownMMSS(0f));
        }

        [Test]
        public void TerrainPathWearSystem_AppearsAfterTwentyPasses_RestartsTimerAndExpiresAfterThreeMinutes()
        {
            using var wear = new TerrainPathWearSystem(96f);
            Vector3 ptA = new Vector3(12f, 0f, -8f);
            Vector3 ptB = new Vector3(18f, 0f, -8f);
            Vector3 mid = (ptA + ptB) * 0.5f;

            // Passes 1..19 stay invisible (< 20 passes required)
            for (int p = 0; p < 19; p++)
            {
                wear.StampPreviewPath(ptA, ptB, passes: 1, stepTime: 10f);
                wear.Tick(10f, 1f, forceUpload: true);
                Assert.AreEqual(0, wear.GetMaskByte(mid), $"Pass {p + 1} must remain grass (< 20 passes)");
            }

            // Pass 20 crosses threshold and renders sandy wear
            wear.StampPreviewPath(ptA, ptB, passes: 1, stepTime: 10f);
            wear.Tick(10f, 1f, forceUpload: true);
            byte wearAt20 = wear.GetMaskByte(mid);
            Assert.Greater(wearAt20, 0, "20th pass must activate sandy pathway wear mask");

            // 32nd pass wears deeper/richer than 20th pass
            wear.StampPreviewPath(ptA, ptB, passes: 12, stepTime: 10f);
            wear.Tick(10f, 1f, forceUpload: true);
            byte wearAt32 = wear.GetMaskByte(mid);
            Assert.GreaterOrEqual(wearAt32, wearAt20);

            // Re-walking at t = 150s restarts the 3-minute (180s) timer -> still visible at t = 300s!
            wear.StampPreviewPath(ptA, ptB, passes: 1, stepTime: 150f);
            wear.Tick(300f, 1f, forceUpload: true);
            Assert.Greater(wear.GetMaskByte(mid), 0, "Walking again at t=150s must restart the 180s expiry clock past t=300s");

            // Fades softly near end of restarted timer (t = 320s -> 170s elapsed, 10s left) and clears at t = 331s
            wear.Tick(320f, 1f, forceUpload: true);
            byte fading = wear.GetMaskByte(mid);
            Assert.Greater(fading, 0);
            Assert.Less(fading, wearAt32);

            wear.Tick(331f, 1f, forceUpload: true);
            Assert.AreEqual(0, wear.GetMaskByte(mid), "Pathway must expire back to 0 after 180s without traffic");
            Assert.AreEqual(0, wear.GetPassCount(mid));
        }

        [Test]
        public void BrandingAndNaming_UsesCanonicalBuildingAndModeCopy()
        {
            Assert.AreEqual("Town Hall", GameConfig.GetSpec(BuildingType.TownHall).DisplayName);
            Assert.AreEqual("Woodcutter's Hut", GameConfig.GetSpec(BuildingType.Woodcutter).DisplayName);
            Assert.AreEqual("Stone Quarry", GameConfig.GetSpec(BuildingType.StoneQuarry).DisplayName);
            Assert.AreEqual("Hunter's Lodge", GameConfig.GetSpec(BuildingType.HunterLodge).DisplayName);
            Assert.AreEqual("Farm", GameConfig.GetSpec(BuildingType.Farm).DisplayName);
            Assert.AreEqual("Fisherman's Hut", GameConfig.GetSpec(BuildingType.FishermanHut).DisplayName);
            Assert.AreEqual("Barracks", GameConfig.GetSpec(BuildingType.Barracks).DisplayName);
            Assert.AreEqual("Watchtower", GameConfig.GetSpec(BuildingType.DefenseTower).DisplayName);
            Assert.AreEqual("Pathfinder's Lodge", GameConfig.GetSpec(BuildingType.PathfinderLodge).DisplayName);
            Assert.AreEqual("Militia Bellhouse", GameConfig.GetSpec(BuildingType.MilitiaGarrison).DisplayName);

            string[] bannedInSpecs =
            {
                "Defense Tower",
                "Militia Reserve",
                "Citizen Militia",
                "Heartland",
                "every 46s",
                "(10-26)",
                "1000 HP"
            };
            foreach (BuildingType bType in Enum.GetValues(typeof(BuildingType)))
            {
                BuildingSpec spec = GameConfig.GetSpec(bType);
                foreach (string banned in bannedInSpecs)
                {
                    Assert.IsFalse(spec.DisplayName.Contains(banned), $"{bType} DisplayName contains legacy '{banned}'");
                    Assert.IsFalse(spec.ShortSummary.Contains(banned), $"{bType} ShortSummary contains legacy '{banned}'");
                }
            }

            Assert.AreEqual("1v1 Duel", SunnySettlers.UI.GameShellUI.GetFriendlyFormatName(MatchFormat.Duel1v1));
            Assert.AreEqual("3-Player Free-for-All", SunnySettlers.UI.GameShellUI.GetFriendlyFormatName(MatchFormat.FreeForAll3P));
            Assert.AreEqual("2v2 Teams", SunnySettlers.UI.GameShellUI.GetFriendlyFormatName(MatchFormat.Teams2v2));
            Assert.AreEqual("4-Player Free-for-All", SunnySettlers.UI.GameShellUI.GetFriendlyFormatName(MatchFormat.FreeForAll4P));
            Assert.AreEqual("Ranked 1v1", MatchQueueUtility.ToDisplayName(MatchQueueType.Ranked));
            Assert.AreEqual("Casual 1v1", MatchQueueUtility.ToDisplayName(MatchQueueType.Casual));
            Assert.AreEqual("3-Player Free-for-All", MatchQueueUtility.ToDisplayName(MatchQueueType.Public3P));
            Assert.AreEqual("2v2 Teams", MatchQueueUtility.ToDisplayName(MatchQueueType.Public4PTeams2v2));
            Assert.AreEqual("4-Player Free-for-All", MatchQueueUtility.ToDisplayName(MatchQueueType.Public4PFreeForAll));
        }

        [Test]
        public void RallyCursorTexture_IsReadable32x32WithVisiblePixels()
        {
            Texture2D atk = SunnySettlers.UI.ToyIconGenerator.GetAttackCursorTexture();
            Texture2D tex = SunnySettlers.UI.ToyIconGenerator.GetRallyCursorTexture();
            Assert.IsNotNull(tex);
            Assert.AreEqual(32, tex.width);
            Assert.AreEqual(32, tex.height);
            Assert.IsTrue(tex.isReadable, "Rally cursor texture must remain CPU readable for Cursor.SetCursor");

            Color corner = tex.GetPixel(0, 31);
            Assert.Less(corner.a, 0.05f, "Background corners of rally cursor texture should be transparent");

            int opaqueCount = 0;
            bool differsFromAttack = false;
            Color[] pixels = tex.GetPixels();
            Color[] atkPixels = atk.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > 0.8f) opaqueCount++;
                if (pixels[i] != atkPixels[i]) differsFromAttack = true;
            }
            Assert.Greater(opaqueCount, 60, "Rally banner cursor icon must draw clearly visible opaque artwork");
            Assert.IsTrue(differsFromAttack, "Rally cursor texture must be visually distinct from Attack cursor texture");
        }

        [Test]
        public void TownHall_HasAtLeastThreeTimesWatchtowerHp()
        {
            BuildingSpec hall = GameConfig.GetSpec(BuildingType.TownHall);
            BuildingSpec tower = GameConfig.GetSpec(BuildingType.DefenseTower);
            Assert.AreEqual(1000f, hall.MaxHp, 0.01f);
            Assert.GreaterOrEqual(hall.MaxHp, tower.MaxHp * 3f,
                "Town Hall must have at least 3x Watchtower HP.");
        }

        [Test]
        public void FormatBuildCost_OmitsZeroStone_AndFormatsBothWhenNonZero()
        {
            Assert.AreEqual("2 Wood", GameConfig.FormatBuildCost(2, 0));
            Assert.AreEqual("3 Wood", GameConfig.FormatBuildCost(3, 0));
            Assert.AreEqual("10 Wood", GameConfig.FormatBuildCost(10, 0));
            Assert.AreEqual("4 Wood & 3 Stone", GameConfig.FormatBuildCost(4, 3));
            Assert.AreEqual("2 Stone", GameConfig.FormatBuildCost(0, 2));
            Assert.AreEqual("Free", GameConfig.FormatBuildCost(0, 0));

            Assert.AreEqual("2W", GameConfig.FormatBuildCostShort(2, 0));
            Assert.AreEqual("+2W", GameConfig.FormatBuildCostShort(2, 0, "+", " "));
            Assert.AreEqual("4W & 3S", GameConfig.FormatBuildCostShort(4, 3));
            Assert.AreEqual("+4W +3S", GameConfig.FormatBuildCostShort(4, 3, "+", " "));

            BuildingType[] woodOnly =
            {
                BuildingType.Woodcutter,
                BuildingType.StoneQuarry,
                BuildingType.PathfinderLodge,
                BuildingType.MilitiaGarrison
            };
            for (int i = 0; i < woodOnly.Length; i++)
            {
                BuildingSpec spec = GameConfig.GetSpec(woodOnly[i]);
                string formatted = GameConfig.FormatBuildCost(spec.WoodCost, spec.StoneCost);
                Assert.IsFalse(formatted.Contains("Stone"), $"{woodOnly[i]} cost '{formatted}' must not mention 0 Stone.");
            }
        }

        [Test]
        public void CombatMessageFormatter_CoversAllNoticeKindsAndPerspectives_NeverMislabelsYourOrAlert()
        {
            var kinds = (CombatNoticeKind[])Enum.GetValues(typeof(CombatNoticeKind));
            for (int i = 0; i < kinds.Length; i++)
            {
                var notice = new CombatNotice
                {
                    Kind = kinds[i],
                    Attacker = Faction.Gold,
                    Defender = Faction.Red,
                    Zone = new Vector2Int(2, 2),
                    Count = 4,
                    Wood = 4,
                    Stone = 3
                };

                // 1. Third-party fogged (Blue watching Gold vs Red while fogged):
                bool fogShown = CombatMessageFormatter.TryFormat(notice, Faction.Blue, false, false, false, out string fogMsg, out bool fogAlert);
                if (kinds[i] == CombatNoticeKind.KingdomEliminated)
                {
                    Assert.IsTrue(fogShown);
                    Assert.IsFalse(fogAlert);
                    StringAssert.Contains("Red", fogMsg);
                }
                else
                {
                    Assert.IsFalse(fogShown, $"{kinds[i]} should stay hidden for fogged third-party viewer");
                }

                // 2. Third-party explored (Blue watching Gold vs Red): NEVER say "your" or "our", NEVER alert
                bool expShown = CombatMessageFormatter.TryFormat(notice, Faction.Blue, false, false, true, out string expMsg, out bool expAlert);
                if (expShown)
                {
                    Assert.IsFalse(expAlert, $"{kinds[i]} must not raise a defensive ALERT for third-party viewer");
                    StringAssert.DoesNotContain("your", expMsg.ToLowerInvariant(), $"{kinds[i]} third-party '{expMsg}' leaked 'your'");
                    StringAssert.DoesNotContain("our", expMsg.ToLowerInvariant(), $"{kinds[i]} third-party '{expMsg}' leaked 'our'");
                }

                // 3. Direct defender (Red watching Gold attack Red)
                Assert.IsTrue(CombatMessageFormatter.TryFormat(notice, Faction.Red, false, false, true, out string defMsg, out bool defAlert));
                if (kinds[i] == CombatNoticeKind.BorderAttackStarted || kinds[i] == CombatNoticeKind.MilitiaSiegeStarted)
                {
                    Assert.IsTrue(defAlert, $"{kinds[i]} must alert the defender");
                    StringAssert.Contains("your", defMsg.ToLowerInvariant());
                    StringAssert.Contains("Gold", defMsg);
                }

                // 4. Direct attacker (Gold watching Gold attack Red)
                if (kinds[i] != CombatNoticeKind.KingdomEliminated)
                {
                    Assert.IsTrue(CombatMessageFormatter.TryFormat(notice, Faction.Gold, false, false, true, out string atkMsg, out _));
                    StringAssert.Contains("Red", atkMsg);
                }

                // 5. Ally defender (Blue allied with Red watching Gold attack Red in 2v2)
                Assert.IsTrue(CombatMessageFormatter.TryFormat(notice, Faction.Blue, false, true, true, out string allyDefMsg, out bool allyDefAlert));
                if (kinds[i] == CombatNoticeKind.BorderAttackStarted || kinds[i] == CombatNoticeKind.MilitiaSiegeStarted || kinds[i] == CombatNoticeKind.KingdomEliminated)
                {
                    Assert.IsTrue(allyDefAlert);
                    StringAssert.Contains("Red", allyDefMsg);
                }
            }
        }
    }
}
