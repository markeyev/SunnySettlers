using System.Collections.Generic;
using NUnit.Framework;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Networking;
using SunnySettlers.World;
using UnityEngine;

namespace SunnySettlers.Tests.EditMode
{
    public class ZoneFenceAndCollisionTests
    {
        [Test]
        public void MilitiaGarrison_SpecCooldownAndCounterConfigMatchBalance()
        {
            BuildingSpec spec = GameConfig.GetSpec(BuildingType.MilitiaGarrison);
            Assert.AreEqual(BuildingType.MilitiaGarrison, spec.Type);
            Assert.AreEqual("9", spec.Hotkey);
            Assert.AreEqual(10, spec.WoodCost);
            Assert.AreEqual(0, spec.StoneCost);
            Assert.AreEqual(1000f, spec.MaxHp, 0.01f);
            Assert.Greater(spec.BuildWorkSeconds, 0f, "Militia Reserve must require real construction time.");
            Assert.AreEqual(60f, GameConfig.MilitiaRebuildCooldownSeconds, 0.01f);
            Assert.AreEqual(4, GameConfig.MilitiaDefenderVisualCount);
        }

        [Test]
        public void ZoneCooldownTracker_TicksAndNetworkSnapshotsCleanly()
        {
            var go = new GameObject("TestCooldownTracker");
            try
            {
                var tracker = go.AddComponent<ZoneFenceSystem>();
                tracker.Initialize(null, null, null);

                var z = new Vector2Int(1, 2);
                Assert.AreEqual(0f, tracker.GetCooldownRemaining(z), 0.001f);

                tracker.StartCooldown(z, 60f);
                tracker.SetZoneUnderSiege(z, true);
                Assert.AreEqual(60f, tracker.GetCooldownRemaining(z), 0.01f);

                tracker.TickCooldownsAndState(15f);
                Assert.AreEqual(45f, tracker.GetCooldownRemaining(z), 0.01f);

                tracker.ApplyNetworkSnapshot(z, false, 12.5f);
                ZoneFenceData zd = tracker.GetZoneData(z);
                Assert.IsNotNull(zd);
                Assert.IsFalse(zd.UnderSiege);
                Assert.AreEqual(12.5f, zd.CooldownRemaining, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BuildingCollision_ClampsAndSteersAroundFootprintsWithoutBlockingWorkPoints()
        {
            foreach (BuildingType t in System.Enum.GetValues(typeof(BuildingType)))
            {
                BuildingSpec spec = GameConfig.GetSpec(t);
                float colR = GameConfig.GetBuildingCollisionRadius(t);
                float minWorkCornerDist = spec.FootprintRadius * 1.20f;
                float frontEntryDist = spec.FootprintRadius + 0.9f;
                Assert.Less(colR, minWorkCornerDist, $"{t} collision radius must leave builder work corners reachable");
                Assert.Less(colR, frontEntryDist, $"{t} collision radius must leave front entry point reachable");
            }

            var obstacles = new List<BuildingObstacle>
            {
                new BuildingObstacle
                {
                    CenterXZ = new Vector2(10f, 0f),
                    Radius = GameConfig.GetBuildingCollisionRadius(BuildingType.Barracks)
                }
            };

            // Clamping prevents penetrating building center
            bool clamped = ZoneFenceSystem.ResolveBuildingCollision(
                new Vector2(6f, 0f),
                new Vector2(9.2f, 0f),
                obstacles,
                out Vector2 resolved);
            Assert.IsTrue(clamped);
            Assert.GreaterOrEqual(Vector2.Distance(resolved, obstacles[0].CenterXZ), obstacles[0].Radius);

            // Steering deflects tangentially when straight line intersects building
            Vector2 avoided = ZoneFenceSystem.ComputeBuildingAvoidDirection(
                new Vector2(6f, 0.2f),
                Vector2.right,
                new Vector2(18f, 0f),
                obstacles);
            Assert.Greater(Mathf.Abs(avoided.y), 0.25f, "Steering should curve smoothly around building footprint");
        }

        [Test]
        public void IndependentBarracksTraining_StaggeredTimersAndNoCapOvershoot()
        {
            var econ = new FactionEconomy(Faction.Blue, 20, 10, 20);
            var goA = new GameObject("TestBarracksA");
            var goB = new GameObject("TestBarracksB");
            try
            {
                var bA = goA.AddComponent<BuildingInstance>();
                var bB = goB.AddComponent<BuildingInstance>();
                bA.Initialize(BuildingType.Barracks, Faction.Blue, BuildingState.Complete, Vector3.zero);
                bB.Initialize(BuildingType.Barracks, Faction.Blue, BuildingState.Complete, new Vector3(10f, 0f, 0f));

                int maxSoldiers = GameConfig.GetMaxSoldiers(Faction.Blue);
                float halfDuration = GameConfig.GetSoldierTrainDuration(Faction.Blue) * 0.5f;

                Assert.IsFalse(bA.TickBarracksTraining(0.01f, econ, currentSoldiers: 2, otherActiveTrainingCount: 0));
                Assert.IsFalse(bA.TickBarracksTraining(halfDuration, econ, currentSoldiers: 2, otherActiveTrainingCount: 0));
                Assert.IsTrue(bA.IsTrainingSoldier);
                Assert.IsFalse(bB.IsTrainingSoldier);

                Assert.IsFalse(bB.TickBarracksTraining(0.01f, econ, currentSoldiers: 2, otherActiveTrainingCount: 1));
                Assert.IsTrue(bA.TickBarracksTraining(halfDuration + 0.05f, econ, currentSoldiers: 2, otherActiveTrainingCount: 1));
                Assert.IsFalse(bB.TickBarracksTraining(halfDuration + 0.05f, econ, currentSoldiers: 3, otherActiveTrainingCount: 0));
                Assert.IsTrue(bB.IsTrainingSoldier);
                Assert.Greater(bB.TrainTimer, 5f);

                Assert.IsTrue(bB.TickBarracksTraining(halfDuration + 0.05f, econ, currentSoldiers: 3, otherActiveTrainingCount: 0));
                Assert.IsFalse(bB.IsTrainingSoldier);
                var goC = new GameObject("TestBarracksC");
                var bC = goC.AddComponent<BuildingInstance>();
                bC.Initialize(BuildingType.Barracks, Faction.Blue, BuildingState.Complete, new Vector3(20f, 0f, 0f));

                bB.TickBarracksTraining(1f, econ, currentSoldiers: maxSoldiers - 1, otherActiveTrainingCount: 0);
                Assert.IsTrue(bB.IsTrainingSoldier);
                int woodBeforeC = econ.Wood;
                int foodBeforeC = econ.Food;
                bC.TickBarracksTraining(1f, econ, currentSoldiers: maxSoldiers - 1, otherActiveTrainingCount: 1);
                Assert.IsFalse(bC.IsTrainingSoldier, "Idle Barracks must not start training or burn resources when remaining cap slots are already reserved");
                Assert.AreEqual(woodBeforeC, econ.Wood);
                Assert.AreEqual(foodBeforeC, econ.Food);
                Object.DestroyImmediate(goC);
            }
            finally
            {
                Object.DestroyImmediate(goA);
                Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void PvPZoneFenceSnapshot_FlagsRoundTripCleanly()
        {
            var snap = new PvPZoneFenceSnapshot
            {
                ZoneX = 2,
                ZoneY = 3,
                Flags = 1,
                CooldownRemaining = 42.5f
            };

            Assert.IsTrue(snap.UnderSiege);
            Assert.AreEqual(2, snap.ZoneX);
            Assert.AreEqual(3, snap.ZoneY);
            Assert.AreEqual(42.5f, snap.CooldownRemaining, 0.01f);
        }

        [Test]
        public void StuckCollisionBypass_TriggersAfterMoreThan10TicksAndClearsWhenUnobstructed()
        {
            var tracker = new StuckCollisionBypassState();
            Vector3 start = new Vector3(10f, 0f, 10f);
            tracker.Reset(start);

            bool sawFlipAtTick5 = false;
            for (int tick = 1; tick <= 10; tick++)
            {
                Vector3 wobble = start + new Vector3((tick % 2 == 0 ? 0.15f : -0.15f), 0f, 0.10f);
                bool bypassing = tracker.Advance(wobble, GameConfig.UnitStuckTickInterval, false);
                if (tick == 5 && tracker.JustFlippedAvoidSign)
                {
                    sawFlipAtTick5 = true;
                }
                Assert.IsFalse(bypassing, $"Bypass must not activate on or before tick 10 (tick={tick}).");
                Assert.AreEqual(tick, tracker.StuckTicks);
            }
            Assert.IsTrue(sawFlipAtTick5, "Avoid sign should flip once at tick 5 before triggering full collision bypass.");

            // Tick 11 (> 10 ticks in one place) triggers collision bypass
            bool enteredBypass = tracker.Advance(start, GameConfig.UnitStuckTickInterval, false);
            Assert.IsTrue(enteredBypass, "Collision bypass must activate once stuck for more than 10 ticks.");

            // Must stay in bypass while obstructed even after MinDuration elapses
            float elapsed = 0f;
            while (elapsed < GameConfig.UnitCollisionBypassMinDuration + 0.3f)
            {
                elapsed += 0.1f;
                Assert.IsTrue(tracker.Advance(start + Vector3.forward * 2f, 0.1f, false),
                    "Bypass must stay active while still intersecting an obstacle (until hard cap).");
            }

            // Once clear of obstacles and past MinDuration, normal collisions resume
            bool stillBypassing = tracker.Advance(start + Vector3.forward * 4f, 0.1f, true);
            Assert.IsFalse(stillBypassing, "Bypass must turn off cleanly once past MinDuration and clear of obstacles.");
        }

        [Test]
        public void StuckCollisionBypass_IsFrameRateIndependentAcross30HzAnd120Hz()
        {
            Vector3 stuckPos = new Vector3(-5f, 0f, -5f);

            var tracker30 = new StuckCollisionBypassState();
            tracker30.Reset(stuckPos);
            float t30 = 0f;
            while (t30 < 0.95f)
            {
                float dt = 1f / 30f;
                t30 += dt;
                Assert.IsFalse(tracker30.Advance(stuckPos, dt, false), $"30Hz must not trigger before 1.0s (t={t30:F3}).");
            }
            while (t30 < 1.18f)
            {
                float dt = 1f / 30f;
                t30 += dt;
                tracker30.Advance(stuckPos, dt, false);
            }
            Assert.IsTrue(tracker30.IsBypassing, "30Hz must activate bypass right after > 10 logical ticks (1.1s).");

            var tracker120 = new StuckCollisionBypassState();
            tracker120.Reset(stuckPos);
            float t120 = 0f;
            while (t120 < 0.95f)
            {
                float dt = 1f / 120f;
                t120 += dt;
                Assert.IsFalse(tracker120.Advance(stuckPos, dt, false), $"120Hz must not trigger before 1.0s (t={t120:F3}).");
            }
            while (t120 < 1.18f)
            {
                float dt = 1f / 120f;
                t120 += dt;
                tracker120.Advance(stuckPos, dt, false);
            }
            Assert.IsTrue(tracker120.IsBypassing, "120Hz must activate bypass right after > 10 logical ticks (1.1s).");
        }
    }
}
