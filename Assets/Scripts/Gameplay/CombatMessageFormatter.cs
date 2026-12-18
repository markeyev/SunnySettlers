using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Gameplay
{
    public enum CombatNoticeKind : byte
    {
        BorderAttackStarted = 0,
        MilitiaSiegeStarted = 1,
        MilitiaDefeated = 2,
        MilitiaRepelled = 3,
        EnemyTowerDestroyed = 4,
        AssaultSoldiersFellDemolishing = 5,
        AttackRepelledRefunded = 6,
        UnfinishedTowerDestroyed = 7,
        DefenderRebuildingTower = 8,
        KingdomEliminated = 9
    }

    public struct CombatNotice
    {
        public CombatNoticeKind Kind;
        public Faction Attacker;
        public Faction Defender;
        public Vector2Int Zone;
        public int Count;
        public int Wood;
        public int Stone;
    }

    /// <summary>
    /// Formats perspective-accurate multi-faction combat alerts across 1v1, 2v2, and 3P/4P FFA
    /// so third-party or ally fights never falsely claim the local player is under attack.
    /// </summary>
    public static class CombatMessageFormatter
    {
        public static bool TryFormat(
            CombatNotice notice,
            Faction viewer,
            bool viewerIsAllyOfAttacker,
            bool viewerIsAllyOfDefender,
            bool zoneExploredForViewer,
            out string message,
            out bool isAlert)
        {
            message = null;
            isAlert = false;

            string atkName = FactionUtility.GetDisplayName(notice.Attacker);
            string defName = FactionUtility.GetDisplayName(notice.Defender);

            bool isViewerAttacker = notice.Attacker != Faction.None && notice.Attacker == viewer;
            bool isViewerDefender = notice.Defender != Faction.None && notice.Defender == viewer;
            bool isAllyDefender = !isViewerDefender && notice.Defender != Faction.None && viewerIsAllyOfDefender;
            bool isAllyAttacker = !isViewerAttacker && notice.Attacker != Faction.None && viewerIsAllyOfAttacker;

            switch (notice.Kind)
            {
                case CombatNoticeKind.BorderAttackStarted:
                    if (isViewerAttacker)
                    {
                        message = $"Army marching to attack {defName}! ({notice.Count} Soldiers)";
                        return true;
                    }
                    if (isViewerDefender)
                    {
                        message = $"ALERT: {atkName} army ({notice.Count} Soldiers) is attacking your border!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"ALERT: {atkName} army ({notice.Count} Soldiers) is attacking your ally {defName}'s border!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"Ally {atkName} ({notice.Count} Soldiers) is attacking {defName}'s border!";
                        return true;
                    }
                    if (zoneExploredForViewer)
                    {
                        message = $"{atkName} army is attacking {defName}'s border!";
                        return true;
                    }
                    return false;

                case CombatNoticeKind.MilitiaSiegeStarted:
                    if (isViewerAttacker)
                    {
                        message = $"Soldiers marching to defeat {defName}'s Militia! ({notice.Count} Soldiers)";
                        return true;
                    }
                    if (isViewerDefender)
                    {
                        message = $"ALERT: {atkName} army ({notice.Count} Soldiers) is attacking your Militia Bellhouse!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"ALERT: {atkName} army ({notice.Count} Soldiers) is attacking your ally {defName}'s Militia Bellhouse!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"Ally {atkName} ({notice.Count} Soldiers) is attacking {defName}'s Militia Bellhouse!";
                        return true;
                    }
                    if (zoneExploredForViewer)
                    {
                        message = $"{atkName} army is attacking {defName}'s Militia Bellhouse!";
                        return true;
                    }
                    return false;

                case CombatNoticeKind.MilitiaDefeated:
                    if (isViewerAttacker)
                    {
                        message = $"{defName}'s Militia defeated! Ready for [7] Watchtower!";
                        return true;
                    }
                    if (isViewerDefender)
                    {
                        message = "ALERT: Your Militia Bellhouse fell! (60s rebuild cooldown)";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"ALERT: Ally {defName}'s Militia Bellhouse fell!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"Ally {atkName} defeated {defName}'s Militia!";
                        return true;
                    }
                    if (zoneExploredForViewer)
                    {
                        message = $"{atkName} defeated {defName}'s Militia!";
                        return true;
                    }
                    return false;

                case CombatNoticeKind.MilitiaRepelled:
                    if (isViewerDefender)
                    {
                        message = $"Your Militia repelled {atkName}'s attack!";
                        return true;
                    }
                    if (isViewerAttacker)
                    {
                        message = $"{defName}'s Militia repelled our attack!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"Ally {defName}'s Militia repelled {atkName}'s attack!";
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"{defName}'s Militia repelled ally {atkName}'s attack!";
                        isAlert = true;
                        return true;
                    }
                    if (zoneExploredForViewer)
                    {
                        message = $"{defName}'s Militia repelled {atkName}'s attack!";
                        return true;
                    }
                    return false;

                case CombatNoticeKind.EnemyTowerDestroyed:
                    if (isViewerAttacker)
                    {
                        string stoneMsg = notice.Stone > 0 ? $" (+{notice.Stone} Stone salvaged!)" : "";
                        message = $"{defName}'s Watchtower destroyed{stoneMsg} Builders are raising ours!";
                        return true;
                    }
                    if (isViewerDefender)
                    {
                        message = $"ALERT: {atkName} destroyed your Watchtower!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"ALERT: {atkName} destroyed your ally {defName}'s Watchtower!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"Ally {atkName} destroyed {defName}'s Watchtower!";
                        return true;
                    }
                    if (zoneExploredForViewer)
                    {
                        message = $"{atkName} destroyed {defName}'s Watchtower!";
                        return true;
                    }
                    return false;

                case CombatNoticeKind.AssaultSoldiersFellDemolishing:
                    if (isViewerAttacker)
                    {
                        message = $"Our soldiers fell! {defName} is tearing down our Watchtower!";
                        isAlert = true;
                        return true;
                    }
                    if (isViewerDefender)
                    {
                        message = $"Defenders victorious! Tearing down {atkName}'s Watchtower!";
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"Ally {defName} is tearing down {atkName}'s Watchtower!";
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"Ally {atkName}'s soldiers fell — {defName} is tearing down their Watchtower!";
                        isAlert = true;
                        return true;
                    }
                    return false;

                case CombatNoticeKind.AttackRepelledRefunded:
                    if (isViewerAttacker)
                    {
                        string refundStr = GameConfig.FormatBuildCostShort(notice.Wood, notice.Stone);
                        message = string.IsNullOrEmpty(refundStr)
                            ? $"Attack on {defName} repelled!"
                            : $"Attack on {defName} repelled! Watchtower refunded — {refundStr} returned.";
                        isAlert = true;
                        return true;
                    }
                    if (isViewerDefender)
                    {
                        message = $"Defended your territory! {atkName}'s attack repelled!";
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"Ally {defName} repelled {atkName}'s attack!";
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"Ally {atkName}'s attack on {defName} was repelled!";
                        isAlert = true;
                        return true;
                    }
                    if (zoneExploredForViewer)
                    {
                        message = $"{defName} repelled {atkName}'s attack!";
                        return true;
                    }
                    return false;

                case CombatNoticeKind.UnfinishedTowerDestroyed:
                    if (isViewerAttacker)
                    {
                        message = $"{defName} destroyed our unfinished Watchtower!";
                        isAlert = true;
                        return true;
                    }
                    if (isViewerDefender)
                    {
                        message = $"Destroyed {atkName}'s unfinished Watchtower!";
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"Ally {defName} destroyed {atkName}'s unfinished Watchtower!";
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"{defName} destroyed ally {atkName}'s unfinished Watchtower!";
                        isAlert = true;
                        return true;
                    }
                    return false;

                case CombatNoticeKind.DefenderRebuildingTower:
                    if (isViewerDefender)
                    {
                        message = "Rebuilding your Watchtower!";
                        return true;
                    }
                    if (isViewerAttacker)
                    {
                        message = $"ALERT: {defName} is rebuilding their Watchtower!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"Ally {defName} is rebuilding their Watchtower!";
                        return true;
                    }
                    if (isAllyAttacker)
                    {
                        message = $"{defName} is rebuilding their Watchtower!";
                        return true;
                    }
                    if (zoneExploredForViewer)
                    {
                        message = $"{defName} is rebuilding their Watchtower!";
                        return true;
                    }
                    return false;

                case CombatNoticeKind.KingdomEliminated:
                    if (isViewerDefender)
                    {
                        message = "Your Kingdom has fallen!";
                        isAlert = true;
                        return true;
                    }
                    if (isAllyDefender)
                    {
                        message = $"ALERT: Ally {defName} Kingdom eliminated!";
                        isAlert = true;
                        return true;
                    }
                    message = $"{defName} Kingdom eliminated!";
                    return true;

                default:
                    return false;
            }
        }
    }
}
