using System;
using SunnySettlers.Core;
using Unity.Netcode;
using UnityEngine;

namespace SunnySettlers.Networking
{
    /// <summary>
    /// Documented networking budgets and constants matching NETWORKING.md.
    /// </summary>
    public static class PvPConfig
    {
        public const int MaxPlayers = 4;
        public const int MaxRelevantObjects = 240;
        public const float UnitSnapshotRateHz = 10f;
        public const float BuildingSnapshotRateHz = 2f;
        public const float ResourceSnapshotRateHz = 2f;
        public const float TargetMaxBandwidthKBps = 40f;
        public const int JoinCodeLength = 6;
        public const int MaxUnitsPerUnreliableChunk = 32;
        public const int MaxBuildingsPerUnreliableChunk = 24;
        public const float ServerSnapshotStallWarningSeconds = 2.5f;

        public static int ComputeChunkCount(int totalItems, int chunkSize)
        {
            if (chunkSize <= 0) return 1;
            if (totalItems <= 0) return 1;
            return (totalItems + chunkSize - 1) / chunkSize;
        }

        public static uint FullChunkMask(byte totalChunks)
        {
            if (totalChunks == 0) return 0u;
            if (totalChunks >= 32) return uint.MaxValue;
            return (1u << totalChunks) - 1u;
        }

        public static bool TryResolveClientVictory(Faction winner, Faction localFaction, out bool clientWon)
        {
            return TryResolveClientVictory(winner, localFaction, null, out clientWon);
        }

        public static bool TryResolveClientVictory(Faction winner, Faction localFaction, MatchConfig matchConfig, out bool clientWon)
        {
            if (winner == Faction.None || localFaction == Faction.None)
            {
                clientWon = false;
                return false;
            }
            clientWon = matchConfig != null ? matchConfig.AreAllies(winner, localFaction) : (winner == localFaction);
            return true;
        }
    }

    public enum PvPMatchPhase : byte
    {
        WaitingForOpponent = 0,
        Playing = 1,
        Paused = 2,
        Ended = 3
    }

    public struct RankedResultSummary
    {
        public bool IsRanked;
        public byte WinnerFaction;
        public int BlueBefore;
        public int BlueAfter;
        public int BlueDelta;
        public int RedBefore;
        public int RedAfter;
        public int RedDelta;
        public string Reason;
    }

    public struct PvPEconomySnapshot : INetworkSerializeByMemcpy, IEquatable<PvPEconomySnapshot>
    {
        public short BlueWood, BlueStone, BlueFood, BlueReservedWood, BlueReservedStone;
        public short RedWood, RedStone, RedFood, RedReservedWood, RedReservedStone;
        public short GoldWood, GoldStone, GoldFood, GoldReservedWood, GoldReservedStone;
        public short PurpleWood, PurpleStone, PurpleFood, PurpleReservedWood, PurpleReservedStone;
        public byte FedFlags; // bits 0..3: Blue, Red, Gold, Purple
        public byte EliminatedFlags; // bits 0..3: Blue, Red, Gold, Purple
        public ulong BlueFogMask;
        public ulong RedFogMask;
        public ulong GoldFogMask;
        public ulong PurpleFogMask;
        public float MatchElapsedSeconds;
        public int BlueRallyTowerNetId;
        public int RedRallyTowerNetId;
        public int GoldRallyTowerNetId;
        public int PurpleRallyTowerNetId;

        public bool BlueFed => (FedFlags & 1) != 0;
        public bool RedFed => (FedFlags & 2) != 0;

        public int GetRallyTowerNetId(Faction faction)
        {
            switch (faction)
            {
                case Faction.Blue: return BlueRallyTowerNetId;
                case Faction.Red: return RedRallyTowerNetId;
                case Faction.Gold: return GoldRallyTowerNetId;
                case Faction.Purple: return PurpleRallyTowerNetId;
                default: return 0;
            }
        }

        public bool IsFed(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return idx >= 0 && (FedFlags & (1 << idx)) != 0;
        }

        public bool IsEliminated(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return idx >= 0 && (EliminatedFlags & (1 << idx)) != 0;
        }

        public ulong GetFogMask(Faction faction)
        {
            switch (faction)
            {
                case Faction.Blue: return BlueFogMask;
                case Faction.Red: return RedFogMask;
                case Faction.Gold: return GoldFogMask;
                case Faction.Purple: return PurpleFogMask;
                default: return 0UL;
            }
        }

        public bool Equals(PvPEconomySnapshot other)
        {
            return BlueWood == other.BlueWood
                && BlueStone == other.BlueStone
                && BlueFood == other.BlueFood
                && BlueReservedWood == other.BlueReservedWood
                && BlueReservedStone == other.BlueReservedStone
                && RedWood == other.RedWood
                && RedStone == other.RedStone
                && RedFood == other.RedFood
                && RedReservedWood == other.RedReservedWood
                && RedReservedStone == other.RedReservedStone
                && GoldWood == other.GoldWood
                && GoldStone == other.GoldStone
                && GoldFood == other.GoldFood
                && GoldReservedWood == other.GoldReservedWood
                && GoldReservedStone == other.GoldReservedStone
                && PurpleWood == other.PurpleWood
                && PurpleStone == other.PurpleStone
                && PurpleFood == other.PurpleFood
                && PurpleReservedWood == other.PurpleReservedWood
                && PurpleReservedStone == other.PurpleReservedStone
                && FedFlags == other.FedFlags
                && EliminatedFlags == other.EliminatedFlags
                && BlueFogMask == other.BlueFogMask
                && RedFogMask == other.RedFogMask
                && GoldFogMask == other.GoldFogMask
                && PurpleFogMask == other.PurpleFogMask
                && Mathf.Abs(MatchElapsedSeconds - other.MatchElapsedSeconds) < 0.25f
                && BlueRallyTowerNetId == other.BlueRallyTowerNetId
                && RedRallyTowerNetId == other.RedRallyTowerNetId
                && GoldRallyTowerNetId == other.GoldRallyTowerNetId
                && PurpleRallyTowerNetId == other.PurpleRallyTowerNetId;
        }
    }

    public struct PvPBuildingSnapshot : INetworkSerializable
    {
        public int NetId;
        public byte Type;
        public byte Owner;
        public byte State;
        public byte AlertKind;
        public Vector3 Pos;
        public float Yaw;
        public float BuildProgress;
        public float CurrentHp;
        public float MaxHp;
        public byte DeliveredWood;
        public byte DeliveredStone;
        public byte TrainProgressByte; // 255 = not training, 0..254 = normalized 0..1 progress

        public static byte EncodeTrainProgress(bool isTraining, float progress01)
        {
            if (!isTraining) return 255;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(progress01) * 254f), 0, 254);
        }

        public static void DecodeTrainProgress(byte encoded, out bool isTraining, out float progress01)
        {
            if (encoded == 255)
            {
                isTraining = false;
                progress01 = 0f;
                return;
            }
            isTraining = true;
            progress01 = Mathf.Clamp01(encoded / 254f);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref NetId);
            serializer.SerializeValue(ref Type);
            serializer.SerializeValue(ref Owner);
            serializer.SerializeValue(ref State);
            serializer.SerializeValue(ref AlertKind);
            serializer.SerializeValue(ref Pos);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref BuildProgress);
            serializer.SerializeValue(ref CurrentHp);
            serializer.SerializeValue(ref MaxHp);
            serializer.SerializeValue(ref DeliveredWood);
            serializer.SerializeValue(ref DeliveredStone);
            serializer.SerializeValue(ref TrainProgressByte);
        }
    }

    public struct PvPUnitSnapshot : INetworkSerializable
    {
        public int NetId;
        public byte Type;
        public byte Owner;
        public byte GatherRole;
        public byte Anim;
        public byte CarriedRes; // 0 = none, 1 = Wood+1 (1..3)
        public Vector3 Pos;
        public float Yaw;
        public float HpRatio;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref NetId);
            serializer.SerializeValue(ref Type);
            serializer.SerializeValue(ref Owner);
            serializer.SerializeValue(ref GatherRole);
            serializer.SerializeValue(ref Anim);
            serializer.SerializeValue(ref CarriedRes);
            serializer.SerializeValue(ref Pos);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref HpRatio);
        }
    }

    public struct PvPWildlifeSnapshot : INetworkSerializable
    {
        public Vector3 Pos;
        public float Yaw;
        public byte Flags; // bit 0: IsAlive, bit 1: HasMeatPickup

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Pos);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref Flags);
        }
    }

    public struct PvPZoneFenceSnapshot : INetworkSerializable
    {
        public byte ZoneX;
        public byte ZoneY;
        public byte Flags; // bit 0 = UnderSiege
        public float CooldownRemaining;

        public bool UnderSiege => (Flags & 1) != 0;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ZoneX);
            serializer.SerializeValue(ref ZoneY);
            serializer.SerializeValue(ref Flags);
            serializer.SerializeValue(ref CooldownRemaining);
        }
    }
}
