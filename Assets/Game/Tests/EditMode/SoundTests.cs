using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Incremental.Tests
{
    /// <summary>17th pass (30): the core of the audio engine only. Rendered length, no clipping, the per-second cap, the saved volumes.</summary>
    public class SoundTests
    {
        const string TablePath = "Assets/Game/Data/SoundTable.asset";

        [Test]
        public void EverySound_RendersToItsLength_WithoutClipping()
        {
            var t = AssetDatabase.LoadAssetAtPath<SoundTable>(TablePath);
            Assert.IsNotNull(t);
            foreach (var d in t.sounds)
            {
                var buf = Synth.Render(d, 48000);
                Assert.AreEqual(Synth.Length(d, 48000), buf.Length, d.id + " length");
                float peak = 0f;
                foreach (var s in buf) peak = Mathf.Max(peak, Mathf.Abs(s));
                Assert.LessOrEqual(peak, 1f, d.id + " clips");
                Assert.Greater(peak, 0.5f, d.id + " is silent");
                Assert.Less(Mathf.Abs(buf[buf.Length - 1]), 1e-3f, d.id + " ends with a click");
            }
        }

        [Test]
        public void Length_CoversNotesReleaseAndEcho()
        {
            var d = new SoundDef { durationSec = 0.2f, releaseSec = 0.3f, chordSemis = new[] { 0f, 4f, 7f }, arpStepSec = 0.1f };
            Assert.AreEqual(700f, Synth.Length(d, 1000), 1f);
            d.echoSec = 0.25f;
            d.echoMix = 0.5f;
            d.echoFeedback = 0f;
            Assert.AreEqual(950f, Synth.Length(d, 1000), 1f);
        }

        [Test]
        public void RateGate_DropsWhatComesTooSoon()
        {
            var g = new RateGate();
            Assert.IsTrue(g.TryPass(0.0, 4f));
            Assert.IsFalse(g.TryPass(0.2, 4f));
            Assert.IsTrue(g.TryPass(0.25, 4f));
            int passed = 0;
            for (int i = 0; i < 1000; i++) if (g.TryPass(1.0 + i * 0.001, 10f)) passed++;
            Assert.AreEqual(10, passed, "1,000 asks in a second at 10/s");
        }

        [Test]
        public void Volumes_RoundTripThroughSettingsJson()
        {
            string dir = Path.Combine(Path.GetTempPath(), "incremental_sound_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var store = new SaveStore(dir);
                Assert.AreEqual(1f, store.LoadSettings().sfxVolume, "defaults without a file");
                store.WriteSettings(new Settings { masterVolume = 0.7f, sfxVolume = 0.4f, bgmVolume = 0.2f, muted = true });
                var s = store.LoadSettings();
                Assert.AreEqual(0.7f, s.masterVolume, 1e-6f);
                Assert.AreEqual(0.4f, s.sfxVolume, 1e-6f);
                Assert.AreEqual(0.2f, s.bgmVolume, 1e-6f);
                Assert.IsTrue(s.muted);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ProjectSounds_PassValidation()
        {
            var r = DataValidator.ValidateSounds(AssetDatabase.LoadAssetAtPath<SoundTable>(TablePath));
            Assert.IsEmpty(r.Errors, string.Join("\n", r.Errors));
        }
    }
}
