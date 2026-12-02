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
                 "from 체험 시작 to the ending: about 6 minutes for the bot, so about 8 for a person (x1.37, 28 §7.1). Rings " +
                 "1-2 two runs, then about one a ring; the income jumps several hundred times around ring 4-5, so one of " +
                 "rings 4-6 is usually passed in the same break (Reports/Demo19.md).")]
        public double[] ringCostMult = { 1, 0.5, 0.45, 0.08, 0.05, 0.15, 0.008, 0.8, 2.5, 10, 12, 1 };
        [Tooltip("Every node but the gates costs this much of its main game price (on top of ringCostMult): the guest " +
                 "grows fast, and the gates alone set the pace. Without it the income sits flat for many runs in rings 4-7.")]
        public double statCostMult = 0.1;
        [Tooltip("Run time before the time nodes (main game 30 s).")]
        public double runTimeSec = 25;
        [Tooltip("The run time nodes give this share of what they give in the main game (so ring 10 runs about 45 s).")]
        public double runTimeNodeMult = 0.25;
        [Tooltip("GameParams.endingBodies in the demo: 1 = the first blue giant starts the ending.")]
        public int endingBodies = 1;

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
