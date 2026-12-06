using System;
using NUnit.Framework;
using SunnySettlers.Core;
using UnityEngine;

namespace SunnySettlers.Tests.EditMode
{
    public class EconomyAndConfigTests
    {
        [Test]
        public void FactionEconomy_ReserveConsumeRefund_MaintainsInvariants()
        {
            var econ = new FactionEconomy(Faction.Blue, 12, 6, 8);
            int notifications = 0;
            econ.OnChanged += _ => notifications++;

            Assert.IsTrue(econ.CanAfford(4, 3, 2));
            Assert.IsFalse(econ.CanAfford(13, 0, 0));

            Assert.IsTrue(econ.TryReserve(4, 3, 2));
            Assert.AreEqual(8, econ.Wood);
            Assert.AreEqual(3, econ.Stone);
            Assert.AreEqual(6, econ.Food);
            Assert.AreEqual(4, econ.ReservedWood);
            Assert.AreEqual(3, econ.ReservedStone);

            econ.ConsumeReserved(2, 1);
            Assert.AreEqual(2, econ.ReservedWood);
            Assert.AreEqual(2, econ.ReservedStone);

            econ.RefundReserved(2, 2);
            Assert.AreEqual(0, econ.ReservedWood);
            Assert.AreEqual(0, econ.ReservedStone);
            Assert.AreEqual(10, econ.Wood);
            Assert.AreEqual(5, econ.Stone);

            Assert.IsFalse(econ.TryConsumeImmediate(99, 0, 0));
            Assert.IsTrue(econ.TryConsumeImmediate(2, 1, 2));
            Assert.AreEqual(8, econ.Wood);
            Assert.AreEqual(4, econ.Stone);
            Assert.AreEqual(4, econ.Food);

            econ.AddResource(ResourceType.Wood, 5);
            Assert.AreEqual(13, econ.Wood);
            Assert.GreaterOrEqual(notifications, 5);
        }

        [Test]
        public void GameConfig_BuildingCaps_EnforcePathfinderMaxOneAndZoneScaling()
        {
            BuildingType[] allTypes = (BuildingType[])Enum.GetValues(typeof(BuildingType));
            for (int z = 1; z <= 10; z++)
            {
                for (int i = 0; i < allTypes.Length; i++)
                {
                    BuildingType t = allTypes[i];
                    int cap = GameConfig.GetMaxBuildingsAllowed(t, z);
                    if (t == BuildingType.PathfinderLodge || t == BuildingType.TownHall)
                    {
                        Assert.AreEqual(1, cap, $"{t} cap must stay 1 regardless of zones ({z})");
                    }
                    else
                    {
                        Assert.AreEqual(z, cap, $"{t} cap should match occupied zones ({z})");
                    }
                }
            }
        }

        [Test]
        public void GameConfig_ResourceBudget_AndMultipliers_AreValid()
        {
            GameConfig.MapResourceBudget budget = GameConfig.ComputeMapResourceBudget();
            Assert.AreEqual(GameConfig.TotalZones, budget.TotalZones);
            Assert.Greater(budget.HeartlandStone, 0);
            Assert.Greater(budget.TargetTotalTrees, budget.HeartlandTrees * 2);
            Assert.GreaterOrEqual(budget.NeutralRockyPairCount, 1);
            Assert.GreaterOrEqual(budget.FishShoalCount, 2);
            Assert.GreaterOrEqual(budget.FertileFieldPairs, 1);

            Assert.AreEqual(25, GameConfig.GetStorageCap(1));
            Assert.AreEqual(80, GameConfig.GetStorageCap(20));

            Assert.Greater(GameConfig.GetForestDensityMultiplier(10), GameConfig.GetForestDensityMultiplier(0));
            Assert.Greater(GameConfig.GetFarmTreeMultiplier(0), GameConfig.GetFarmTreeMultiplier(10));
            Assert.Greater(GameConfig.GetFishingBridgeMultiplier(false), GameConfig.GetFishingBridgeMultiplier(true));
            Assert.AreEqual(0, GameConfig.GetArmyFoodUpkeep(0));
            Assert.Greater(GameConfig.GetArmyFoodUpkeep(4), 0);
        }
    }
}
