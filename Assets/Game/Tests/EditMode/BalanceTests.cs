using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Incremental.Tests
{
    /// <summary>
    /// 16th pass, the balance pass (28 §7): the spawn multiplier stacking flag (W4), the stat lines at 4 levels a node
    /// (28 §7.3-6) and the v6 → v7 save step that goes with it; then 3 levels and v7 → v8 (developer play 11/5).
    /// </summary>
    public class BalanceTests
    {
        const double Eps = 1e-9;

        static NodeTable ProjectNodes() => AssetDatabase.LoadAssetAtPath<NodeTable>("Assets/Game/Data/NodeTable.asset");

        [Test]
        public void SpawnStacking_AddSumsTheExtraParts_MultiplyMultiplies()
        {
            // 29 §10.8: refill 5.81, S4 2, D5 3 at ring 11.
            double add = Stats.StackSpawn(SpawnMultStacking.Add, Stats.StackSpawn(SpawnMultStacking.Add, 5.81, 2), 3);
            double mul = Stats.StackSpawn(SpawnMultStacking.Multiply, Stats.StackSpawn(SpawnMultStacking.Multiply, 5.81, 2), 3);
            Assert.AreEqual(1 + 4.81 + 1 + 2, add, 1e-6);
            Assert.AreEqual(5.81 * 2 * 3, mul, 1e-6);
            Assert.AreEqual(4, Stats.StackSpawn(SpawnMultStacking.Add, 1, 4), Eps, "x1 adds nothing");
        }

        [Test]
        public void TreeLevels_StayAtMost400()
        {
            int sum = 0;
            foreach (var n in ProjectNodes().nodes)
                if (n != null && n.enabled && n.maxLevel > 0) sum += n.maxLevel;
            Assert.LessOrEqual(sum, 400, "the stat lines went from 5 to 4 (28 §7.3-6), then to 3 levels a node");
        }

        [Test]
        public void EveryRescaledNode_HasThreeLevels()
        {
            int seen = 0;
            foreach (var n in ProjectNodes().nodes)
            {
                if (n == null || !SaveMigration.RescaledInV7(n.id)) continue;
                Assert.AreEqual(3, n.maxLevel, n.id);
                seen++;
            }
            Assert.Greater(seen, 70, "the v7 prefixes still name the stat lines");
        }

        [Test]
        public void V6Save_LevelsRescaledToFourOfFive_ThenThreeOfFour()
        {
            var levels = new List<UpgradeLevel>
            {
                new UpgradeLevel { id = "sale_r3", level = 5 },
                new UpgradeLevel { id = "pull_r2", level = 3 },
                new UpgradeLevel { id = "time_side_r4", level = 1 },
                new UpgradeLevel { id = "sale_r11", level = 7 },
                new UpgradeLevel { id = "mass_r5", level = 3 },
                new UpgradeLevel { id = "gate_t2", level = 1 },
            };
            var d = new SaveData { version = 6, meta = new MetaState { upgradeLevels = levels, unlockedMaxTier = 3 } };
            d = SaveMigration.Migrate(d);
            Assert.AreEqual(SaveMigration.CurrentVersion, d.version);
            Assert.AreEqual(3, d.meta.GetLevel("sale_r3"), "full stays full");
            Assert.AreEqual(2, d.meta.GetLevel("pull_r2"), "3 of 5 -> 2 of 4 -> 2 of 3");
            Assert.AreEqual(1, d.meta.GetLevel("time_side_r4"));
            Assert.AreEqual(7, d.meta.GetLevel("sale_r11"), "endless nodes keep their levels");
            Assert.AreEqual(3, d.meta.GetLevel("mass_r5"), "3-level nodes are untouched");
            Assert.AreEqual(1, d.meta.GetLevel("gate_t2"));
        }

        [Test]
        public void V7Save_LevelsRescaledToThreeOfFour()
        {
            var levels = new List<UpgradeLevel>
            {
                new UpgradeLevel { id = "sale_r3", level = 4 },
                new UpgradeLevel { id = "pull_r2", level = 2 },
                new UpgradeLevel { id = "chance_medium_r4", level = 1 },
                new UpgradeLevel { id = "sale_r11", level = 7 },
                new UpgradeLevel { id = "mass_r5", level = 3 },
            };
            var d = new SaveData { version = 7, meta = new MetaState { upgradeLevels = levels, unlockedMaxTier = 4 } };
            d = SaveMigration.Migrate(d);
            Assert.AreEqual(8, d.version);
            Assert.AreEqual(3, d.meta.GetLevel("sale_r3"), "full stays full");
            Assert.AreEqual(2, d.meta.GetLevel("pull_r2"), "2 of 4 -> 2 of 3 (1.5 rounds up)");
            Assert.AreEqual(1, d.meta.GetLevel("chance_medium_r4"));
            Assert.AreEqual(7, d.meta.GetLevel("sale_r11"), "endless nodes keep their levels");
            Assert.AreEqual(3, d.meta.GetLevel("mass_r5"), "3-level nodes are untouched");
        }
    }
}
