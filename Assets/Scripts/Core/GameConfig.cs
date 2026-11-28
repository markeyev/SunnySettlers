using System.Collections.Generic;
using UnityEngine;

namespace SunnySettlers.Core
{
    /// <summary>
    /// Central gameplay balance, map dimensions, and building specifications.
    /// </summary>
    public static class GameConfig
    {
        public const float IslandHalfExtent = 42f;
        public const float PlayableHalfExtent = 37f;
        public const float TerritoryCellSize = 2f;
        public const int TerritoryGridCount = 42; // 42 * 2 = 84m

        public static readonly Vector3 BlueTownHallPos = new Vector3(-21f, 0f, -17f);
        public static readonly Vector3 RedTownHallPos = new Vector3(21f, 0f, 17f);

        public const int StartingWood = 10;
        public const int StartingStone = 8;
        public const int StartingFood = 6;

        public const int StartingCarriers = 3;
        public const int StartingBuilders = 2;
        public const int StartingSoldiers = 2;

        public const int MaxCarriersPerFaction = 5;
        public const int MaxBuildersPerFaction = 3;
        public const int MaxSoldiersPerFaction = 10;

        public const int SoldierTrainWoodCost = 1;
        public const int SoldierTrainFoodCost = 2;
        public const float SoldierTrainDuration = 8.0f;

        public const float SoldierMaxHp = 100f;
        public const float SoldierMinDamage = 19f;
        public const float SoldierMaxDamage = 25f;
        public const float SoldierAttackCooldown = 0.95f;
        public const float SoldierReach = 1.75f;
        public const float SoldierMoveSpeed = 4.5f;

        public const float WorkerMoveSpeed = 4.2f;
        public const float HunterStalkRange = 8.0f;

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
                    TerritoryRadius = 17.5f,
                    BuildWorkSeconds = 12f,
                    MaxHp = 400f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Heart of your kingdom. Stores all Wood, Stone & Food."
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
                    ShortSummary = "Chops nearby pine & oak trees into Wood logs."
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
                    ShortSummary = "Mines granite boulders into Stone blocks."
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
                    ShortSummary = "Sends a bow Hunter to stalk deer for Food."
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
                    BuildWorkSeconds = 8.5f,
                    MaxHp = 220f,
                    CanPlaceOnEnemyLand = false,
                    ShortSummary = "Trains Soldiers using 2 Food + 1 Wood."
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
                    TerritoryRadius = 13.5f,
                    BuildWorkSeconds = 8.0f,
                    MaxHp = 240f,
                    CanPlaceOnEnemyLand = true,
                    ShortSummary = "Expands borders. Place on Enemy Land to launch Army Assault!"
                }
            }
        };

        public static BuildingSpec GetSpec(BuildingType type) => Specs[type];
    }
}
