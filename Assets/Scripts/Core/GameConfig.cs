using System.Collections.Generic;
using UnityEngine;

namespace SunnySettlers.Core
{
    /// <summary>
    /// Central gameplay balance, map dimensions, and building specifications.
    /// </summary>
    public static class GameConfig
    {
        public const float IslandHalfExtent = 74f;
        public const float PlayableHalfExtent = 65f;

        // Discrete 5 x 5 = 25 Zones for 2P; N-fold Voronoi maps up to 4P (max 64 zones in 8x8 backing grid)
        public const int ZoneGridCount = 5;
        public const int MaxZoneGridCount = 8;
        public const float ZoneSize = 26f;
        public const float ZoneOrigin = -65f;
        public const int TotalZones = ZoneGridCount * ZoneGridCount;
        public const int MaxTotalZones = MaxZoneGridCount * MaxZoneGridCount;

        public static float GetTerrainHalfExtent(int playerCount)
        {
            if (playerCount >= 4) return 128f;
            if (playerCount == 3) return 118f;
            return 96f;
        }

        public static Vector3 BlueTownHallPos = new Vector3(-52f, 0f, -52f);
        public static Vector3 RedTownHallPos = new Vector3(52f, 0f, 52f);
        public static Vector3 GoldTownHallPos = new Vector3(-52f, 0f, 52f);
        public static Vector3 PurpleTownHallPos = new Vector3(52f, 0f, -52f);

        public static Vector3 GetDefaultTownHallPos(Faction faction)
        {
            switch (faction)
            {
                case Faction.Red: return RedTownHallPos;
                case Faction.Gold: return GoldTownHallPos;
                case Faction.Purple: return PurpleTownHallPos;
                default: return BlueTownHallPos;
            }
        }

        public const int StartingWood = 12;
        public const int StartingStone = 6;
        public const int StartingFood = 8;

        public const int StartingBlueWood = 12;
        public const int StartingBlueStone = 6;
        public const int StartingBlueFood = 8;
        public const int StartingRedWood = 12;
        public const int StartingRedStone = 6;
        public const int StartingRedFood = 8;

        public const int StartingCarriers = 3;
        public const int StartingBuilders = 2;
        public const int StartingSoldiers = 2;
        public const int StartingBlueSoldiers = 2;
        public const int StartingRedSoldiers = 2;

        public const int MaxCarriersPerFaction = 6;
        public const int MaxBuildersPerFaction = 3;
        public const int MaxSoldiersPerFaction = 8;
        public const int MaxRedSoldiers = 8;
        public const float SoldierPopulationRatio = 2.3f;

        public const int SoldierTrainWoodCost = 2;
        public const int SoldierTrainFoodCost = 4;
        public const float SoldierTrainDuration = 20.0f;
        public const float RedSoldierTrainDuration = 20.0f;
        public const float ArmyUpkeepIntervalSeconds = 30.0f;

        public static int GetArmyFoodUpkeep(int soldierCount) => soldierCount > 0 ? Mathf.CeilToInt(soldierCount * 0.5f) : 0;
        public static int GetStorageCap(int occupiedZones) => Mathf.Min(80, 20 + Mathf.Max(1, occupiedZones) * 5);

        public const float SoldierMaxHp = 100f;
        public const float SoldierMinDamage = 14f;
        public const float SoldierMaxDamage = 18f;
        public const float SoldierAttackCooldown = 1.15f;
        public const float SoldierReach = 1.75f;
        public const float SoldierMoveSpeed = 4.2f;
        public const float SoldierFriendlyZoneRegenPerSec = 2.5f;
        public const float SoldierRegenDamageCooldownSeconds = 8.0f;
        public const float UnfinishedTowerDemolitionHp = 90f;

        // Zone Protection (Citizen Militia Reserve) & Building Collision
        public const float TownHallMaxHp = 1000f;
        public const float MilitiaGarrisonMaxHp = 1000f;
        public const int MilitiaGarrisonWoodCost = 10;
        public const int MilitiaDefenderVisualCount = 4;
        public const float MilitiaCounterDamage = 4.0f;
        public const float MilitiaCounterInterval = 1.8f;
        public const float MilitiaRebuildCooldownSeconds = 3f * SoldierTrainDuration;
        public const float UnitCollisionRadius = 0.35f;

        // Stuck-unit collision bypass (> 10 logical ticks in one place ignores blocking obstacles until clear)
        public const float UnitStuckTickInterval = 0.10f;
        public const int UnitCollisionBypassTriggerTicks = 10;
        public const float UnitStuckProgressRadius = 0.45f;
        public const float UnitCollisionBypassMinDuration = 1.2f;
        public const float UnitCollisionBypassMaxDuration = 4.0f;
        public const float UnitCollisionBypassHardCapDuration = 6.0f;

        public static float GetBuildingCollisionRadius(BuildingType type) =>
            GetSpec(type).FootprintRadius * 0.78f + UnitCollisionRadius;

        public const float TowerDefenseRange = 19.5f;
        public const float TownHallDefenseRange = 21.0f;
        public const float TowerArrowCooldown = 1.45f;
        public const float TowerArrowDamage = 28f;
        public const int RedMaxAssaultSquadSize = 8;
        public const float BridgeFishRareChance = 0.15f;
        public const float BridgesOpenMatchSeconds = 600f;

        public readonly struct MapResourceBudget
        {
            public readonly int TotalZones;
            public readonly int HeartlandStone;
            public readonly int NeutralRockyPairCount;
            public readonly int HeartlandTrees;
            public readonly int TargetTotalTrees;
            public readonly int ForestGrovePairCount;
            public readonly int HeartlandDeer;
            public readonly int NeutralDeerZoneCount;
            public readonly int FishShoalCount;
            public readonly int FertileFieldPairs;

            public MapResourceBudget(
                int totalZones,
                int heartlandStone,
                int neutralRockyPairCount,
                int heartlandTrees,
                int targetTotalTrees,
                int forestGrovePairCount,
                int heartlandDeer,
                int neutralDeerZoneCount,
                int fishShoalCount,
                int fertileFieldPairs)
            {
                TotalZones = totalZones;
                HeartlandStone = heartlandStone;
                NeutralRockyPairCount = neutralRockyPairCount;
                HeartlandTrees = heartlandTrees;
                TargetTotalTrees = targetTotalTrees;
                ForestGrovePairCount = forestGrovePairCount;
                HeartlandDeer = heartlandDeer;
                NeutralDeerZoneCount = neutralDeerZoneCount;
                FishShoalCount = fishShoalCount;
                FertileFieldPairs = fertileFieldPairs;
            }
        }

        /// <summary>
        /// Computes scarce, contest-driven per-match resource budgets scaled from total map zone count.
        /// Starter Heartlands receive only minimal sustenance so both kingdoms must fight over frontier and center riches.
        /// </summary>
        public static MapResourceBudget ComputeMapResourceBudget(int gridCount = ZoneGridCount)
        {
            int totalZones = Mathf.Max(9, gridCount * gridCount);
            int heartlandStone = 10; // Two small {5,5} outcrops per Heartland
            int rockyPairCount = Mathf.Clamp(Mathf.RoundToInt((totalZones * 0.28f - 3f) * 0.5f), 1, 4);
            int heartlandTrees = 4;  // Sparse starter grove (-15% Light) encourages forest expansion
            int targetTrees = Mathf.Clamp(Mathf.RoundToInt(totalZones * 2.4f), 24, 160);
            int grovePairCount = Mathf.Clamp(Mathf.RoundToInt((targetTrees - heartlandTrees * 2) / 9f), 3, 12);
            int heartlandDeer = 2;
            int neutralDeerZones = Mathf.Clamp(Mathf.RoundToInt(totalZones * 0.08f), 2, 4);
            int fishShoals = Mathf.Clamp(Mathf.RoundToInt(totalZones * 0.08f), 2, Mathf.Max(2, totalZones / 12));
            int fieldPairs = Mathf.Clamp(Mathf.RoundToInt(totalZones / 25f), 1, 2);

            return new MapResourceBudget(
                totalZones,
                heartlandStone,
                rockyPairCount,
                heartlandTrees,
                targetTrees,
                grovePairCount,
                heartlandDeer,
                neutralDeerZones,
                fishShoals,
                fieldPairs);
        }

        public static int GetStartingSoldiers(Faction faction) => faction == Faction.Blue ? StartingBlueSoldiers : StartingRedSoldiers;
        public static int GetMaxSoldiers(Faction faction) => faction == Faction.Blue ? MaxSoldiersPerFaction : MaxRedSoldiers;

        /// <summary>
        /// Dynamic soldier cap scaled by total population at a 1 : 2.3 ratio (1 soldier per 2.3 population).
        /// </summary>
        public static int GetMaxSoldiersForPopulation(int totalPopulation)
        {
            if (totalPopulation <= 0) return 0;
            return Mathf.FloorToInt((totalPopulation + 0.0001f) / SoldierPopulationRatio);
        }

        public static float GetSoldierTrainDuration(Faction faction) => SoldierTrainDuration;

        public static string FormatCountdownMMSS(float remainingSeconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(remainingSeconds));
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins}:{secs:00}";
        }

        /// <summary>
        /// Forest density speed multiplier for Woodcutters, Hunters, and wildlife regrowth in a zone.
        /// </summary>
        public static float GetForestDensityMultiplier(int zoneTreeCount)
        {
            if (zoneTreeCount <= 2) return 0.65f;
            if (zoneTreeCount <= 4) return 0.85f;
            if (zoneTreeCount <= 6) return 1.00f;
            if (zoneTreeCount <= 9) return 1.20f;
            return 1.40f;
        }

        public static string FormatForestDensityBonus(int zoneTreeCount)
        {
            if (zoneTreeCount <= 2) return "-35% Sparse";
            if (zoneTreeCount <= 4) return "-15% Light";
            if (zoneTreeCount <= 6) return "1.0x Normal";
            if (zoneTreeCount <= 9) return "+20% Lush";
            return "+40% Dense";
        }

        /// <summary>
        /// Inverse forest density multiplier for Farms: open sunny fields grow faster, crowded forests shade crops.
        /// </summary>
        public static float GetFarmTreeMultiplier(int zoneTreeCount)
        {
            if (zoneTreeCount <= 0) return 1.40f;
            if (zoneTreeCount <= 2) return 1.25f;
            if (zoneTreeCount <= 4) return 1.05f;
            if (zoneTreeCount <= 6) return 0.90f;
            if (zoneTreeCount <= 9) return 0.75f;
            return 0.60f;
        }

        public static string FormatFarmTreeBonus(int zoneTreeCount)
        {
            if (zoneTreeCount <= 0) return "+40% Open Sun";
            if (zoneTreeCount <= 2) return "+25% Sunny";
            if (zoneTreeCount <= 4) return "+5% Clear";
            if (zoneTreeCount <= 6) return "-10% Shaded";
            if (zoneTreeCount <= 9) return "-25% Wooded";
            return "-40% Overgrown";
        }

        /// <summary>
        /// Fishing speed multiplier: bridges in the zone disturb the water and reduce catch speed.
        /// </summary>
        public static float GetFishingBridgeMultiplier(bool hasBridgeInZone)
        {
            return hasBridgeInZone ? 0.70f : 1.00f;
        }

        public static string FormatFishingModifier(bool hasBridgeInZone)
        {
            return hasBridgeInZone ? "-30% Bridge Debuff" : "1.0x Calm Water";
        }

        public const float WorkerMoveSpeed = 4.0f;
        public const float CarrierMoveSpeed = 6.0f;
        public const float PathfinderMoveSpeed = 5.2f;
        public const float PathfinderInvestigateDuration = 6.5f;
        public const float TreeRegrowDuration = 95f;
        public const float DeerBaseRespawnDuration = 46f;
        public const float PathfinderForageInterval = DeerBaseRespawnDuration;
        public const float PathfinderForageSearchDuration = 4.2f;
        public const float PathfinderForageSuccessChance = 0.50f;
        public const float HunterStalkRange = 8.0f;
        public const float StoneGatherMaxRange = 30.0f;
        public const float WoodGatherMaxRange = 28.0f;

        /// <summary>
        /// Evaluates one post-exploration Pathfinder forage attempt (50% chance to find 1 random Wood/Stone/Food).
        /// </summary>
        public static bool TryRollPathfinderForage(float roll01, int resourceIndex, out ResourceType found)
        {
            if (roll01 >= PathfinderForageSuccessChance)
            {
                found = ResourceType.Wood;
                return false;
            }
            int idx = ((resourceIndex % 3) + 3) % 3;
            found = idx == 0 ? ResourceType.Wood : (idx == 1 ? ResourceType.Stone : ResourceType.Food);
            return true;
        }

        /// <summary>
        /// Pathfinder's Lodge is capped at 1 per faction; every other buildable type is capped at the faction's occupied zone count.
        /// </summary>
        public static int GetMaxBuildingsAllowed(BuildingType type, int occupiedZones)
        {
            if (type == BuildingType.TownHall || type == BuildingType.PathfinderLodge) return 1;
            return Mathf.Max(1, occupiedZones);
        }

        public static string FormatBuildCost(int wood, int stone)
        {
            if (wood > 0 && stone > 0) return $"{wood} Wood & {stone} Stone";
            if (wood > 0) return $"{wood} Wood";
            if (stone > 0) return $"{stone} Stone";
            return "Free";
        }

        public static string FormatBuildCostShort(int wood, int stone, string prefix = "", string separator = " & ")
        {
            if (wood > 0 && stone > 0) return $"{prefix}{wood}W{separator}{prefix}{stone}S";
            if (wood > 0) return $"{prefix}{wood}W";
            if (stone > 0) return $"{prefix}{stone}S";
            return "";
        }

        public static readonly BuildingType[] BuildableOrder =
        {
            BuildingType.Woodcutter,
            BuildingType.StoneQuarry,
            BuildingType.HunterLodge,
            BuildingType.Farm,
            BuildingType.FishermanHut,
            BuildingType.Barracks,
            BuildingType.DefenseTower,
            BuildingType.PathfinderLodge,
            BuildingType.MilitiaGarrison
        };

        private static readonly Dictionary<BuildingType, BuildingSpec> Specs = new Dictionary<BuildingType, BuildingSpec>
        {
            {
                BuildingType.TownHall,
                new BuildingSpec
                {
                    Type = BuildingType.TownHall,
                    DisplayName = "Town Hall",
                    Hotkey = "",
                    WoodCost = 0,
                    StoneCost = 0,
                    FoodCost = 0,
                    FootprintRadius = 4.2f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 12f,
                    MaxHp = TownHallMaxHp,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Heart of your settlement. Holds your starting zone and stores resources."
                }
            },
            {
                BuildingType.Woodcutter,
                new BuildingSpec
                {
                    Type = BuildingType.Woodcutter,
                    DisplayName = "Woodcutter's Hut",
                    Hotkey = "1",
                    WoodCost = 2,
                    StoneCost = 0,
                    FoodCost = 0,
                    FootprintRadius = 2.4f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 6.0f,
                    MaxHp = 140f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Fells nearby trees for Wood. Gathers faster in dense forests."
                }
            },
            {
                BuildingType.StoneQuarry,
                new BuildingSpec
                {
                    Type = BuildingType.StoneQuarry,
                    DisplayName = "Stone Quarry",
                    Hotkey = "2",
                    WoodCost = 3,
                    StoneCost = 0,
                    FoodCost = 0,
                    FootprintRadius = 2.5f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 6.5f,
                    MaxHp = 160f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Mines Stone from rocky deposits. Deposits are finite — expand to find more."
                }
            },
            {
                BuildingType.HunterLodge,
                new BuildingSpec
                {
                    Type = BuildingType.HunterLodge,
                    DisplayName = "Hunter's Lodge",
                    Hotkey = "3",
                    WoodCost = 3,
                    StoneCost = 1,
                    FoodCost = 0,
                    FootprintRadius = 2.5f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 7.0f,
                    MaxHp = 150f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Hunts wild deer for Food. Works best in forested zones."
                }
            },
            {
                BuildingType.Barracks,
                new BuildingSpec
                {
                    Type = BuildingType.Barracks,
                    DisplayName = "Barracks",
                    Hotkey = "6",
                    WoodCost = 4,
                    StoneCost = 2,
                    FoodCost = 0,
                    FootprintRadius = 3.0f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 9.0f,
                    MaxHp = 220f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Trains Soldiers to defend your land and capture rival zones. Costs Food and Wood."
                }
            },
            {
                BuildingType.DefenseTower,
                new BuildingSpec
                {
                    Type = BuildingType.DefenseTower,
                    DisplayName = "Watchtower",
                    Hotkey = "7",
                    WoodCost = 4,
                    StoneCost = 3,
                    FoodCost = 0,
                    FootprintRadius = 2.2f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 7.5f,
                    MaxHp = 320f,
                    CanPlaceOnEnemyLand = true,
                    ShortSummary = "1 per zone. Claims adjacent land, guards borders, launches sieges, and can be clicked to rally Soldiers."
                }
            },
            {
                BuildingType.Farm,
                new BuildingSpec
                {
                    Type = BuildingType.Farm,
                    DisplayName = "Farm",
                    Hotkey = "4",
                    WoodCost = 4,
                    StoneCost = 1,
                    FoodCost = 0,
                    FootprintRadius = 2.7f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 7.5f,
                    MaxHp = 160f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "1 per zone. Harvests endless Food from fertile fields. Cleared land boosts yield."
                }
            },
            {
                BuildingType.FishermanHut,
                new BuildingSpec
                {
                    Type = BuildingType.FishermanHut,
                    DisplayName = "Fisherman's Hut",
                    Hotkey = "5",
                    WoodCost = 3,
                    StoneCost = 1,
                    FoodCost = 0,
                    FootprintRadius = 2.4f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 7.0f,
                    MaxHp = 145f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "1 per zone. Catches endless Food from river shoals. Quieter away from bridges."
                }
            },
            {
                BuildingType.PathfinderLodge,
                new BuildingSpec
                {
                    Type = BuildingType.PathfinderLodge,
                    DisplayName = "Pathfinder's Lodge",
                    Hotkey = "8",
                    WoodCost = 2,
                    StoneCost = 0,
                    FoodCost = 0,
                    FootprintRadius = 2.4f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 6.0f,
                    MaxHp = 140f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Limit 1. Sends a Pathfinder to reveal fogged land, then forages bonus resources."
                }
            },
            {
                BuildingType.MilitiaGarrison,
                new BuildingSpec
                {
                    Type = BuildingType.MilitiaGarrison,
                    DisplayName = "Militia Bellhouse",
                    Hotkey = "9",
                    WoodCost = MilitiaGarrisonWoodCost,
                    StoneCost = 0,
                    FoodCost = 0,
                    FootprintRadius = 1.9f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 8.0f,
                    MaxHp = MilitiaGarrisonMaxHp,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "1 per zone. Rallies armed villagers who block rival Watchtowers until defeated."
                }
            }
        };

        public static BuildingSpec GetSpec(BuildingType type) => Specs[type];
    }
}
