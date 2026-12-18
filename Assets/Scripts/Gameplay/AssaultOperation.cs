using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Tracks a zone-based Defense Tower invasion:
    /// 1. Marching -> Fighting: Attackers engage defending soldiers in the target zone.
    /// 2. DestroyingEnemyTower: Once defenders fall, attackers must destroy the enemy tower in that zone before our Builder can start.
    /// 3. WonAwaitingBuild: Enemy tower destroyed -> zone is neutral -> our tower blueprint unlocks and Builder/Carriers build it.
    /// 4. EnemyDemolishingOurs: If enemy soldiers wipe out our guards before our tower completes, enemies destroy our unfinished tower and rebuild theirs if they can afford it.
    /// </summary>
    public class AssaultOperation
    {
        public Vector2Int TargetZone { get; }
        public BuildingInstance TargetTower { get; }
        public BuildingInstance EnemyControllingTower { get; }
        public int EnemyTowerSalvageStone { get; private set; }
        public Vector3 EnemyTowerLastPosition { get; private set; }
        public bool EnemyTowerStoneSalvaged { get; set; }
        public Faction Attacker { get; }
        public Faction Defender { get; }
        public int ReservedWood { get; }
        public int ReservedStone { get; }
        public AssaultState State { get; private set; } = AssaultState.Marching;

        public readonly List<SettlerUnit> Attackers = new List<SettlerUnit>();
        public readonly List<SettlerUnit> Defenders = new List<SettlerUnit>();

        private float _marchTimer;

        public AssaultOperation(
            Vector2Int targetZone,
            BuildingInstance targetTower,
            BuildingInstance enemyControllingTower,
            Faction attacker,
            Faction defender,
            int reservedWood,
            int reservedStone)
        {
            TargetZone = targetZone;
            TargetTower = targetTower;
            EnemyControllingTower = enemyControllingTower;
            Attacker = attacker;
            Defender = defender;
            ReservedWood = reservedWood;
            ReservedStone = reservedStone;
            RefreshEnemyTowerSalvageInfo();
        }

        public void RefreshEnemyTowerSalvageInfo()
        {
            if (EnemyControllingTower == null || EnemyControllingTower.Type != BuildingType.DefenseTower) return;
            EnemyTowerLastPosition = EnemyControllingTower.transform.position;
            EnemyTowerSalvageStone = EnemyControllingTower.State == BuildingState.Complete
                ? Mathf.Max(EnemyControllingTower.Spec.StoneCost, EnemyControllingTower.DeliveredStone)
                : EnemyControllingTower.DeliveredStone;
            if (EnemyControllingTower.StoneSalvaged)
            {
                EnemyTowerStoneSalvaged = true;
            }
        }

        public Vector3 RallyPoint => TargetTower != null ? TargetTower.transform.position : Vector3.zero;

        public void CancelByOwner()
        {
            State = AssaultState.FailedCanceled;
        }

        public void CompleteOnDefenderEliminated()
        {
            if (TargetTower != null && !TargetTower.IsDestroyed)
            {
                if (TargetTower.State == BuildingState.AssaultContested)
                {
                    TargetTower.BeginBuildFromAssault();
                }
                else if (TargetTower.State == BuildingState.UnderDemolition)
                {
                    TargetTower.ResumeBuildFromDemolition();
                }
                TargetTower.ActiveAssault = null;
            }
            State = AssaultState.Completed;
        }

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
            FactionEconomy attackerEconomy,
            Func<Vector3, Vector2Int> worldToZone,
            out bool didEnemyTowerFall,
            out bool didLoseAndRefund,
            out bool didEnterEnemyDemolition,
            out bool didEnemyDemolishOurs)
        {
            didEnemyTowerFall = false;
            didLoseAndRefund = false;
            didEnterEnemyDemolition = false;
            didEnemyDemolishOurs = false;

            if (State == AssaultState.Completed || State == AssaultState.FailedCanceled) return;

            RefreshEnemyTowerSalvageInfo();

            if (TargetTower == null || TargetTower.IsDestroyed)
            {
                if (State == AssaultState.EnemyDemolishingOurs)
                {
                    int delivW = TargetTower != null ? Mathf.Min(ReservedWood, TargetTower.DeliveredWood) : 0;
                    int delivS = TargetTower != null ? Mathf.Min(ReservedStone, TargetTower.DeliveredStone) : 0;
                    if (delivW > 0 || delivS > 0)
                    {
                        attackerEconomy.ConsumeReserved(delivW, delivS);
                    }
                    int wLeft = Mathf.Min(Mathf.Max(0, ReservedWood - delivW), attackerEconomy.ReservedWood);
                    int sLeft = Mathf.Min(Mathf.Max(0, ReservedStone - delivS), attackerEconomy.ReservedStone);
                    if (wLeft > 0 || sLeft > 0)
                    {
                        attackerEconomy.RefundReserved(wLeft, sLeft);
                    }
                    State = AssaultState.FailedCanceled;
                    didEnemyDemolishOurs = true;
                }
                else
                {
                    if (attackerEconomy != null)
                    {
                        int delivW = TargetTower != null ? Mathf.Min(ReservedWood, TargetTower.DeliveredWood) : 0;
                        int delivS = TargetTower != null ? Mathf.Min(ReservedStone, TargetTower.DeliveredStone) : 0;
                        int wLeft = Mathf.Min(Mathf.Max(0, ReservedWood - delivW), attackerEconomy.ReservedWood);
                        int sLeft = Mathf.Min(Mathf.Max(0, ReservedStone - delivS), attackerEconomy.ReservedStone);
                        if (wLeft > 0 || sLeft > 0)
                        {
                            attackerEconomy.RefundReserved(wLeft, sLeft);
                        }
                    }
                    State = AssaultState.FailedCanceled;
                }
                return;
            }

            _marchTimer += Time.deltaTime;

            // Defender roster is locked to the defenders present when the assault started; no mid-siege Barracks refills.
            int aliveAtk = AliveAttackerCount;
            int aliveDef = AliveDefenderCount;

            // Case 1: Pre-unlock phases (Marching, Fighting, DestroyingEnemyTower)
            if (State == AssaultState.Marching || State == AssaultState.Fighting || State == AssaultState.DestroyingEnemyTower)
            {
                if (aliveAtk == 0)
                {
                    State = AssaultState.FailedCanceled;
                    attackerEconomy.RefundReserved(ReservedWood, ReservedStone);
                    FloatingFeedback.SpawnText(
                        RallyPoint + Vector3.up * 2.4f,
                        $"Attack Repelled! {GameConfig.FormatBuildCostShort(ReservedWood, ReservedStone, "+", " ")} Refunded",
                        Palette.AccentGold,
                        1.1f);
                    TargetTower.DestroyBuilding(true);
                    didLoseAndRefund = true;
                    return;
                }

                if (State == AssaultState.Marching)
                {
                    for (int i = 0; i < Attackers.Count; i++)
                    {
                        SettlerUnit a = Attackers[i];
                        if (a != null && a.IsAlive && (worldToZone(a.transform.position) == TargetZone || Vector3.Distance(a.transform.position, RallyPoint) <= 10f))
                        {
                            State = AssaultState.Fighting;
                            break;
                        }
                    }
                }

                if (State == AssaultState.Fighting && aliveDef == 0)
                {
                    if (EnemyControllingTower != null && !EnemyControllingTower.IsDestroyed)
                    {
                        State = AssaultState.DestroyingEnemyTower;
                        FloatingFeedback.SpawnText(
                            EnemyControllingTower.transform.position + Vector3.up * 2.6f,
                            "Sieging Rival Watchtower!",
                            Palette.AccentGold,
                            1.05f);
                    }
                    else
                    {
                        UnlockOurTowerBuild(out didEnemyTowerFall);
                    }
                    return;
                }

                if (State == AssaultState.DestroyingEnemyTower)
                {
                    if (EnemyControllingTower == null || EnemyControllingTower.IsDestroyed)
                    {
                        UnlockOurTowerBuild(out didEnemyTowerFall);
                    }
                }
                return;
            }

            // Case 2: WonAwaitingBuild (Enemy tower is gone, Builder/Carriers building ours while attackers guard)
            if (State == AssaultState.WonAwaitingBuild)
            {
                if (TargetTower.State == BuildingState.Complete)
                {
                    State = AssaultState.Completed;
                    return;
                }

                // Counter-capture! If our guarding soldiers are wiped out by enemy soldiers before tower finishes,
                // enemies start destroying our unfinished tower! If all attackers fell with no enemies present, cancel unguarded tower.
                if (aliveAtk == 0 && aliveDef > 0)
                {
                    State = AssaultState.EnemyDemolishingOurs;
                    TargetTower.MarkUnderDemolition();
                    FloatingFeedback.SpawnText(
                        RallyPoint + Vector3.up * 2.5f,
                        "Soldiers Fallen! Enemy Tearing Down Watchtower!",
                        Palette.AlertCoral,
                        1.1f);
                    didEnterEnemyDemolition = true;
                }
                else if (aliveAtk == 0)
                {
                    int wLeft = Mathf.Min(Mathf.Max(0, ReservedWood - TargetTower.DeliveredWood), attackerEconomy.ReservedWood);
                    int sLeft = Mathf.Min(Mathf.Max(0, ReservedStone - TargetTower.DeliveredStone), attackerEconomy.ReservedStone);
                    if (wLeft > 0 || sLeft > 0)
                    {
                        attackerEconomy.RefundReserved(wLeft, sLeft);
                    }
                    State = AssaultState.FailedCanceled;
                    FloatingFeedback.SpawnText(
                        RallyPoint + Vector3.up * 2.4f,
                        "Attack Repelled! Watchtower Refunded",
                        Palette.AccentGold,
                        1.1f);
                    TargetTower.DestroyBuilding(true);
                    didLoseAndRefund = true;
                }
                return;
            }

            // Case 3: EnemyDemolishingOurs
            if (State == AssaultState.EnemyDemolishingOurs)
            {
                if (TargetTower == null || TargetTower.IsDestroyed)
                {
                    attackerEconomy.RefundReserved(
                        Mathf.Max(0, ReservedWood - TargetTower.DeliveredWood),
                        Mathf.Max(0, ReservedStone - TargetTower.DeliveredStone));
                    State = AssaultState.FailedCanceled;
                    didEnemyDemolishOurs = true;
                }
                else if (aliveDef == 0 && aliveAtk > 0)
                {
                    // Attacker rescued the site before demolition finished
                    TargetTower.ResumeBuildFromDemolition();
                    State = AssaultState.WonAwaitingBuild;
                }
            }
        }

        private void UnlockOurTowerBuild(out bool didEnemyTowerFall)
        {
            State = AssaultState.WonAwaitingBuild;
            TargetTower.BeginBuildFromAssault();
            FloatingFeedback.SpawnText(
                RallyPoint + Vector3.up * 2.5f,
                "Watchtower Defeated! Building Ours!",
                Palette.ValidMint,
                1.1f);
            didEnemyTowerFall = true;
        }
    }

    public sealed class MilitiaSiegeOperation
    {
        public readonly int SiegeId;
        public readonly Faction Attacker;
        public readonly Faction Defender;
        public readonly Vector2Int TargetZone;
        public readonly BuildingInstance TargetGarrison;
        public readonly List<SettlerUnit> Attackers = new List<SettlerUnit>();
        public readonly HashSet<SettlerUnit> PendingDeadAttackers = new HashSet<SettlerUnit>();
        public float ElapsedSeconds;
        public float MilitiaCounterTimer;
        public bool IsFinished;

        public MilitiaSiegeOperation(
            int siegeId,
            Faction attacker,
            Faction defender,
            Vector2Int targetZone,
            BuildingInstance targetGarrison)
        {
            SiegeId = siegeId;
            Attacker = attacker;
            Defender = defender;
            TargetZone = targetZone;
            TargetGarrison = targetGarrison;
        }

        public bool HasLivingAttackers()
        {
            for (int i = 0; i < Attackers.Count; i++)
            {
                if (Attackers[i] != null && Attackers[i].IsAlive)
                {
                    return true;
                }
            }
            return false;
        }

        public void MarkDeadAttackers()
        {
            for (int i = 0; i < Attackers.Count; i++)
            {
                SettlerUnit unit = Attackers[i];
                if (unit != null && !unit.IsAlive)
                {
                    PendingDeadAttackers.Add(unit);
                }
            }
        }
    }
}
