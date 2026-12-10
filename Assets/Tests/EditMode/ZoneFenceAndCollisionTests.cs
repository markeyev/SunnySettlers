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
        public void FenceWoodCost_ScalesWithPerimeterAndClampsToRange()
        {
            int small = GameConfig.ComputeZoneFenceWoodCost(60f);
            int medium = GameConfig.ComputeZoneFenceWoodCost(100f);
            int large = GameConfig.ComputeZoneFenceWoodCost(160f);

            Assert.AreEqual(8, small);
            Assert.Greater(medium, small);
            Assert.GreaterOrEqual(large, medium);
            Assert.AreEqual(18, large);

            int extremeLow = GameConfig.ComputeZoneFenceWoodCost(10f);
            int extremeHigh = GameConfig.ComputeZoneFenceWoodCost(400f);
            Assert.GreaterOrEqual(extremeLow, 8);
            Assert.LessOrEqual(extremeHigh, 18);
        }

        [Test]
        public void FenceMaxHpAndDpsCap_Enforces4To8CycleBreachWindow()
        {
            Assert.AreEqual(60f, GameConfig.ZoneFenceRebuildCooldownSeconds, 0.01f);
            Assert.AreEqual(8900f, GameConfig.ZoneFenceMaxHp, 0.1f);

            float maxDps = GameConfig.GetMaxEffectiveFenceDps();
            float minBreachSeconds = GameConfig.ZoneFenceMaxHp / maxDps;
            Assert.GreaterOrEqual(minBreachSeconds, 79.9f, "Even large squads must take at least 4 train cycles (80s)");
            Assert.LessOrEqual(minBreachSeconds, 80.1f);

            // 4 average soldiers (~16 dmg / 1.15s each = ~55.65 DPS) -> ~160s = 8 cycles
            float fourSoldiersDps = 4f * ((GameConfig.SoldierMinDamage + GameConfig.SoldierMaxDamage) * 0.5f) / GameConfig.SoldierAttackCooldown;
            float fourBreachSec = GameConfig.ZoneFenceMaxHp / fourSoldiersDps;
            Assert.GreaterOrEqual(fourBreachSec, 150f);
            Assert.LessOrEqual(fourBreachSec, 170f);
        }

        [Test]
        public void FenceCollision_BlocksEnemyEverywhereAndAllowsOwnerOnlyThroughGates()
        {
            var centroid = Vector2.zero;
            var poly = new List<Vector2>
            {
                new Vector2(-10f, -10f),
                new Vector2(10f, -10f),
                new Vector2(10f, 10f),
                new Vector2(-10f, 10f)
            };

            var gate = new FenceGate
            {
                CenterXZ = new Vector2(0f, 10f),
                OutwardNormalXZ = new Vector2(0f, 1f),
                TangentXZ = new Vector2(1f, 0f),
                HalfWidth = GameConfig.ZoneFenceGateHalfWidth,
                OutsideEntry = new Vector3(0f, 0f, 12.1f),
                InsideEntry = new Vector3(0f, 0f, 7.9f),
                NeighborZone = new Vector2Int(0, 1)
            };

            var solidSegs = new List<FenceSegment>();
            var allSegs = new List<FenceSegment>();
            ZoneFenceSystem.BuildZoneFenceGeometry(poly, centroid, new List<FenceGate> { gate }, solidSegs, allSegs);

            var data = new ZoneFenceData
            {
                Zone = Vector2Int.zero,
                Owner = Faction.Blue,
                HasFence = true,
                CurrentHp = GameConfig.ZoneFenceMaxHp,
                MaxHp = GameConfig.ZoneFenceMaxHp,
                CentroidXZ = centroid
            };
            data.InsetPolygonXZ.AddRange(poly);
            data.Gates.Add(gate);
            data.SolidSegments.AddRange(solidSegs);
            data.AllSegments.AddRange(allSegs);
            var fences = new List<ZoneFenceData> { data };

            // 1. Owner passes freely right through the arched gate opening (x=0, z: 12 -> 8)
            bool ownerThroughGate = ZoneFenceSystem.ResolveFenceCollision(
                new Vector2(0f, 12f), new Vector2(0f, 8f), Faction.Blue, fences, GameConfig.FenceCollisionClearance, out Vector2 resolvedGate);
            Assert.IsFalse(ownerThroughGate, "Owner should walk unobstructed through the gate opening");
            Assert.AreEqual(8f, resolvedGate.y, 0.01f);

            // 2. Owner trying to cross solid palisade segment away from gate (x=6, z: 10.6 -> 9.4) is blocked
            bool ownerSolid = ZoneFenceSystem.ResolveFenceCollision(
                new Vector2(6f, 10.6f), new Vector2(6f, 9.4f), Faction.Blue, fences, GameConfig.FenceCollisionClearance, out Vector2 resolvedSolid);
            Assert.IsTrue(ownerSolid, "Owner must not walk through solid palisade planks");
            Assert.GreaterOrEqual(resolvedSolid.y, 10.4f);

            // 3. Enemy trying to walk through gate opening (x=0, z: 12 -> 8) MUST still be blocked outside
            bool enemyGate = ZoneFenceSystem.ResolveFenceCollision(
                new Vector2(0f, 12f), new Vector2(0f, 8f), Faction.Red, fences, GameConfig.FenceCollisionClearance, out Vector2 resolvedEnemy);
            Assert.IsTrue(enemyGate, "Enemy must be blocked even through owner gates");
            Assert.GreaterOrEqual(resolvedEnemy.y, 10.4f);
        }

        [Test]
        public void GateWaypoint_RoutesOwnerThroughNearestGateOpening()
        {
            var gate = new FenceGate
            {
                CenterXZ = new Vector2(0f, 10f),
                OutwardNormalXZ = new Vector2(0f, 1f),
                TangentXZ = new Vector2(1f, 0f),
                HalfWidth = GameConfig.ZoneFenceGateHalfWidth,
                OutsideEntry = new Vector3(0f, 0f, 12.1f),
                InsideEntry = new Vector3(0f, 0f, 7.9f),
                NeighborZone = new Vector2Int(0, 1)
            };

            var centroid = Vector2.zero;
            var poly = new List<Vector2>
            {
                new Vector2(-10f, -10f),
                new Vector2(10f, -10f),
                new Vector2(10f, 10f),
                new Vector2(-10f, 10f)
            };

            var data = new ZoneFenceData
            {
                Zone = new Vector2Int(0, 0),
                Owner = Faction.Blue,
                HasFence = true,
                CurrentHp = 100f,
                MaxHp = 100f,
                CentroidXZ = centroid
            };
            data.InsetPolygonXZ.AddRange(poly);
            data.Gates.Add(gate);
            ZoneFenceSystem.BuildZoneFenceGeometry(poly, centroid, data.Gates, data.SolidSegments, data.AllSegments);

            bool routed = ZoneFenceSystem.TryFindBestGateWaypointStatic(
                new Vector3(5f, 0f, 5f),
                new Vector3(5f, 0f, 20f),
                Faction.Blue,
                new Vector2Int(0, 0),
                new Vector2Int(0, 1),
                new List<ZoneFenceData> { data },
                out Vector3 waypoint,
                out bool insideAperture);

            Assert.IsTrue(routed);
            Assert.IsFalse(insideAperture);
            Assert.AreEqual(gate.InsideEntry.x, waypoint.x, 0.05f);
            Assert.AreEqual(gate.InsideEntry.z, waypoint.z, 0.05f);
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

                // Frame 1: Start A and advance half duration (10s) -> only A advances
                Assert.IsFalse(bA.TickBarracksTraining(0.01f, econ, currentSoldiers: 2, otherActiveTrainingCount: 0));
                Assert.IsFalse(bA.TickBarracksTraining(halfDuration, econ, currentSoldiers: 2, otherActiveTrainingCount: 0));
                Assert.IsTrue(bA.IsTrainingSoldier);
                Assert.IsFalse(bB.IsTrainingSoldier);

                // Start B 10s later -> A finishes after 10s while B is only halfway (staggered!)
                Assert.IsFalse(bB.TickBarracksTraining(0.01f, econ, currentSoldiers: 2, otherActiveTrainingCount: 1));
                Assert.IsTrue(bA.TickBarracksTraining(halfDuration + 0.05f, econ, currentSoldiers: 2, otherActiveTrainingCount: 1));
                Assert.IsFalse(bB.TickBarracksTraining(halfDuration + 0.05f, econ, currentSoldiers: 3, otherActiveTrainingCount: 0));
                Assert.IsTrue(bB.IsTrainingSoldier);
                Assert.Greater(bB.TrainTimer, 5f);

                // Now finish B's training cycle first, then simulate 1 slot remaining in army cap (maxSoldiers - 1):
                // B holds the last slot; a new idle C must NOT reserve resources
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
                Owner = (byte)Faction.Blue,
                Flags = 3,
                CurrentHp = 4500f,
                MaxHp = 8900f,
                CooldownRemaining = 42.5f
            };

            Assert.IsTrue(snap.HasFence);
            Assert.IsTrue(snap.UnderSiege);
            Assert.AreEqual(2, snap.ZoneX);
            Assert.AreEqual(3, snap.ZoneY);
            Assert.AreEqual(4500f, snap.CurrentHp, 0.01f);
        }

        [Test]
        public void GateWaypoint_DoesNotCutThroughSolidCornerWhenUnitIsInOuterRimOrBehindWall()
        {
            var centroid = Vector2.zero;
            var poly = new List<Vector2>
            {
                new Vector2(-10f, -10f),
                new Vector2(10f, -10f),
                new Vector2(10f, 10f),
                new Vector2(-10f, 10f)
            };

            var gate = new FenceGate
            {
                CenterXZ = new Vector2(0f, 10f),
                OutwardNormalXZ = new Vector2(0f, 1f),
                TangentXZ = new Vector2(1f, 0f),
                HalfWidth = GameConfig.ZoneFenceGateHalfWidth,
                OutsideEntry = new Vector3(0f, 0f, 12.3f),
                InsideEntry = new Vector3(0f, 0f, 7.7f),
                NeighborZone = new Vector2Int(0, 1)
            };

            var solidSegs = new List<FenceSegment>();
            var allSegs = new List<FenceSegment>();
            ZoneFenceSystem.BuildZoneFenceGeometry(poly, centroid, new List<FenceGate> { gate }, solidSegs, allSegs);

            var data = new ZoneFenceData
            {
                Zone = Vector2Int.zero,
                Owner = Faction.Blue,
                HasFence = true,
                CurrentHp = GameConfig.ZoneFenceMaxHp,
                MaxHp = GameConfig.ZoneFenceMaxHp,
                CentroidXZ = centroid
            };
            data.InsetPolygonXZ.AddRange(poly);
            data.Gates.Add(gate);
            data.SolidSegments.AddRange(solidSegs);
            data.AllSegments.AddRange(allSegs);
            var fences = new List<ZoneFenceData> { data };

            // Unit standing in the 0.35m outer Voronoi rim (same ZoneCoord (0,0) as fence, just outside inset z=10.15)
            // heading inside to (0,0): must STILL route to OutsideEntry FIRST, not straight to InsideEntry!
            bool routedFromRim = ZoneFenceSystem.TryFindBestGateWaypointStatic(
                new Vector3(5.5f, 0f, 10.2f),
                new Vector3(0f, 0f, 0f),
                Faction.Blue,
                Vector2Int.zero,
                Vector2Int.zero,
                fences,
                out Vector3 rimWp,
                out bool rimInAperture);
            Assert.IsTrue(routedFromRim, "Unit in exterior zone rim must route through gate instead of pushing into solid wall");
            Assert.IsFalse(rimInAperture);
            Assert.AreEqual(gate.OutsideEntry.x, rimWp.x, 0.05f);
            Assert.AreEqual(gate.OutsideEntry.z, rimWp.z, 0.05f);

            // Unit standing on opposite solid side (x=9.2, z=9.2 inside) wanting to reach x=11, z=9.2 (right outside east wall):
            // even though z=9.2 > CenterXZ.y-0.35 if north gate were checked with pastMidGoingExit, it MUST route to InsideEntry FIRST!
            bool routedCorner = ZoneFenceSystem.TryFindBestGateWaypointStatic(
                new Vector3(9.2f, 0f, 9.2f),
                new Vector3(11.5f, 0f, 9.2f),
                Faction.Blue,
                Vector2Int.zero,
                new Vector2Int(1, 0),
                fences,
                out Vector3 cornerWp,
                out bool cornerInAperture);
            Assert.IsTrue(routedCorner);
            Assert.IsFalse(cornerInAperture);
            Assert.AreEqual(gate.InsideEntry.x, cornerWp.x, 0.05f);
            Assert.AreEqual(gate.InsideEntry.z, cornerWp.z, 0.05f);
        }

        [Test]
        public void RingPathWaypoint_UnitHuggingWallNearCorner_GetsClearWaypointTowardGate()
        {
            var centroid = Vector2.zero;
            var poly = new List<Vector2>
            {
                new Vector2(-10f, -10f),
                new Vector2(10f, -10f),
                new Vector2(10f, 10f),
                new Vector2(-10f, 10f)
            };
            var gate = new FenceGate
            {
                CenterXZ = new Vector2(-10f, 0f),
                OutwardNormalXZ = new Vector2(-1f, 0f),
                TangentXZ = new Vector2(0f, 1f),
                HalfWidth = 2.0f,
                OutsideEntry = new Vector3(-12.3f, 0f, 0f),
                InsideEntry = new Vector3(-7.7f, 0f, 0f),
                NeighborZone = new Vector2Int(-1, 0)
            };
            var fence = new ZoneFenceData { Zone = new Vector2Int(0, 0), Owner = Faction.Blue, HasFence = true, CurrentHp = 100f, MaxHp = 100f, CentroidXZ = centroid };
            fence.InsetPolygonXZ.AddRange(poly);
            fence.Gates.Add(gate);
            ZoneFenceSystem.BuildExteriorOffsetRing(poly, centroid, 2.2f, fence.ExteriorOffsetRingXZ);
            ZoneFenceSystem.BuildZoneFenceGeometry(poly, centroid, fence.Gates, fence.SolidSegments, fence.AllSegments);

            // Unit hugging the EAST wall (0.3m outside) while the only gate is on the WEST side
            Vector2 unit = new Vector2(10.3f, 2f);
            bool ok = ZoneFenceSystem.TryFindRingPathWaypoint(unit, new Vector2(-12.3f, 0f), fence, out Vector2 wp);
            Assert.IsTrue(ok);
            Assert.Greater(Vector2.Distance(unit, wp), 0.9f);
            for (int i = 0; i < fence.SolidSegments.Count; i++)
            {
                Assert.IsFalse(ZoneFenceSystem.SegmentsIntersect(unit, wp, fence.SolidSegments[i].A, fence.SolidSegments[i].B),
                    "Waypoint path must not cross the palisade.");
            }
            Assert.IsFalse(ZoneFenceSystem.IsPointInsidePolygon(wp, poly));
        }

        [Test]
        public void SoldierRegenAndTowerBalance_ConstantsPreventTerminatorLoops()
        {
            Assert.GreaterOrEqual(GameConfig.SoldierRegenDamageCooldownSeconds, 6.0f);
            Assert.GreaterOrEqual(GameConfig.TowerArrowDamage, 20f);
            Assert.LessOrEqual(GameConfig.SoldierFriendlyZoneRegenPerSec, 3.0f);
            Assert.GreaterOrEqual(GameConfig.ZoneFenceGateHalfWidth, 2.0f);
            Assert.LessOrEqual(GameConfig.OwnerFenceCollisionClearance, GameConfig.FenceCollisionClearance);
        }

        [Test]
        public void SimplifyCollinearEdges_MergesCoastSubdividedBorderIntoSingleEdge()
        {
            var centroid = Vector2.zero;
            // North edge y=10 is subdivided into 9 collinear sub-segments bordering neighbor (0,1);
            // West/South curved coast vertices (neighbor == self (0,0)) must remain intact.
            var rawPoly = new List<Vector2>
            {
                new Vector2(-10f, -10f),
                new Vector2(10f, -10f),
                new Vector2(10f, 10f),
                new Vector2(7.5f, 10f),
                new Vector2(5.0f, 10f),
                new Vector2(2.5f, 10f),
                new Vector2(0.0f, 10f),
                new Vector2(-2.5f, 10f),
                new Vector2(-5.0f, 10f),
                new Vector2(-7.5f, 10f),
                new Vector2(-10f, 10f),
                new Vector2(-12f, 0f)
            };

            Vector2Int self = new Vector2Int(0, 0);
            Vector2Int north = new Vector2Int(0, 1);
            Vector2Int east = new Vector2Int(1, 0);

            List<Vector2> simplified = ZoneFenceSystem.SimplifyCollinearPolygonEdges(
                rawPoly,
                centroid,
                (a, b, outN) =>
                {
                    if (Mathf.Abs(a.y - 10f) < 0.05f && Mathf.Abs(b.y - 10f) < 0.05f) return north;
                    if (Mathf.Abs(a.x - 10f) < 0.05f && Mathf.Abs(b.x - 10f) < 0.05f) return east;
                    return self;
                },
                self);

            int northEdgeCount = 0;
            for (int i = 0; i < simplified.Count; i++)
            {
                Vector2 a = simplified[i];
                Vector2 b = simplified[(i + 1) % simplified.Count];
                if (Mathf.Abs(a.y - 10f) < 0.05f && Mathf.Abs(b.y - 10f) < 0.05f) northEdgeCount++;
            }

            Assert.AreEqual(1, northEdgeCount, "Coast-subdivided collinear border segments with same neighbor must merge into 1 edge.");
            Assert.AreEqual(5, simplified.Count, "Coast corner vertex (-12,0) must be preserved while 7 intermediate north collinear vertices collapse.");
        }

        [Test]
        public void ExteriorPerimeterRouting_RoutesAroundCornerToGateOnAnotherSide()
        {
            var centroid = Vector2.zero;
            var poly = new List<Vector2>
            {
                new Vector2(-10f, -10f),
                new Vector2(10f, -10f),
                new Vector2(10f, 10f),
                new Vector2(-10f, 10f)
            };

            // Only ONE gate on East side (+10, 0); unit approaches from West side (-14, 0) toward centroid (0, 0).
            var gate = new FenceGate
            {
                CenterXZ = new Vector2(10f, 0f),
                OutwardNormalXZ = new Vector2(1f, 0f),
                TangentXZ = new Vector2(0f, 1f),
                HalfWidth = 2.0f,
                OutsideEntry = new Vector3(12.3f, 0f, 0f),
                InsideEntry = new Vector3(7.7f, 0f, 0f),
                NeighborZone = new Vector2Int(1, 0)
            };

            var fence = new ZoneFenceData
            {
                Zone = new Vector2Int(0, 0),
                Owner = Faction.Blue,
                HasFence = true,
                CurrentHp = 1000f,
                MaxHp = 1000f,
                CentroidXZ = centroid
            };
            fence.InsetPolygonXZ.AddRange(poly);
            fence.Gates.Add(gate);
            ZoneFenceSystem.BuildExteriorOffsetRing(poly, centroid, 2.2f, fence.ExteriorOffsetRingXZ);
            ZoneFenceSystem.BuildZoneFenceGeometry(poly, centroid, fence.Gates, fence.SolidSegments, fence.AllSegments);

            bool hasWp = ZoneFenceSystem.TryFindBestGateWaypointStatic(
                new Vector3(-14f, 0f, 0f),
                new Vector3(0f, 0f, 0f),
                Faction.Blue,
                new Vector2Int(-1, 0),
                new Vector2Int(0, 0),
                new[] { fence },
                out Vector3 wp,
                out bool insideGate);

            Assert.IsTrue(hasWp);
            Assert.IsFalse(insideGate);
            Vector2 wp2 = new Vector2(wp.x, wp.z);
            Assert.IsFalse(ZoneFenceSystem.IsPointInsidePolygon(wp2, poly), "Exterior corner waypoint must stay outside the fenced polygon.");

            // Direct segment from (-14, 0) to this waypoint must NOT hit any solid fence plank!
            for (int i = 0; i < fence.SolidSegments.Count; i++)
            {
                Assert.IsFalse(
                    ZoneFenceSystem.SegmentsIntersect(new Vector2(-14f, 0f), wp2, fence.SolidSegments[i].A, fence.SolidSegments[i].B),
                    "Corner waypoint path must be clear of solid palisade segments so the unit never walks into the wall.");
            }
        }

        [Test]
        public void GateCorridorExemption_OwnerPassesNearGatepostWithoutPushback()
        {
            var centroid = Vector2.zero;
            var poly = new List<Vector2>
            {
                new Vector2(-10f, -10f),
                new Vector2(10f, -10f),
                new Vector2(10f, 10f),
                new Vector2(-10f, 10f)
            };

            var gate = new FenceGate
            {
                CenterXZ = new Vector2(10f, 0f),
                OutwardNormalXZ = new Vector2(1f, 0f),
                TangentXZ = new Vector2(0f, 1f),
                HalfWidth = 2.0f,
                OutsideEntry = new Vector3(12.3f, 0f, 0f),
                InsideEntry = new Vector3(7.7f, 0f, 0f),
                NeighborZone = new Vector2Int(1, 0)
            };

            var fence = new ZoneFenceData
            {
                Zone = new Vector2Int(0, 0),
                Owner = Faction.Blue,
                HasFence = true,
                CurrentHp = 1000f,
                MaxHp = 1000f,
                CentroidXZ = centroid
            };
            fence.InsetPolygonXZ.AddRange(poly);
            fence.Gates.Add(gate);
            ZoneFenceSystem.BuildZoneFenceGeometry(poly, centroid, fence.Gates, fence.SolidSegments, fence.AllSegments);

            // Step diagonally through the opening close to the gatepost threshold (z = 1.85 inside halfWidth 2.0)
            Vector2 prevXZ = new Vector2(10.8f, 1.80f);
            Vector2 nextXZ = new Vector2(9.2f, 1.80f);
            bool blockedForOwner = ZoneFenceSystem.ResolveFenceCollision(
                prevXZ,
                nextXZ,
                Faction.Blue,
                new[] { fence },
                GameConfig.FenceCollisionClearance,
                out Vector2 ownerResolved,
                GameConfig.OwnerFenceCollisionClearance);

            Assert.IsFalse(blockedForOwner, "Allied unit inside owned gate corridor should not be snagged by adjacent gatepost segment.");
            Assert.Less(Vector2.Distance(nextXZ, ownerResolved), 0.01f);

            // Same step must STILL block enemy units!
            bool blockedForEnemy = ZoneFenceSystem.ResolveFenceCollision(
                prevXZ,
                nextXZ,
                Faction.Red,
                new[] { fence },
                GameConfig.FenceCollisionClearance,
                out _,
                GameConfig.OwnerFenceCollisionClearance);
            Assert.IsTrue(blockedForEnemy, "Enemy unit must still be completely blocked by gated wall.");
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
