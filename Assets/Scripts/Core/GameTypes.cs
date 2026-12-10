using System;

namespace SunnySettlers.Core
{
    public enum Faction
    {
        None = 0,
        Blue = 1,
        Red = 2
    }

    public enum ResourceType
    {
        Wood = 0,
        Stone = 1,
        Food = 2
    }

    /// <summary>
    /// Starting Town Hall plus 7 buildable house types.
    /// </summary>
    public enum BuildingType
    {
        TownHall = 0,
        Woodcutter = 1,
        StoneQuarry = 2,
        HunterLodge = 3,
        Barracks = 4,
        DefenseTower = 5,
        Farm = 6,
        FishermanHut = 7,
        PathfinderLodge = 8,
        MilitiaGarrison = 9
    }

    /// <summary>
    /// 9 distinct autonomous & garrison unit types.
    /// </summary>
    public enum UnitType
    {
        Carrier = 0,
        Builder = 1,
        Gatherer = 2,
        Hunter = 3,
        Soldier = 4,
        Farmer = 5,
        Fisherman = 6,
        Pathfinder = 7,
        Militia = 8
    }

    public enum GathererRole
    {
        Woodcutter = 0,
        Stonemason = 1
    }

    public enum BuildingState
    {
        AssaultContested = 0,
        Blueprint = 1,
        UnderConstruction = 2,
        Complete = 3,
        UnderDemolition = 4
    }

    public enum UnitActionAnim
    {
        Idle = 0,
        Walk = 1,
        Carry = 2,
        HammerBuild = 3,
        SawBuild = 4,
        ChopTree = 5,
        MineStone = 6,
        Stalk = 7,
        AimBow = 8,
        ShootBow = 9,
        CombatSlash = 10,
        CombatParry = 11,
        Cheer = 12,
        Die = 13,
        FarmWork = 14,
        FishCast = 15,
        FishWait = 16,
        FishReel = 17,
        ScoutInvestigate = 18
    }

    public enum MatchMode
    {
        SinglePlayerVsAI = 0,
        OnlinePvPHost = 1,
        OnlinePvPClient = 2,
        DedicatedServer = 3
    }

    public static class FactionUtility
    {
        public static Faction GetEnemy(Faction faction)
        {
            if (faction == Faction.Blue) return Faction.Red;
            if (faction == Faction.Red) return Faction.Blue;
            return Faction.None;
        }

        public static string GetDisplayName(Faction faction)
        {
            if (faction == Faction.Blue) return "Blue";
            if (faction == Faction.Red) return "Red";
            return "Neutral";
        }
    }

    public enum GameState
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        Victory = 3,
        Defeat = 4
    }

    public enum AssaultState
    {
        Marching = 0,
        Fighting = 1,
        DestroyingEnemyTower = 2,
        WonAwaitingBuild = 3,
        EnemyDemolishingOurs = 4,
        Completed = 5,
        FailedCanceled = 6
    }

    public enum BuildingAlertKind
    {
        None = 0,
        Exhausted = 1,
        WaitingRespawn = 2
    }

    [Serializable]
    public struct BuildingSpec
    {
        public BuildingType Type;
        public string DisplayName;
        public string Hotkey;
        public int WoodCost;
        public int StoneCost;
        public int FoodCost;
        public float FootprintRadius;
        public float TerritoryRadius;
        public float BuildWorkSeconds;
        public float MaxHp;
        public bool CanPlaceOnEnemyLand;
        public string ShortSummary;
    }
}
