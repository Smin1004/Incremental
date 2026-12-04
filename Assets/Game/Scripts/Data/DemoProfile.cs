using System;
using UnityEngine;

namespace Incremental
{
    /// <summary>
    /// 31 §3 (19th pass): the GGC booth demo, about 8 minutes from the title to the ending. Every number of the demo is
    /// here; the main game's assets are never changed. With the demo on (-demo, or a build made with DEMO_BUILD) GameRoot
    /// copies GameParams and the node table at start and lays these values over the copies, and the save is neither read
    /// nor written. Off, the game is exactly the main game.
    /// </summary>
    [CreateAssetMenu(menuName = "Incremental/Demo Profile", fileName = "DemoProfile")]
    public sealed class DemoProfile : ScriptableObject
    {
        [Header("Pace (31 §3)")]
        [Tooltip("Per-ring cost multiplier (index = ring, 0 unused), in place of NodeTable.ringCostMult. Tuned by bot runs " +
                 "from 체험 시작 to the ending: about 5 minutes for the bot, so about 8 for a person (x1.5 to 1.65 in the " +
                 "developer's two plays of 12/3), one run a ring (Reports/Demo19.md, 20차).")]
        public double[] ringCostMult = { 1, 0.5, 0.45, 0.4, 0.4, 0.1, 0.5, 0.4, 1, 0.8, 0.5, 1 };
        [Tooltip("Every node but the gates costs this much of its main game price (on top of ringCostMult): the guest " +
                 "grows fast, and the gates alone set the pace. Without it the income sits flat for many runs in rings 4-7.")]
        public double statCostMult = 0.1;
        [Tooltip("Run time before the time nodes (main game 30 s).")]
        public double runTimeSec = 25;
        [Tooltip("The run time nodes give this share of what they give in the main game (so ring 10 runs about 35 s).")]
        public double runTimeNodeMult = 0.12;
        [Tooltip("GameParams.endingBodies in the demo: 1 = the first blue giant starts the ending.")]
        public int endingBodies = 1;
        [Tooltip("20th pass D: what the sales pay, by ring (index = the highest open ring, 0 unused; rings past the end x1). The " +
                 "first run has to buy several nodes and the gate.")]
        public double[] incomeMult = { 1, 4, 3, 3, 2, 1.5 };

        [Header("Abilities (20th pass B)")]
        [Tooltip("Per ability: firstSec = its first trigger of every run comes at this second, held or not (0 = only by charging); " +
                 "cooldownSec = its cooldown in the demo (0 = the main game's). A demo run is 25 to 45 s and the charge starts " +
                 "over every run, so the black hole's 60 s of holding could never fill.")]
        public DemoAbility[] abilities =
        {
            new DemoAbility { id = "crystal", firstSec = 5 },
            new DemoAbility { id = "implode", firstSec = 6 },
            new DemoAbility { id = "blackhole", firstSec = 8, cooldownSec = 20 },
        };
        [Tooltip("The gate of the last ring (gate_t11) cannot be bought before a black hole has opened in this play.")]
        public bool lastGateNeedsBlackHole = true;

        [Header("Booth (31 §5)")]
        [Tooltip("Volumes the demo starts with (the developer's settings.json is not read). The booth is loud.")]
        public float masterVolume = 1f;
        public float sfxVolume = 1f;
        public float bgmVolume = 0.8f;
        [Tooltip("The demo writes its run and progress logs here, under the data folder, never next to the main save.")]
        public string dataSubdir = "demo";

        [Header("Tree (31 §4)")]
        [Tooltip("추천 구매 also buys the ability and dust kind unlocks (not rules, not gates): without them a guest who only " +
                 "presses the button never sees the abilities, which are what the demo is for.")]
        public bool recommendBuysUnlocks = true;
        [Tooltip("The next gate, once it can be bought: how much bigger it breathes than other nodes (x pulseScale), and " +
                 "the gap of its 다음 단계 label above it.")]
        public float gatePulseMult = 3f;
        public float gateLabelGapPx = 26f;
        public Color gateLabelColor = new Color(1f, 0.92f, 0.6f, 1f);
        [Tooltip("The 추천 구매 button at the bottom of the tree, canvas units.")]
        public Vector2 recommendButtonSize = new Vector2(360f, 64f);
        [Tooltip("20th pass C: Space and 다음 런 do nothing for this long after the tree opens, so a double press on the result " +
                 "screen does not skip the tree.")]
        public float treeInputLockSec = 0.7f;
        [Tooltip("Nothing but the gate left to buy: the other nodes are drawn at this share, and the button that is the next step " +
                 "swells by this share of its size.")]
        public float othersDim = 0.35f;
        public float buttonPulse = 0.08f;

        [Header("Screens")]
        [Tooltip("The finish screen after the ending: the time's font size and the line under it.")]
        public float finishTimeSize = 120f;
        public float finishLineSize = 34f;
        public Color finishVeil = new Color(0f, 0f, 0.02f, 0.85f);
        [Tooltip("31 §2-2: the first-run guide, big in the middle of the screen until the first body: its size, color and " +
                 "how far above the center it sits.")]
        public float guideSize = 64f;
        public Color guideColor = new Color(0.95f, 0.97f, 1f, 0.9f);
        public float guideOffsetPx = 220f;
        [Tooltip("The small 시연 버전 mark in a title corner.")]
        public float badgeSize = 22f;

        /// <summary>Lays the demo pace over copies of the main game's data (GameRoot does the copying).</summary>
        public void Apply(GameParams p, NodeTable t)
        {
            if (p != null)
            {
                p.runTimeSec = runTimeSec;
                p.endingBodies = Math.Max(1, endingBodies);
            }
            if (t != null)
            {
                if (ringCostMult != null && ringCostMult.Length > 0) t.ringCostMult = (double[])ringCostMult.Clone();
                foreach (var n in t.nodes)
                {
                    if (n == null) continue;
                    if (n.statId == StatIds.RunTime) n.effectPerLevel *= runTimeNodeMult;
                    if (!n.IsGate) n.baseCost *= statCostMult;
                }
            }
        }

        DemoAbility AbilityOf(string id)
        {
            if (abilities != null)
                foreach (var a in abilities)
                    if (a != null && a.id == id) return a;
            return null;
        }

        /// <summary>Seconds into a run at which the ability's first trigger is due; 0 = it only charges.</summary>
        public double FirstTriggerSec(string id) => AbilityOf(id)?.firstSec ?? 0;

        /// <summary>The demo cooldowns over a copy of the ability table.</summary>
        public void Apply(AbilityTable table)
        {
            if (table == null) return;
            foreach (var row in table.Rows)
            {
                var a = row != null ? AbilityOf(row.id) : null;
                if (a != null && a.cooldownSec > 0) row.cooldownSec = a.cooldownSec;
            }
        }

        /// <summary>What sales pay with rings up to <paramref name="ring"/> open.</summary>
        public double IncomeMult(int ring) => incomeMult != null && ring >= 1 && ring < incomeMult.Length ? incomeMult[ring] : 1.0;

        /// <summary>The settings a demo starts with: no pause on focus loss, no hold toggle, the booth volumes.</summary>
        public Settings MakeSettings() => new Settings
        {
            pauseOnFocusLoss = false,
            holdToggle = false,
            masterVolume = masterVolume,
            sfxVolume = sfxVolume,
            bgmVolume = bgmVolume,
        };
    }

    /// <summary>One ability in the booth demo (DemoProfile.abilities).</summary>
    [Serializable]
    public sealed class DemoAbility
    {
        public string id;
        public double firstSec;
        public double cooldownSec;
    }

    /// <summary>Whether this process plays the booth demo (31): <c>-demo</c> on the command line, or a DEMO_BUILD build.</summary>
    public static class Demo
    {
        /// <summary>Set by GameRoot at start when the demo is wanted and a DemoProfile is there.</summary>
        public static bool Active { get; set; }

        /// <summary>EditorPrefs key of the editor's demo switch (menu Incremental/Demo Mode In Editor).</summary>
        public const string EditorPrefKey = "Incremental.DemoInEditor";

        public static bool WantedOnCommandLine
        {
            get
            {
#if DEMO_BUILD
                return true;
#else
#if UNITY_EDITOR
                // The editor has no command line of its own: menu Incremental/Demo Mode In Editor sets this.
                if (UnityEditor.EditorPrefs.GetBool(EditorPrefKey, false)) return true;
#endif
                foreach (var a in Environment.GetCommandLineArgs())
                    if (string.Equals(a, "-demo", StringComparison.OrdinalIgnoreCase)) return true;
                return false;
#endif
            }
        }
    }
}
