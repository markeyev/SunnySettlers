using System;
using UnityEngine;

namespace SunnySettlers.Core
{
    public enum Faction
    {
        None = 0,
        Blue = 1,
        Red = 2,
        Gold = 3,
        Purple = 4
    }

    public enum MatchFormat
    {
        Duel1v1 = 0,
        FreeForAll3P = 1,
        Teams2v2 = 2,
        FreeForAll4P = 3
    }

    public enum SeatControllerKind
    {
        Human = 0,
        AI = 1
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

    public enum UnitGender
    {
        Male = 0,
        Female = 1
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
        public const int MaxPlayableFactions = 4;
        public static readonly Faction[] AllPlayableFactions = { Faction.Blue, Faction.Red, Faction.Gold, Faction.Purple };

        public static int ToIndex(Faction faction)
        {
            switch (faction)
            {
                case Faction.Blue: return 0;
                case Faction.Red: return 1;
                case Faction.Gold: return 2;
                case Faction.Purple: return 3;
                default: return -1;
            }
        }

        public static Faction FromIndex(int index)
        {
            switch (index)
            {
                case 0: return Faction.Blue;
                case 1: return Faction.Red;
                case 2: return Faction.Gold;
                case 3: return Faction.Purple;
                default: return Faction.None;
            }
        }

        public static Faction GetEnemy(Faction faction)
        {
            if (faction == Faction.Blue) return Faction.Red;
            if (faction == Faction.Red) return Faction.Blue;
            if (faction == Faction.Gold) return Faction.Red;
            if (faction == Faction.Purple) return Faction.Blue;
            return Faction.None;
        }

        public static string GetDisplayName(Faction faction)
        {
            switch (faction)
            {
                case Faction.Blue: return "Blue";
                case Faction.Red: return "Red";
                case Faction.Gold: return "Gold";
                case Faction.Purple: return "Purple";
                default: return "Neutral";
            }
        }
    }

    [Serializable]
    public class MatchConfig
    {
        public int PlayerCount = 2;
        public MatchFormat Format = MatchFormat.Duel1v1;
        public Faction LocalFaction = Faction.Blue;
        public SeatControllerKind[] Seats =
        {
            SeatControllerKind.Human,
            SeatControllerKind.AI,
            SeatControllerKind.AI,
            SeatControllerKind.AI
        };
        public int[] TeamIds = { 0, 1, 2, 3 };

        public static MatchConfig Create1v1(Faction local = Faction.Blue, bool secondIsAi = true)
        {
            return new MatchConfig
            {
                PlayerCount = 2,
                Format = MatchFormat.Duel1v1,
                LocalFaction = local == Faction.Red ? Faction.Red : Faction.Blue,
                Seats = new[]
                {
                    local == Faction.Blue ? SeatControllerKind.Human : (secondIsAi ? SeatControllerKind.AI : SeatControllerKind.Human),
                    local == Faction.Red ? SeatControllerKind.Human : (secondIsAi ? SeatControllerKind.AI : SeatControllerKind.Human),
                    SeatControllerKind.AI,
                    SeatControllerKind.AI
                },
                TeamIds = new[] { 0, 1, 2, 3 }
            };
        }

        public static MatchConfig Create3PFreeForAll(Faction local = Faction.Blue, bool fillAi = true)
        {
            SeatControllerKind other = fillAi ? SeatControllerKind.AI : SeatControllerKind.Human;
            int localIdx = Mathf.Clamp(FactionUtility.ToIndex(local), 0, 2);
            var seats = new[] { other, other, other, SeatControllerKind.AI };
            seats[localIdx] = SeatControllerKind.Human;
            return new MatchConfig
            {
                PlayerCount = 3,
                Format = MatchFormat.FreeForAll3P,
                LocalFaction = FactionUtility.FromIndex(localIdx),
                Seats = seats,
                TeamIds = new[] { 0, 1, 2, 3 }
            };
        }

        public static MatchConfig Create4PTeams2v2(Faction local = Faction.Blue, bool fillAi = true)
        {
            SeatControllerKind other = fillAi ? SeatControllerKind.AI : SeatControllerKind.Human;
            int localIdx = Mathf.Clamp(FactionUtility.ToIndex(local), 0, 3);
            var seats = new[] { other, other, other, other };
            seats[localIdx] = SeatControllerKind.Human;
            // Team 0 = Blue (0) + Gold (2); Team 1 = Red (1) + Purple (3)
            return new MatchConfig
            {
                PlayerCount = 4,
                Format = MatchFormat.Teams2v2,
                LocalFaction = FactionUtility.FromIndex(localIdx),
                Seats = seats,
                TeamIds = new[] { 0, 1, 0, 1 }
            };
        }

        public static MatchConfig Create4PFreeForAll(Faction local = Faction.Blue, bool fillAi = true)
        {
            SeatControllerKind other = fillAi ? SeatControllerKind.AI : SeatControllerKind.Human;
            int localIdx = Mathf.Clamp(FactionUtility.ToIndex(local), 0, 3);
            var seats = new[] { other, other, other, other };
            seats[localIdx] = SeatControllerKind.Human;
            return new MatchConfig
            {
                PlayerCount = 4,
                Format = MatchFormat.FreeForAll4P,
                LocalFaction = FactionUtility.FromIndex(localIdx),
                Seats = seats,
                TeamIds = new[] { 0, 1, 2, 3 }
            };
        }

        public bool IsFactionActive(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return idx >= 0 && idx < Mathf.Clamp(PlayerCount, 2, FactionUtility.MaxPlayableFactions);
        }

        public void GetActiveFactions(System.Collections.Generic.List<Faction> results)
        {
            results.Clear();
            int count = Mathf.Clamp(PlayerCount, 2, FactionUtility.MaxPlayableFactions);
            for (int i = 0; i < count; i++)
            {
                results.Add(FactionUtility.FromIndex(i));
            }
        }

        public int GetTeamId(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0 || idx >= Mathf.Clamp(PlayerCount, 2, FactionUtility.MaxPlayableFactions) || TeamIds == null || idx >= TeamIds.Length)
                return -1;
            return TeamIds[idx];
        }

        public static int GetPlayerCountForFormat(MatchFormat format)
        {
            switch (format)
            {
                case MatchFormat.FreeForAll3P: return 3;
                case MatchFormat.Teams2v2:
                case MatchFormat.FreeForAll4P: return 4;
                default: return 2;
            }
        }

        public void SetSeatController(Faction faction, SeatControllerKind kind)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx >= 0 && Seats != null && idx < Seats.Length)
            {
                Seats[idx] = kind;
            }
        }

        public bool AreAllies(Faction a, Faction b)
        {
            if (a == Faction.None || b == Faction.None) return false;
            if (!IsFactionActive(a) || !IsFactionActive(b)) return false;
            return a == b || GetTeamId(a) == GetTeamId(b);
        }

        public bool AreEnemies(Faction a, Faction b)
        {
            if (a == Faction.None || b == Faction.None || a == b) return false;
            if (!IsFactionActive(a) || !IsFactionActive(b)) return false;
            return GetTeamId(a) != GetTeamId(b);
        }

        public bool IsAIControlled(Faction faction)
        {
            if (!IsFactionActive(faction)) return false;
            int idx = FactionUtility.ToIndex(faction);
            return Seats != null && idx >= 0 && idx < Seats.Length && Seats[idx] == SeatControllerKind.AI;
        }

        public MatchConfig Clone()
        {
            return new MatchConfig
            {
                PlayerCount = PlayerCount,
                Format = Format,
                LocalFaction = LocalFaction,
                Seats = Seats != null ? (SeatControllerKind[])Seats.Clone() : new[] { SeatControllerKind.Human, SeatControllerKind.AI, SeatControllerKind.AI, SeatControllerKind.AI },
                TeamIds = TeamIds != null ? (int[])TeamIds.Clone() : new[] { 0, 1, 2, 3 }
            };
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
