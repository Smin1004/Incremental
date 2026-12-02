using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Incremental.Tests
{
    /// <summary>
    /// 31 (19th pass): the booth demo. Off it is the main game (no -demo, data untouched); on, the save is neither read
    /// nor written; the demo pace goes on copies only; 추천 구매 keeps the gate's price and skips gates and rules.
    /// </summary>
    public class DemoTests
    {
        static GameParams ProjectParams() => AssetDatabase.LoadAssetAtPath<GameParams>("Assets/Game/Data/GameParams.asset");
        static NodeTable ProjectNodes() => AssetDatabase.LoadAssetAtPath<NodeTable>("Assets/Game/Data/NodeTable.asset");
        static DemoProfile ProjectProfile() => AssetDatabase.LoadAssetAtPath<DemoProfile>("Assets/Game/Data/DemoProfile.asset");

        [Test]
        public void Demo_IsOffWithoutTheArgument()
        {
            // The test runner has no -demo; the editor switch must be off for a normal test run.
            Assert.IsFalse(EditorPrefs.GetBool(Demo.EditorPrefKey, false), "menu Incremental/Demo/Demo Mode In Editor is on");
            Assert.IsFalse(Demo.WantedOnCommandLine);
        }

        [Test]
        public void Profile_GoesOnCopies_AndLeavesTheAssetsAlone()
        {
            var p = ProjectParams();
            var t = ProjectNodes();
            var profile = ProjectProfile();
            Assert.IsNotNull(profile, "Assets/Game/Data/DemoProfile.asset");
            double run = p.runTimeSec;
            int ending = p.endingBodies;
            double[] mult = (double[])t.ringCostMult.Clone();
            var sale = t.Get("sale_r1");
            double saleCost = sale.baseCost;

            var pc = Object.Instantiate(p);
            var tc = Object.Instantiate(t);
            try
            {
                profile.Apply(pc, tc);
                Assert.AreEqual(profile.runTimeSec, pc.runTimeSec);
                Assert.AreEqual(1, pc.endingBodies);
                CollectionAssert.AreEqual(profile.ringCostMult, tc.ringCostMult);
                Assert.AreEqual(saleCost * profile.statCostMult, tc.Get("sale_r1").baseCost, 1e-9);
                Assert.AreEqual(t.Gate(2).baseCost, tc.Gate(2).baseCost, 1e-9, "gates keep their price; ringCostMult paces them");
            }
            finally
            {
                Object.DestroyImmediate(pc);
                Object.DestroyImmediate(tc);
            }
            Assert.AreEqual(run, p.runTimeSec, "GameParams asset untouched");
            Assert.AreEqual(ending, p.endingBodies);
            CollectionAssert.AreEqual(mult, t.ringCostMult, "NodeTable asset untouched");
            Assert.AreEqual(saleCost, t.Get("sale_r1").baseCost);
        }

        [Test]
        public void DisabledStore_NeitherReadsNorWrites()
        {
            string dir = Path.Combine(Path.GetTempPath(), "incremental_demo_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var real = new SaveStore(dir);
                real.Write(new SaveData { meta = new MetaState { runCount = 7 } });
                real.WriteSettings(new Settings { sfxVolume = 0.3f });
                byte[] save = File.ReadAllBytes(real.SavePath);
                byte[] settings = File.ReadAllBytes(real.SettingsPath);

                var demo = new SaveStore(dir) { Disabled = true };
                Assert.IsFalse(demo.HasSave);
                Assert.IsNull(demo.Load(out var status));
                Assert.AreEqual(LoadStatus.NoSave, status);
                Assert.AreEqual(1f, demo.LoadSettings().sfxVolume, "defaults, not the developer's settings");
                demo.Write(new SaveData { meta = new MetaState { runCount = 1 } });
                demo.WriteSettings(new Settings { sfxVolume = 1f });
                demo.DeleteSave();

                CollectionAssert.AreEqual(save, File.ReadAllBytes(real.SavePath), "save.json untouched");
                CollectionAssert.AreEqual(settings, File.ReadAllBytes(real.SettingsPath), "settings.json untouched");
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void RecommendedBuy_SkipsGatesAndRules_AndKeepsTheGateMoney()
        {
            var t = ProjectNodes();
            var m = new MetaState();
            var scratch = new List<NodeDef>();
            Shop.RecomputeUnlockedMaxTier(t, m);
            m.currency = 1e12;
            // Everything affordable: never a gate or a rule.
            for (int i = 0; i < 400; i++)
            {
                var n = Shop.RecommendedNext(t, m, scratch, true);
                if (n == null) break;
                Assert.IsFalse(n.IsGate, n.id);
                Assert.IsFalse(n.IsRule, n.id);
                Shop.Buy(t, m, n.id);
            }
            // The gate is affordable: what is left after its price is all 추천 구매 may spend.
            var m2 = new MetaState();
            Shop.RecomputeUnlockedMaxTier(t, m2);
            var gate = Shop.NextGate(t, m2);
            m2.currency = Shop.Cost(t, m2, gate);
            Assert.IsNull(Shop.RecommendedNext(t, m2, scratch, true), "the gate's price is kept back");
        }
    }
}
