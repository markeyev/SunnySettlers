using NUnit.Framework;
using SunnySettlers.Gameplay;

namespace SunnySettlers.Tests.EditMode
{
    public class EnemyAIStrategyTests
    {
        [Test]
        public void AdaptivePacing_SlowsDownForSlowPlayer_AndAcceleratesForFastPlayer()
        {
            // Balanced baseline
            AIPacingProfile even = EnemyAIStrategy.ComputeAdaptivePacing(
                aiZones: 2, playerZones: 2, aiBuildings: 5, playerBuildings: 5,
                aiSoldiers: 3, playerSoldiers: 3, matchElapsedSeconds: 90f, opponentThreatensHome: false);
            Assert.AreEqual(2.0f, even.ThinkIntervalSeconds, 0.01f);
            Assert.IsTrue(even.AllowNonSecurityExpansion);
            Assert.IsTrue(even.AllowAssault);

            // Player is very slow / idle while AI leads by 2+ zones
            AIPacingProfile slowPlayer = EnemyAIStrategy.ComputeAdaptivePacing(
                aiZones: 3, playerZones: 1, aiBuildings: 8, playerBuildings: 1,
                aiSoldiers: 5, playerSoldiers: 2, matchElapsedSeconds: 120f, opponentThreatensHome: false);
            Assert.Greater(slowPlayer.ThinkIntervalSeconds, even.ThinkIntervalSeconds + 1.0f);
            Assert.Greater(slowPlayer.ExpandCooldownSeconds, even.ExpandCooldownSeconds + 10f);
            Assert.Greater(slowPlayer.AssaultCooldownSeconds, even.AssaultCooldownSeconds + 10f);
            Assert.IsFalse(slowPlayer.AllowNonSecurityExpansion, "AI 2+ zones ahead of idle player should stop sprawling non-security zones");
            Assert.IsFalse(slowPlayer.AllowAssault, "AI should hold assaults while slow player is still starting (<3m)");

            // Same lead, but opponent threatens AI Home Zone -> defense overrides brake
            AIPacingProfile threatened = EnemyAIStrategy.ComputeAdaptivePacing(
                aiZones: 3, playerZones: 1, aiBuildings: 8, playerBuildings: 1,
                aiSoldiers: 5, playerSoldiers: 2, matchElapsedSeconds: 120f, opponentThreatensHome: true);
            Assert.IsTrue(threatened.AllowNonSecurityExpansion);
            Assert.IsTrue(threatened.AllowAssault);

            // Aggressive fast player ahead of AI -> AI speeds up
            AIPacingProfile fastPlayer = EnemyAIStrategy.ComputeAdaptivePacing(
                aiZones: 2, playerZones: 5, aiBuildings: 4, playerBuildings: 11,
                aiSoldiers: 2, playerSoldiers: 7, matchElapsedSeconds: 90f, opponentThreatensHome: false);
            Assert.Less(fastPlayer.ThinkIntervalSeconds, even.ThinkIntervalSeconds);
            Assert.Less(fastPlayer.ExpandCooldownSeconds, even.ExpandCooldownSeconds);
            Assert.IsTrue(fastPlayer.AllowNonSecurityExpansion);
        }

        [Test]
        public void NeutralZoneScoring_PrioritizesHomePerimeterSecurity_AndResourceStages()
        {
            var baseInput = new NeutralZoneEvalInput
            {
                DistToOpponentOrCenter = 35f,
                OwnedZones = 2,
                OwnedTrees = 5,
                OwnedStoneLeft = 12,
                CurrentWood = 4,
                CurrentStone = 4,
                Woodcutters = 1,
                Quarries = 1,
                FoodHouses = 0
            };

            // 1. Home neighbor security beats distant neutral zone
            var distantNeutral = baseInput;
            distantNeutral.IsHomeNeighbor = false;
            var safeHomeNeighbor = baseInput;
            safeHomeNeighbor.IsHomeNeighbor = true;
            Assert.Greater(
                EnemyAIStrategy.ScoreNeutralExpansionZone(safeHomeNeighbor, AIPersonality.Balanced),
                EnemyAIStrategy.ScoreNeutralExpansionZone(distantNeutral, AIPersonality.Balanced));

            // Emergency opponent-adjacent home neighbor outscores non-urgent neighbor
            var urgentHomeNeighbor = safeHomeNeighbor;
            urgentHomeNeighbor.IsAdjacentToOpponent = true;
            urgentHomeNeighbor.OpponentWithinTwoHopsOfHome = true;
            Assert.Greater(
                EnemyAIStrategy.ScoreNeutralExpansionZone(urgentHomeNeighbor, AIPersonality.Balanced),
                EnemyAIStrategy.ScoreNeutralExpansionZone(safeHomeNeighbor, AIPersonality.Balanced));

            // 2. Early game prefers forest over barren neutral zone
            var forestZone = baseInput;
            forestZone.Woodcutters = 0;
            forestZone.ZoneTrees = 8;
            var emptyZone = baseInput;
            emptyZone.Woodcutters = 0;
            Assert.Greater(
                EnemyAIStrategy.ScoreNeutralExpansionZone(forestZone, AIPersonality.Balanced),
                EnemyAIStrategy.ScoreNeutralExpansionZone(emptyZone, AIPersonality.Balanced));

            // 3. Finite stone boosts zone priority strongly when stone is needed
            var stoneZone = emptyZone;
            stoneZone.Woodcutters = 1;
            stoneZone.OwnedStoneLeft = 5;
            stoneZone.ZoneStone = 18;
            Assert.Greater(
                EnemyAIStrategy.ScoreNeutralExpansionZone(stoneZone, AIPersonality.Balanced),
                EnemyAIStrategy.ScoreNeutralExpansionZone(emptyZone, AIPersonality.Balanced));

            // 4. Unlimited food rises once wood & stone base is established
            var foodZone = baseInput;
            foodZone.Woodcutters = 2;
            foodZone.Quarries = 1;
            foodZone.ZoneFertileFields = 1;
            var primedFoodScore = EnemyAIStrategy.ScoreNeutralExpansionZone(foodZone, AIPersonality.Balanced);

            var unprimedFood = foodZone;
            unprimedFood.Woodcutters = 0;
            unprimedFood.Quarries = 0;
            unprimedFood.OwnedStoneLeft = 4;
            Assert.Greater(primedFoodScore, EnemyAIStrategy.ScoreNeutralExpansionZone(unprimedFood, AIPersonality.Balanced));
        }

        [Test]
        public void DomesticScoring_UsesHomeResourcesFirst_AndVariesAcrossPersonalities()
        {
            var earlyHome = new DomesticDecisionInput
            {
                OwnedZones = 1,
                HomeUntappedWood = 4,
                HomeUntappedStone = 10,
                HomeUntappedFood = 2,
                HasHomeWoodcutter = false,
                HasHomeQuarry = false,
                HasHomeFood = false,
                HasPathfinder = false,
                Woodcutters = 0,
                Quarries = 0,
                FoodHouses = 0,
                Barracks = 0,
                ZonesNeedingWoodcutter = 1,
                ZonesNeedingQuarry = 1,
                ZonesNeedingFood = 1,
                OwnedStoneLeft = 10,
                CurrentWood = 10,
                CurrentStone = 6,
                CurrentFood = 8,
                CanExpandNeutral = true,
                HasUrgentHomeSecurityNeutral = false,
                AllowNonSecurityExpansion = true,
                HasSafeHomeBuffer = false
            };

            float woodScore = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildWoodcutter, earlyHome, AIPersonality.Balanced);
            float quarryScore = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildStoneQuarry, earlyHome, AIPersonality.Balanced);
            float expandScore = EnemyAIStrategy.ScoreActionUtility(AIActionKind.ClaimNeutralZone, earlyHome, AIPersonality.Balanced);

            Assert.Greater(woodScore, expandScore, "AI should use home Woodcutter before sprawling out");
            Assert.Greater(quarryScore, expandScore, "AI should tap home Stone Quarry before sprawling out");

            // Urgent home-border security overrides even home domestic builds
            var urgentBorder = earlyHome;
            urgentBorder.HasUrgentHomeSecurityNeutral = true;
            float urgentExpand = EnemyAIStrategy.ScoreActionUtility(AIActionKind.ClaimNeutralZone, urgentBorder, AIPersonality.Balanced);
            Assert.Greater(urgentExpand, woodScore);

            // Different personalities value second-stage Quarry vs Barracks differently (non-rigid openings)
            var midHome = earlyHome;
            midHome.Woodcutters = 1;
            midHome.HasHomeWoodcutter = true;
            midHome.Quarries = 1;
            midHome.HasHomeQuarry = true;
            midHome.FoodHouses = 1;
            midHome.HasHomeFood = true;
            midHome.Barracks = 0;
            midHome.CurrentStone = 4;

            float raiderBarracks = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildBarracks, midHome, AIPersonality.VanguardRaider);
            float stoneQuarry = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildStoneQuarry, midHome, AIPersonality.StoneFortifier);
            float raiderQuarry = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildStoneQuarry, midHome, AIPersonality.VanguardRaider);
            float fortifierBarracks = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildBarracks, midHome, AIPersonality.StoneFortifier);

            Assert.Greater(raiderBarracks, raiderQuarry, "VanguardRaider should favor Barracks over 2nd Quarry");
            Assert.Greater(stoneQuarry, fortifierBarracks, "StoneFortifier should favor 2nd Quarry when Stone is low");
        }

        [Test]
        public void MilitiaGarrisonScoring_PrioritizesProtectingThreatenedHome()
        {
            var threatenedHome = new DomesticDecisionInput
            {
                OwnedZones = 2,
                Woodcutters = 1,
                HasHomeWoodcutter = true,
                CurrentWood = 12,
                CurrentStone = 2,
                CurrentFood = 4,
                CanProtectThreatenedZone = true,
                HasUnprotectedHomeUnderThreat = true
            };

            float militiaScore = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildMilitiaGarrison, threatenedHome, AIPersonality.Balanced);
            float quarryScore = EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildStoneQuarry, threatenedHome, AIPersonality.Balanced);
            Assert.Greater(militiaScore, quarryScore, "Threatened unprotected home zone must prioritize Militia Reserve protection");

            var noMilitiaCandidate = threatenedHome;
            noMilitiaCandidate.CanProtectThreatenedZone = false;
            Assert.Less(EnemyAIStrategy.ScoreActionUtility(AIActionKind.BuildMilitiaGarrison, noMilitiaCandidate, AIPersonality.Balanced), -500f);
        }
    }
}
