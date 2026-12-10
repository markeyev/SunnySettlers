using UnityEngine;

namespace SunnySettlers.Gameplay
{
    public enum AIPersonality
    {
        Balanced = 0,
        WoodlandBuilder = 1,
        StoneFortifier = 2,
        VanguardRaider = 3
    }

    public enum AIActionKind
    {
        None = 0,
        BuildWoodcutter = 1,
        BuildStoneQuarry = 2,
        BuildFoodHouse = 3,
        BuildPathfinder = 4,
        BuildBarracks = 5,
        ClaimNeutralZone = 6,
        LaunchAssault = 7,
        BuildMilitiaGarrison = 8
    }

    public readonly struct AIPacingProfile
    {
        public readonly float ThinkIntervalSeconds;
        public readonly float ExpandCooldownSeconds;
        public readonly float AssaultCooldownSeconds;
        public readonly bool AllowNonSecurityExpansion;
        public readonly bool AllowAssault;
        public readonly float PaceLeadScore;

        public AIPacingProfile(
            float thinkIntervalSeconds,
            float expandCooldownSeconds,
            float assaultCooldownSeconds,
            bool allowNonSecurityExpansion,
            bool allowAssault,
            float paceLeadScore)
        {
            ThinkIntervalSeconds = thinkIntervalSeconds;
            ExpandCooldownSeconds = expandCooldownSeconds;
            AssaultCooldownSeconds = assaultCooldownSeconds;
            AllowNonSecurityExpansion = allowNonSecurityExpansion;
            AllowAssault = allowAssault;
            PaceLeadScore = paceLeadScore;
        }
    }

    public struct NeutralZoneEvalInput
    {
        public bool IsHomeNeighbor;
        public bool IsAdjacentToOpponent;
        public bool OpponentWithinTwoHopsOfHome;
        public bool IsCenterZone;
        public float DistToOpponentOrCenter;
        public int ZoneTrees;
        public int ZoneStone;
        public int ZoneFertileFields;
        public int ZoneFishShoals;
        public bool ZoneHasBridge;
        public int ZoneDeer;
        public int OwnedZones;
        public int OwnedTrees;
        public int OwnedStoneLeft;
        public int CurrentWood;
        public int CurrentStone;
        public int Woodcutters;
        public int Quarries;
        public int FoodHouses;
    }

    public struct DomesticDecisionInput
    {
        public int OwnedZones;
        public int HomeUntappedWood;
        public int HomeUntappedStone;
        public int HomeUntappedFood;
        public bool HasHomeWoodcutter;
        public bool HasHomeQuarry;
        public bool HasHomeFood;
        public bool HasPathfinder;
        public int Woodcutters;
        public int Quarries;
        public int FoodHouses;
        public int Barracks;
        public int ZonesNeedingQuarry;
        public int ZonesNeedingWoodcutter;
        public int ZonesNeedingFood;
        public int OwnedStoneLeft;
        public int CurrentWood;
        public int CurrentStone;
        public int CurrentFood;
        public int IdleSoldiers;
        public int MaxSoldiers;
        public bool CanExpandNeutral;
        public bool HasUrgentHomeSecurityNeutral;
        public bool AllowNonSecurityExpansion;
        public bool HasSafeHomeBuffer;
        public bool CanProtectThreatenedZone;
        public bool HasUnprotectedHomeUnderThreat;
    }

    /// <summary>
    /// Pure, EditMode-testable strategic evaluation functions for EnemyAIController:
    /// adaptive pacing against slow/fast players, home-zone perimeter defense, staged resource valuation
    /// (early Wood -> finite Stone -> Food/Soldiers), and non-rigid personality variation.
    /// </summary>
    public static class EnemyAIStrategy
    {
        public static AIPacingProfile ComputeAdaptivePacing(
            int aiZones,
            int playerZones,
            int aiBuildings,
            int playerBuildings,
            int aiSoldiers,
            int playerSoldiers,
            float matchElapsedSeconds,
            bool opponentThreatensHome)
        {
            float lead = (aiZones - playerZones) * 1.4f
                + (aiBuildings - playerBuildings) * 0.45f
                + (aiSoldiers - playerSoldiers) * 0.35f;

            if (lead > 1.5f)
            {
                float t = Mathf.Clamp01((lead - 1.5f) / 4.5f);
                float thinkInterval = Mathf.Lerp(2.0f, 4.4f, t);
                float expandCooldown = Mathf.Lerp(16f, 38f, t);
                float assaultCooldown = Mathf.Lerp(35f, 65f, t);
                bool allowNonSecurityExpansion = opponentThreatensHome || (aiZones < playerZones + 2);
                bool playerStillStarting = playerZones <= 1 && playerBuildings <= 2 && matchElapsedSeconds < 180f;
                bool allowAssault = opponentThreatensHome || (!playerStillStarting && matchElapsedSeconds >= 95f);
                return new AIPacingProfile(thinkInterval, expandCooldown, assaultCooldown, allowNonSecurityExpansion, allowAssault, lead);
            }

            if (lead < -1.5f)
            {
                float t = Mathf.Clamp01((-lead - 1.5f) / 4.0f);
                float thinkInterval = Mathf.Lerp(2.0f, 1.3f, t);
                float expandCooldown = Mathf.Lerp(12f, 7.5f, t);
                bool allowAssault = opponentThreatensHome || matchElapsedSeconds >= 60f;
                return new AIPacingProfile(thinkInterval, expandCooldown, 24f, true, allowAssault, lead);
            }

            return new AIPacingProfile(
                2.0f,
                12f,
                30f,
                true,
                opponentThreatensHome || matchElapsedSeconds >= 75f,
                lead);
        }

        public static float ScoreNeutralExpansionZone(
            in NeutralZoneEvalInput x,
            AIPersonality personality,
            float jitter = 0f)
        {
            float score = -x.DistToOpponentOrCenter * 0.28f;

            // Home-zone perimeter security: prevent opponent from ever bordering AI Town Hall in one jump
            if (x.IsHomeNeighbor)
            {
                score += 42f;
                if (x.OpponentWithinTwoHopsOfHome) score += 18f;
                if (x.IsAdjacentToOpponent) score += 48f;
                if (personality == AIPersonality.StoneFortifier) score += 10f;
            }

            // Stage 1: Early Wood priority (sustain continuous building)
            bool needWoodEarly = x.Woodcutters < 2 || x.OwnedTrees <= 6 || x.CurrentWood < 6;
            if (x.ZoneTrees > 0)
            {
                score += needWoodEarly
                    ? (Mathf.Min(x.ZoneTrees, 10) * 3.8f + (x.ZoneTrees >= 6 ? 16f : 0f))
                    : (Mathf.Min(x.ZoneTrees, 10) * 0.9f);
                if (personality == AIPersonality.WoodlandBuilder && x.ZoneTrees >= 5) score += 9f;
            }

            // Stage 2: Finite Stone priority (limited per match, powers Defense Towers)
            if (x.ZoneStone > 0)
            {
                bool urgentStone = x.OwnedStoneLeft < 14 || x.CurrentStone < 6;
                score += (urgentStone ? 52f : 32f) + Mathf.Min(x.ZoneStone, 26) * 0.8f;
                if (personality == AIPersonality.StoneFortifier) score += 10f;
            }

            // Stage 3: Food & Soldier sustainment (climbs once Wood + Stone base is primed)
            bool economyPrimed = x.Woodcutters >= 1 && (x.Quarries >= 1 || x.OwnedStoneLeft >= 10);
            float foodWeight = economyPrimed ? 1.15f : 0.70f;
            bool hasUnlimitedFood = x.ZoneFertileFields > 0 || (x.ZoneFishShoals > 0 && !x.ZoneHasBridge);
            if (hasUnlimitedFood)
            {
                score += (x.FoodHouses < 2 ? 38f : (x.FoodHouses < 3 ? 24f : 12f)) * foodWeight;
            }
            else if (x.ZoneFishShoals > 0)
            {
                score += (x.FoodHouses < 2 ? 22f : 12f) * foodWeight;
            }
            else if (x.ZoneDeer > 0 && x.FoodHouses < 2)
            {
                score += 12f * foodWeight;
            }

            if (x.IsCenterZone)
            {
                score += personality == AIPersonality.VanguardRaider ? 26f : 16f;
            }

            return score + jitter;
        }

        public static float ScoreActionUtility(
            AIActionKind action,
            in DomesticDecisionInput d,
            AIPersonality personality,
            float jitter = 0f)
        {
            switch (action)
            {
                case AIActionKind.BuildWoodcutter:
                {
                    if (d.ZonesNeedingWoodcutter <= 0) return -1000f;
                    if (d.Woodcutters == 0)
                    {
                        float s = 86f + (d.HomeUntappedWood > 0 ? 8f : 0f);
                        if (personality == AIPersonality.WoodlandBuilder) s += 8f;
                        return s + jitter;
                    }
                    if (d.Woodcutters < 2 || (d.OwnedZones >= 3 && d.Woodcutters < 3 && d.CurrentWood < 8))
                    {
                        float s = d.CurrentWood < 5 ? 74f : 63f;
                        if (personality == AIPersonality.WoodlandBuilder) s += 7f;
                        return s + jitter;
                    }
                    return -1000f;
                }

                case AIActionKind.BuildPathfinder:
                {
                    if (d.HasPathfinder) return -1000f;
                    float s = d.Woodcutters >= 1 ? 82f : 71f;
                    if (personality == AIPersonality.Balanced) s += 4f;
                    if (personality == AIPersonality.VanguardRaider) s += 6f;
                    return s + jitter;
                }

                case AIActionKind.BuildStoneQuarry:
                {
                    if (d.ZonesNeedingQuarry <= 0) return -1000f;
                    if (d.Quarries == 0)
                    {
                        float s = 76f + (d.HomeUntappedStone > 0 ? 10f : 0f) + (d.Woodcutters >= 1 ? 6f : -4f);
                        if (personality == AIPersonality.StoneFortifier) s += 8f;
                        return s + jitter;
                    }
                    if (d.Quarries < 2 || d.CurrentStone < 6)
                    {
                        float s = 64f + (d.CurrentStone < 5 ? 10f : 0f);
                        if (personality == AIPersonality.StoneFortifier) s += 7f;
                        return s + jitter;
                    }
                    return -1000f;
                }

                case AIActionKind.BuildFoodHouse:
                {
                    if (d.ZonesNeedingFood <= 0) return -1000f;
                    if (d.FoodHouses == 0)
                    {
                        float s = 72f + (d.HomeUntappedFood > 0 ? 9f : 0f) + (d.CurrentFood < 6 ? 8f : 0f);
                        if (personality == AIPersonality.Balanced) s += 5f;
                        return s + jitter;
                    }
                    if (d.FoodHouses < 2 || d.CurrentFood < 10 || (d.Barracks >= 1 && d.FoodHouses < 3))
                    {
                        float s = 62f + (d.CurrentFood < 8 ? 12f : 2f) + (d.Barracks >= 1 ? 6f : 0f);
                        return s + jitter;
                    }
                    return -1000f;
                }

                case AIActionKind.BuildBarracks:
                {
                    if (d.Woodcutters < 1) return -1000f;
                    if (d.Barracks == 0)
                    {
                        float s = (d.FoodHouses >= 1 || d.CurrentFood >= 6) ? 75f : 56f;
                        if (d.HasSafeHomeBuffer || d.OwnedZones >= 2) s += 6f;
                        if (personality == AIPersonality.VanguardRaider) s += 10f;
                        return s + jitter;
                    }
                    if (d.Barracks < 3 && d.OwnedZones >= 3 && d.FoodHouses >= 2 && d.CurrentFood >= 6)
                    {
                        float s = d.Barracks == 1 ? 68f : 58f;
                        if (d.CurrentFood >= 14) s += 8f;
                        if (personality == AIPersonality.VanguardRaider) s += 9f;
                        return s + jitter;
                    }
                    return -1000f;
                }

                case AIActionKind.ClaimNeutralZone:
                {
                    if (!d.CanExpandNeutral) return -1000f;
                    if (d.HasUrgentHomeSecurityNeutral)
                    {
                        return 108f + jitter;
                    }
                    if (!d.AllowNonSecurityExpansion && d.HasSafeHomeBuffer)
                    {
                        return -1000f;
                    }

                    bool homeResourcesRemaining = !d.HasHomeWoodcutter
                        || (d.HomeUntappedStone > 0 && !d.HasHomeQuarry)
                        || (d.HomeUntappedFood > 0 && !d.HasHomeFood && d.OwnedZones == 1);

                    float s = 58f;
                    if (!d.HasSafeHomeBuffer)
                    {
                        // Claiming surrounding home neighbors protects Town Hall from 1-attack defeat
                        s += 24f;
                    }
                    if (d.OwnedStoneLeft < 10 && d.CurrentStone < 6)
                    {
                        s += 18f;
                    }
                    if (d.Woodcutters >= 1 && d.Quarries >= 1)
                    {
                        s += 8f;
                    }
                    if (d.OwnedZones == 1 && homeResourcesRemaining)
                    {
                        // Prefer tapping home-zone resources before sprawling when safe
                        s -= 34f;
                    }
                    if (personality == AIPersonality.StoneFortifier) s += 5f;
                    return s + jitter;
                }

                case AIActionKind.BuildMilitiaGarrison:
                {
                    if (!d.CanProtectThreatenedZone) return -1000f;
                    if (d.HasUnprotectedHomeUnderThreat)
                    {
                        float s = 88f;
                        if (personality == AIPersonality.StoneFortifier) s += 8f;
                        return s + jitter;
                    }
                    if (d.CurrentWood >= 14)
                    {
                        float s = 58f + (d.Quarries >= 1 ? 6f : 0f);
                        if (personality == AIPersonality.StoneFortifier) s += 8f;
                        return s + jitter;
                    }
                    return -1000f;
                }

                default:
                    return -1000f;
            }
        }

        public static float ScoreAssaultTarget(
            bool isEnemyHome,
            bool bordersAiHome,
            int enemyValuableBuildings,
            int idleSoldiers,
            float distToEnemyHall,
            AIPersonality personality)
        {
            float score = -distToEnemyHall * 0.50f;
            if (bordersAiHome)
            {
                // Top priority: push opponent off zones directly bordering AI Town Hall
                score += 75f;
            }
            if (isEnemyHome)
            {
                score += idleSoldiers >= 6 ? 65f : -20f;
            }
            score += enemyValuableBuildings * 24f;
            if (personality == AIPersonality.VanguardRaider) score += 8f;
            return score;
        }
    }
}
