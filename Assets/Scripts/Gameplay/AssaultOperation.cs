using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Tracks an enemy-land Defense Tower invasion:
    /// - Victory: unlocks tower blueprint so Carriers & Builders construct it and flip territory.
    /// - Defeat: all attacking soldiers perish, tower blueprint cancels, and reserved resources refund!
    /// </summary>
    public class AssaultOperation
    {
        public BuildingInstance TargetTower { get; }
        public Faction Attacker { get; }
        public Faction Defender { get; }
        public int ReservedWood { get; }
        public int ReservedStone { get; }
        public AssaultState State { get; private set; } = AssaultState.Marching;

        public readonly List<SettlerUnit> Attackers = new List<SettlerUnit>();
        public readonly List<SettlerUnit> Defenders = new List<SettlerUnit>();

        private float _marchTimer;

        public AssaultOperation(
            BuildingInstance targetTower,
            Faction attacker,
            Faction defender,
            int reservedWood,
            int reservedStone)
        {
            TargetTower = targetTower;
            Attacker = attacker;
            Defender = defender;
            ReservedWood = reservedWood;
            ReservedStone = reservedStone;
        }

        public Vector3 RallyPoint => TargetTower != null ? TargetTower.transform.position : Vector3.zero;

        public int AliveAttackerCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Attackers.Count; i++)
                {
                    if (Attackers[i] != null && Attackers[i].IsAlive) count++;
                }
                return count;
            }
        }

        public int AliveDefenderCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Defenders.Count; i++)
                {
                    if (Defenders[i] != null && Defenders[i].IsAlive) count++;
                }
                return count;
            }
        }

        public void Evaluate(
            IReadOnlyList<SettlerUnit> allUnits,
            FactionEconomy attackerEconomy,
            out bool didWinBattle,
            out bool didLoseAndRefund)
        {
            didWinBattle = false;
            didLoseAndRefund = false;

            if (State == AssaultState.Completed || State == AssaultState.FailedCanceled) return;

            if (TargetTower == null || TargetTower.IsDestroyed)
            {
                State = AssaultState.FailedCanceled;
                return;
            }

            if (State == AssaultState.WonAwaitingBuild)
            {
                if (TargetTower.State == BuildingState.Complete)
                {
                    State = AssaultState.Completed;
                }
                return;
            }

            _marchTimer += Time.deltaTime;

            // Pull any nearby idle defender soldiers into defense automatically
            for (int i = 0; i < allUnits.Count; i++)
            {
                SettlerUnit u = allUnits[i];
                if (u == null || !u.IsAlive || u.Type != UnitType.Soldier || u.Owner != Defender) continue;
                if (u.AssignedAssault == null && Vector3.Distance(u.transform.position, RallyPoint) <= 26f)
                {
                    u.AssignToAssault(this, false);
                    if (!Defenders.Contains(u)) Defenders.Add(u);
                }
            }

            int aliveAtk = AliveAttackerCount;
            if (aliveAtk == 0)
            {
                // All attacking soldiers were defeated -> cancel tower and refund escrowed resources!
                State = AssaultState.FailedCanceled;
                attackerEconomy.RefundReserved(ReservedWood, ReservedStone);
                FloatingFeedback.SpawnText(
                    RallyPoint + Vector3.up * 2.4f,
                    $"Attack Failed! +{ReservedWood}W +{ReservedStone}S Refunded",
                    Palette.AccentGold,
                    1.15f);
                TargetTower.DestroyBuilding(true);
                didLoseAndRefund = true;
                return;
            }

            // Check if any attacker has reached the contested tower site
            bool anyAttackerAtSite = false;
            for (int i = 0; i < Attackers.Count; i++)
            {
                SettlerUnit a = Attackers[i];
                if (a != null && a.IsAlive && Vector3.Distance(a.transform.position, RallyPoint) <= 6.0f)
                {
                    anyAttackerAtSite = true;
                    break;
                }
            }

            if (anyAttackerAtSite && State == AssaultState.Marching)
            {
                State = AssaultState.Fighting;
            }

            if (State == AssaultState.Fighting && _marchTimer > 1.2f && AliveDefenderCount == 0)
            {
                // Defenders wiped out (or none defending) -> victory! Unlock tower construction!
                State = AssaultState.WonAwaitingBuild;
                TargetTower.BeginBuildFromAssault();
                FloatingFeedback.SpawnText(
                    RallyPoint + Vector3.up * 2.5f,
                    "Land Cleared! Building Tower!",
                    Palette.ValidMint,
                    1.15f);
                didWinBattle = true;
            }
        }
    }
}
