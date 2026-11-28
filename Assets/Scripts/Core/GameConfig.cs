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

        // Discrete 5 x 5 = 25 Zones (each 26m x 26m across [-65, +65])
        public const int ZoneGridCount = 5;
        public const float ZoneSize = 26f;
        public const float ZoneOrigin = -65f;
        public const int TotalZones = ZoneGridCount * ZoneGridCount;

        public static readonly Vector3 BlueTownHallPos = new Vector3(-52f, 0f, -52f);
        public static readonly Vector3 RedTownHallPos = new Vector3(52f, 0f, 52f);

        public const int StartingWood = 10;
        public const int StartingStone = 8;
        public const int StartingFood = 5;

        public const int StartingBlueWood = 10;
        public const int StartingBlueStone = 9;
        public const int StartingBlueFood = 6;
        public const int StartingRedWood = 10;
        public const int StartingRedStone = 9;
        public const int StartingRedFood = 6;

        public const int StartingCarriers = 3;
        public const int StartingBuilders = 2;
        public const int StartingSoldiers = 2;
        public const int StartingBlueSoldiers = 2;
        public const int StartingRedSoldiers = 2;

        public const int MaxCarriersPerFaction = 6;
        public const int MaxBuildersPerFaction = 3;
        public const int MaxSoldiersPerFaction = 8;
        public const int MaxRedSoldiers = 6;

        public const int SoldierTrainWoodCost = 1;
        public const int SoldierTrainFoodCost = 3;
        public const float SoldierTrainDuration = 20.0f;
        public const float RedSoldierTrainDuration = 24.0f;

        public const float SoldierMaxHp = 100f;
        public const float SoldierMinDamage = 14f;
        public const float SoldierMaxDamage = 18f;
        public const float SoldierAttackCooldown = 1.15f;
        public const float SoldierReach = 1.75f;
        public const float SoldierMoveSpeed = 4.2f;
        public const float SoldierFriendlyZoneRegenPerSec = 5.0f;
        public const float UnfinishedTowerDemolitionHp = 90f;

        public const float TowerDefenseRange = 16.0f;
        public const float TownHallDefenseRange = 17.5f;
        public const float TowerArrowCooldown = 2.0f;
        public const float TowerArrowDamage = 15f;
        public const int RedMaxAssaultSquadSize = 5;

        public static int GetStartingSoldiers(Faction faction) => faction == Faction.Blue ? StartingBlueSoldiers : StartingRedSoldiers;
        public static int GetMaxSoldiers(Faction faction) => faction == Faction.Blue ? MaxSoldiersPerFaction : MaxRedSoldiers;
        public static float GetSoldierTrainDuration(Faction faction) => faction == Faction.Blue ? SoldierTrainDuration : RedSoldierTrainDuration;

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

        public const float WorkerMoveSpeed = 4.0f;
        public const float CarrierMoveSpeed = 6.0f;
        public const float HunterStalkRange = 8.0f;
        public const float StoneGatherMaxRange = 30.0f;
        public const float WoodGatherMaxRange = 28.0f;

        public static readonly BuildingType[] BuildableOrder =
        {
            BuildingType.Woodcutter,
            BuildingType.StoneQuarry,
            BuildingType.HunterLodge,
            BuildingType.Barracks,
            BuildingType.DefenseTower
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
                    MaxHp = 320f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Heart of your kingdom. Controls your Heartland zone and stores resources."
                }
            },
            {
                BuildingType.Woodcutter,
                new BuildingSpec
                {
                    Type = BuildingType.Woodcutter,
                    DisplayName = "Woodcutter",
                    Hotkey = "1",
                    WoodCost = 2,
                    StoneCost = 0,
                    FoodCost = 0,
                    FootprintRadius = 2.4f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 6.0f,
                    MaxHp = 140f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Chops trees in its home zone into Wood logs."
                }
            },
            {
                BuildingType.StoneQuarry,
                new BuildingSpec
                {
                    Type = BuildingType.StoneQuarry,
                    DisplayName = "Stone Quarry",
                    Hotkey = "2",
                    WoodCost = 2,
                    StoneCost = 0,
                    FoodCost = 0,
                    FootprintRadius = 2.5f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 6.5f,
                    MaxHp = 160f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Mines finite granite deposits (20-30) in its home zone. Never respawns!"
                }
            },
            {
                BuildingType.HunterLodge,
                new BuildingSpec
                {
                    Type = BuildingType.HunterLodge,
                    DisplayName = "Hunter's Lodge",
                    Hotkey = "3",
                    WoodCost = 2,
                    StoneCost = 1,
                    FoodCost = 0,
                    FootprintRadius = 2.5f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 7.0f,
                    MaxHp = 150f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Hunts deer in its home zone for Food."
                }
            },
            {
                BuildingType.Barracks,
                new BuildingSpec
                {
                    Type = BuildingType.Barracks,
                    DisplayName = "Barracks",
                    Hotkey = "4",
                    WoodCost = 3,
                    StoneCost = 2,
                    FoodCost = 0,
                    FootprintRadius = 3.0f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 9.0f,
                    MaxHp = 220f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Trains 1 Soldier every 20s using 3 Food + 1 Wood."
                }
            },
            {
                BuildingType.DefenseTower,
                new BuildingSpec
                {
                    Type = BuildingType.DefenseTower,
                    DisplayName = "Defense Tower",
                    Hotkey = "5",
                    WoodCost = 2,
                    StoneCost = 3,
                    FoodCost = 0,
                    FootprintRadius = 2.2f,
                    TerritoryRadius = 0f,
                    BuildWorkSeconds = 7.5f,
                    MaxHp = 180f,
                    CanPlaceOnEnemyLand = true,
                    ShortSummary = "1 per Zone. Fires arrows at invaders! Place in adjacent Neutral/Enemy zone."
                }
            }
        };

        public static BuildingSpec GetSpec(BuildingType type) => Specs[type];
    }
}
