using System.Collections;
using UnityEngine;

namespace Incremental
{
    /// <summary>
    /// A scripted play-through for the capstone demo video (about 3 minutes, no captions). It drives the game with the
    /// autoplay bot and the ring start states, so nobody has to touch the mouse while the editor Recorder captures it:
    /// title → ring 1 run → result → skill tree purchases → ring 4 run → ring 7 run → result → the ring 11 rush with
    /// every ability at full level (the longest segment, the climax) → a blue giant starts the ending → supernova
    /// sequence → a little endless play.
    /// Added at runtime by the editor menu Incremental/Demo (see DemoReelRecorder); it overwrites the save, so the
    /// developer's save is copied away before a recording and put back after. Logs every step as [DemoReel].
    /// </summary>
    public sealed class DemoReel : MonoBehaviour
    {
        [Header("Segment lengths (game seconds = video seconds)")]
        public float titleSec = 6f;
        public float ring1RunSec = 14f;
        public float resultSec = 5f;
        public float treeSec = 8f;
        [Tooltip("Seconds between two purchases on the tree segment, so each one is seen.")]
        public float treeBuyEverySec = 0.55f;
        [Tooltip("Currency given on the tree segment so a handful of ring 1 purchases can be shown.")]
        public double treeCurrency = 20000;
        public float ring4RunSec = 14f;
        public float ring7RunSec = 16f;
        [Tooltip("The ring where the black hole first opens: the build-up before the rush.")]
        public float ring10RunSec = 18f;
        [Tooltip("The ring 11 rush: every ability at full level. The climax of the video.")]
        public float rushSec = 62f;
        [Tooltip("Longest wait for the next blue giant once the ending has been armed.")]
        public float endingArmMaxSec = 15f;
        [Tooltip("Seconds of the supernova sequence shown; cut just before the credits (GameParams.supernovaRemnantEndSec), whose text is still a placeholder.")]
        public float endingSeqSec = 11.6f;
        public float endlessSec = 12f;
        [Tooltip("Multiplies every segment length (0.25 for a quick preview recording).")]
        public float lengthScale = 1f;

        [Header("Rings")]
        public int midRingA = 4;
        public int midRingB = 7;
        public int buildUpRing = 10;
        public int rushRing = 11;

        [System.Serializable]
        public struct AbilityCue
        {
            public int ring;
            [Tooltip("Seconds after the run starts (scaled by lengthScale).")]
            public float atSec;
            [Tooltip("AbilityTable id: crystal, implode, satellite, meteor, blackhole.")]
            public string ability;
        }

        [Header("Ability cues: the charge is filled at these moments so each trigger is on screen")]
        public AbilityCue[] cues =
        {
            new AbilityCue { ring = 4, atSec = 6f, ability = "implode" },
            new AbilityCue { ring = 7, atSec = 4f, ability = "implode" },
            new AbilityCue { ring = 7, atSec = 10f, ability = "crystal" },
            new AbilityCue { ring = 10, atSec = 3f, ability = "blackhole" },
            new AbilityCue { ring = 10, atSec = 12f, ability = "meteor" },
            new AbilityCue { ring = 11, atSec = 4f, ability = "implode" },
            new AbilityCue { ring = 11, atSec = 12f, ability = "meteor" },
            new AbilityCue { ring = 11, atSec = 22f, ability = "blackhole" },
            new AbilityCue { ring = 11, atSec = 34f, ability = "implode" },
            new AbilityCue { ring = 11, atSec = 42f, ability = "meteor" },
            new AbilityCue { ring = 11, atSec = 50f, ability = "blackhole" },
        };

        GameRoot root;
        Coroutine cueRoutine;

        /// <summary>True once the reel has played to the end (the editor recorder stops then).</summary>
        public static bool Finished { get; private set; }
        public static bool Running { get; private set; }

        public void Begin(GameRoot gameRoot)
        {
            root = gameRoot;
            Finished = false;
            Running = true;
            StartCoroutine(Play());
        }

        static void Log(string s) => Debug.Log("[DemoReel] " + s);

        WaitForSeconds Wait(float sec) => new WaitForSeconds(Mathf.Max(0.05f, sec * lengthScale));

        IEnumerator Play()
        {
            yield return null;
            Prepare();

            // 1. Title.
            if (root.Title != null && !root.Title.IsOpen) root.Title.Show(true);
            Log("title");
            yield return Wait(titleSec);

            // 2. Ring 1: the first run, then its result and a few purchases on the tree.
            yield return RunRing(1, ring1RunSec);
            Log("result (ring 1)");
            yield return Wait(resultSec);
            yield return TreeSegment();

            // 3. Two middle rings back to back: the gravity ring grows, the first abilities come in.
            yield return RunRing(midRingA, ring4RunSec, fromTree: true);
            yield return RunRing(midRingB, ring7RunSec);
            Log("result (ring " + midRingB + ")");
            yield return Wait(resultSec);
            yield return RunRing(buildUpRing, ring10RunSec);

            // 4. The rush: ring 11, every ability at full level, the longest segment.
            yield return StartRing(rushRing, fromTree: false);
            Log("rush: ring " + rushRing + " for " + rushSec * lengthScale + "s");
            yield return Wait(rushSec);

            // 5. Arm the ending: the next blue giant made is the last one needed.
            ArmEnding();
            float waited = 0f;
            while (!root.EndingActive && waited < endingArmMaxSec * lengthScale && root.Phase == GamePhase.Run)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Log(root.EndingActive ? "ending started after " + waited.ToString("F1") + "s" : "no blue giant in time; ending skipped");
            if (root.EndingActive)
            {
                // The bot would skip the sequence; let it play.
                root.Bot.SetEnabled(false);
                while (!root.Ending.IsPlaying) yield return null;
                // The sequence runs on its own clock (Ending.Age); stop before the credits come in.
                float cut = Mathf.Min(endingSeqSec, (float)root.gameParams.supernovaRemnantEndSec - 0.2f);
                while (root.Ending.Age < cut * Mathf.Min(1f, lengthScale * 4f)) yield return null;
                Log("supernova sequence shown for " + root.Ending.Age.ToString("F1") + "s");
                // 6. Endless: a short run after the ending.
                root.Bot.stopAfterRuns = 1;
                root.Transition.Play(() =>
                {
                    root.Ending.Stop();
                    root.Tree.Hide();
                    root.Result.Hide();
                    root.Bot.SetEnabled(true);
                });
                Log("endless run");
                yield return Wait(endlessSec);
            }

            Log("done");
            Running = false;
            Finished = true;
        }

        void Prepare()
        {
            root.Settings.pauseOnFocusLoss = false;
            root.EffectIntensity = 1f;
            Time.timeScale = 1f;
            if (root.Abilities != null) root.Abilities.SetForced(0);
            var bot = root.Bot;
            bot.writeRingSnapshots = false;
            bot.stopAfterEndlessRuns = 0;
            bot.stopAfterRuns = 1;
            bot.chaseCrystals = true;
            bot.humanize = true;
            // Before the ending: no blue giants yet, so nothing on screen looks like the endless state.
            var m = root.Meta;
            // A fresh-looking save: run numbers from 1, no earlier run to compare the first result with.
            m.runCount = 0;
            m.lastRunIncome = 0;
            m.bestRunIncome = 0;
            m.endingRun = 0;
            m.endingSeen = false;
            int top = root.celestialTable.MaxTier - 1;
            if (m.totalPlanets != null && top >= 0 && top < m.totalPlanets.Length) m.totalPlanets[top] = 0;
            Log("prepared: bot on rails, effects 1.0, ending reset");
        }

        /// <summary>Ring start state, then the bot starts a run through the screen transition.</summary>
        IEnumerator StartRing(int ring, bool fromTree)
        {
            while (root.Phase == GamePhase.Run) yield return null;
            root.Tools.ApplyRingStartState(ring);
            // A cued ability that opens in this very ring is bought (level 1), as a player would right away.
            foreach (var c in cues)
            {
                if (c.ring != ring || string.IsNullOrEmpty(c.ability)) continue;
                string node = "ability_" + c.ability;
                if (root.Meta.GetLevel(node) == 0 && root.nodeTable.Get(node) != null) root.Meta.SetLevel(node, 1);
            }
            root.Meta.currency = 0;
            root.Bot.stopAfterRuns = 1;
            bool started = false;
            root.Transition.Play(() =>
            {
                if (fromTree) root.Tree.Hide();
                root.Result.Hide();
                root.Bot.SetEnabled(false);
                root.Bot.SetEnabled(true);
                started = true;
            });
            while (!started || root.Phase != GamePhase.Run) yield return null;
            Log("ring " + ring + " run started");
            if (cueRoutine != null) StopCoroutine(cueRoutine);
            cueRoutine = StartCoroutine(PlayCues(ring, root.Meta.runCount));
        }

        IEnumerator RunRing(int ring, float sec, bool fromTree = false)
        {
            yield return StartRing(ring, fromTree);
            yield return Wait(sec);
            // Time is up the ordinary way (no debug toast on screen).
            if (root.Phase == GamePhase.Run && root.Run != null && !root.EndingActive) root.Run.timeLeft = 0.01;
            while (root.Phase == GamePhase.Run) yield return null;
            Log("ring " + ring + " run ended");
        }

        IEnumerator TreeSegment()
        {
            root.Transition.Play(() =>
            {
                root.Result.Hide();
                root.Tree.Show();
            });
            yield return Wait(1f);
            // Enough currency for a handful of purchases, bought one at a time so each shows.
            root.DebugBoostCurrency(1.0, treeCurrency);
            var scratch = new System.Collections.Generic.List<NodeDef>();
            float left = treeSec * lengthScale - 1f;
            int bought = 0;
            while (left > 0f)
            {
                var n = AutoplayBot.ChooseNext(root.nodeTable, root.Meta, GateSaving.Off, scratch);
                if (n != null && root.TryBuy(n.id)) bought++;
                float step = Mathf.Min(left, treeBuyEverySec);
                yield return new WaitForSeconds(step);
                left -= step;
            }
            Log("tree: bought " + bought);
        }

        /// <summary>Fills the charge of each cued ability of this ring at its moment, while the same run lasts.</summary>
        IEnumerator PlayCues(int ring, int run)
        {
            var list = new System.Collections.Generic.List<AbilityCue>();
            foreach (var c in cues) if (c.ring == ring && !string.IsNullOrEmpty(c.ability)) list.Add(c);
            list.Sort((a, b) => a.atSec.CompareTo(b.atSec));
            float t = 0f;
            foreach (var c in list)
            {
                float at = c.atSec * lengthScale;
                while (t < at)
                {
                    if (root.Phase != GamePhase.Run || root.Meta.runCount != run || root.EndingActive) yield break;
                    t += Time.deltaTime;
                    yield return null;
                }
                var a = root.Abilities != null ? root.Abilities.Get(c.ability) : null;
                if (a == null || !a.Level.unlocked)
                {
                    Log("cue skipped (not unlocked): " + c.ability);
                    continue;
                }
                a.FillCharge();
                Log("cue: " + c.ability + " at " + t.ToString("F1") + "s (ring " + ring + ")");
            }
        }

        /// <summary>Sets the blue giants made so far to one short of GameParams.endingBodies.</summary>
        void ArmEnding()
        {
            var m = root.Meta;
            int top = root.celestialTable.MaxTier - 1;
            int needed = Mathf.Max(1, root.gameParams.endingBodies);
            int inRun = root.Run != null && root.Run.planetCounts != null && top < root.Run.planetCounts.Length ? root.Run.planetCounts[top] : 0;
            if (top < 0) return;
            if (m.totalPlanets == null || m.totalPlanets.Length <= top)
            {
                var grown = new int[top + 1];
                if (m.totalPlanets != null) System.Array.Copy(m.totalPlanets, grown, m.totalPlanets.Length);
                m.totalPlanets = grown;
            }
            m.totalPlanets[top] = Mathf.Max(0, needed - 1 - inRun);
            Log("ending armed: " + (needed - 1) + " of " + needed + " blue giants");
        }
    }
}
