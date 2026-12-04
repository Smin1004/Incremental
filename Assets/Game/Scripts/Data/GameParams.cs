using System;
using UnityEngine;

namespace Incremental
{
    /// <summary>
    /// Background and dust colors for one central-star stage (14 §6): protostar, red dwarf, sun-like, blue giant, and the
    /// remnant nebula after the ending (15 §5). Shared by the run, result and tree screens.
    /// </summary>
    [Serializable]
    public sealed class BackdropPalette
    {
        public Color background = new Color(0.02f, 0.02f, 0.05f);
        [Tooltip("Light bleed from the central star's direction, added in linear color (keep it small); strength is multiplied by effectIntensity.")]
        public Color glowColor = Color.black;
        public float glowStrength;
        public float glowRadiusPx = 900f;
        [Tooltip("Dust colors (sRGB; each dust sits somewhere between the two). A warm hue, unlike the neutral background stars (15 §3).")]
        public Color dustA = Color.white;
        public Color dustB = new Color(0.65f, 0.82f, 1f);
        [Tooltip("Background star tint.")]
        public Color starTint = new Color(0.8f, 0.87f, 1f);
        [Tooltip("Faint nebula noise between two colors (the remnant palette, 15 §5), added in linear color; strength 0 = none.")]
        public Color nebulaA = Color.black;
        public Color nebulaB = Color.black;
        public float nebulaStrength;
        public float nebulaScalePx = 650f;
    }

    /// <summary>
    /// 24 §23.2: one gravity range setting the debug key K cycles through: how much of the radius nodes counts, and the
    /// amplifier crystal's radius multiplier at unlock and per ability_power. <see cref="id"/> names the UIStrings key
    /// <c>gravity.preset.&lt;id&gt;</c> shown in the toast.
    /// </summary>
    [Serializable]
    public sealed class GravityRangePreset
    {
        public string id = string.Empty;
        public double growthScale = 1;
        public double crystalRadiusMult = 1.35;
        public double crystalRadiusPerPower = 1;
    }

    /// <summary>
    /// 29 §5: the numbers of the rule nodes (temporary, the balance pass sets them). A rule node's level picks a step of
    /// these; the node itself holds no value but its level.
    /// </summary>
    [Serializable]
    public sealed class RuleParams
    {
        [Tooltip("Off: the rule nodes can still be bought but do nothing (prototype switch).")]
        public bool enabled = true;
        [Tooltip("A console line \"[Rule] …\" whenever a rule acts.")]
        public bool log = true;

        [Header("T1 유예, T2 완성의 시간, T3 막판 러시, T5 결정의 시간")]
        [Tooltip("T1: seconds at the start of a run the clock does not run, per level (2 / 4 / 6).")]
        public double graceSecPerLevel = 2;
        [Tooltip("T2: seconds added per completed body, and at most this many per run.")]
        public double completeTimeSec = 0.5;
        public double completeTimeMaxSec = 15;
        [Tooltip("T3: the last this many seconds of a run pay x rushIncomeMult (bodies and fragments).")]
        public double rushLastSec = 10;
        public double rushIncomeMult = 2;
        [Tooltip("T5: seconds added when an amplifier crystal is eaten, and at most this many per run (13th pass: without a " +
                 "cap the evolved crystal stretched a ring-11 run from 141 s to 271 s).")]
        public double crystalTimeSec = 2;
        public double crystalTimeMaxSec = 15;

        [Header("D1 가득 찬 시작, D2 갈라지는 먼지, D3 빠른 보충, D4 황금 먼지, D5 먼지 맥동")]
        [Tooltip("D1: by level, the share of the dust cap a run starts with (if more than the usual starting dust).")]
        public double[] fullStartShare = { 0.3, 0.6, 1.0 };
        [Tooltip("D3: added to dustRefillBoost per level.")]
        public double refillBoostPerLevel = 1;
        [Tooltip("D4: chance per level that a new dust is golden, and how many times its mass a golden dust weighs.")]
        public double goldChancePerLevel = 0.003;
        public double goldMassMult = 20;
        [Tooltip("D4 look: color, brightness and size x, and how fast and how deep it twinkles (depth x effect intensity). 14th " +
                 "pass: 2.2 / 1.5 -> 3 / 2.5, so a golden dust is picked out at a glance among 5,000 at ring 7 (the brightness is " +
                 "capped at 2 in the renderer, so the size does most of it). 16th pass (28 §7.2): white gold, 1 Hz, half depth, so " +
                 "the amplifier crystal is the gold that is seen first. Developer play 11/5: too pale and too rare, so a deeper gold, " +
                 "twinkle 0.35, chance 0.1% -> 0.3% a level and mass x30 -> x20 (at Lv3 about +17% dust mass, was +9%).")]
        public Color goldColor = new Color(1f, 0.8f, 0.4f, 1f);
        public double goldBright = 3;
        public double goldSizeMult = 2.5;
        public double goldTwinkleHz = 1;
        public double goldTwinkleDepth = 0.35;
        [Tooltip("D2: by level, the chance that a large dust splits the first time it comes within the gravity range (30 / 50 / 70%).")]
        public double[] splitChancePerLevel = { 0.3, 0.5, 0.7 };
        [Tooltip("D2: pieces a split makes, and each piece's share of the original mass (3 x 0.4 = 120%).")]
        public int splitPieces = 3;
        public double splitPieceMassShare = 0.4;
        [Tooltip("D2 look: a piece's size x, how fast the pieces are thrown toward the gravity source (px/s) and the spread of their " +
                 "headings (degrees). 15th pass feedback (\"더 역동적으로\"): 160 px/s, 50° -> 380 px/s, 160°: the pieces fly out to " +
                 "the sides and curve back in.")]
        public double splitPieceSize = 0.75;
        public double splitKickPx = 380;
        public double splitSpreadDeg = 160;
        [Tooltip("D2 flash (FxRing, x effect intensity): the ring grows to this diameter px over splitFlashSec, its width px, " +
                 "strength, the glow at its center, seconds, color. 15th pass: 70 -> 110 px.")]
        public double splitFlashPx = 110;
        public double splitFlashWidthPx = 4;
        public double splitFlashStrength = 0.6;
        public double splitFlashCoreGlow = 0.8;
        public double splitFlashSec = 0.25;
        public Color splitFlashColor = new Color(1f, 0.92f, 0.75f, 1f);
        [Tooltip("D2 (16th pass, 28 §7.2): at most this many split flashes start per second; a split beyond that still splits, " +
                 "without its flash and cracks. 0 = no limit.")]
        public double splitFlashMaxPerSec = 6;
        [Tooltip("D2 crack (15th pass, FxLines, x effect intensity): this many thin lines shoot out of the split point to " +
                 "splitCrackPx long over splitCrackSec, splitCrackWidthPx wide, at splitCrackBright (color splitFlashColor).")]
        public int splitCrackLines = 3;
        public double splitCrackPx = 62;
        public double splitCrackWidthPx = 6;
        public double splitCrackSec = 0.15;
        public double splitCrackBright = 2.6;
        [Tooltip("D2 pieces (15th pass): for this many seconds after the split a piece's excite brightness is x splitPieceFlareBright " +
                 "and its ribbon brighter, so the three are seen flying off.")]
        public double splitPieceFlareSec = 0.5;
        public double splitPieceFlareBright = 1.5;
        [Tooltip("D5: by level, every this many seconds of the run (run clock) the dust spawn runs x pulseSpawnMult for pulseSec.")]
        public double[] pulseEverySec = { 20, 16, 12 };
        public double pulseSec = 3;
        public double pulseSpawnMult = 3;
        [Tooltip("D5 look: during a pulse the extra dust (1 - 1/pulseSpawnMult of the spawn) comes from the band outside the screen " +
                 "at this speed (px/s) toward the middle, the rest is created as usual; the nebula is (1 + pulseNebulaBoost x effect " +
                 "intensity) times as bright (eased over pulseNebulaEaseSec).")]
        public double pulseInflowSpeedPx = 260;
        public double pulseNebulaBoost = 1.5;
        public double pulseNebulaEaseSec = 0.5;

        [Header("S1 먼지 무리, S3 혜성 (먼지), S2 잔해 (천체): 29 §10.7, 15th pass")]
        [Tooltip("S1: by level, every this many seconds of the run clock a clump of dust appears within clusterRadiusPx, on screen " +
                 "and at least clusterMinRadii gravity radii from the gravity source: clusterCapShare of the dust cap, at least " +
                 "clusterCount. 15th pass feedback (W1): 40 -> 3% of the cap (min 40), radius 60 -> 90 px.")]
        public double[] clusterEverySec = { 15, 12, 9 };
        public int clusterCount = 40;
        public double clusterCapShare = 0.03;
        public double clusterRadiusPx = 90;
        public double clusterMinRadii = 1.5;
        [Tooltip("S1: the clump widens by clusterSpreadPx over clusterSpreadSec (its dust keep their slow outward speed meanwhile), then drifts as usual.")]
        public double clusterSpreadSec = 8;
        public double clusterSpreadPx = 110;
        [Tooltip("S1 look (FxRing glow, x effect intensity): the glow's diameter px (it widens with the clump), strength, seconds, color.")]
        public double clusterGlowPx = 300;
        public double clusterGlowStrength = 0.35;
        public double clusterGlowSec = 1.5;
        public Color clusterGlowColor = new Color(1f, 0.85f, 0.65f, 1f);

        [Tooltip("S2: by level, the share of a completed body's mass that comes back as new dust (5 / 10 / 15%), thrown out of the " +
                 "completion point at debrisSpeedPx, excited, at most debrisMax at once. The body's income is unchanged.")]
        public double[] debrisShare = { 0.05, 0.10, 0.15 };
        public double debrisSpeedPx = 200;
        public int debrisMax = 20;
        [Tooltip("S2 look: a short FxRing flash at the burst (diameter px, strength, seconds, x effect intensity).")]
        public double debrisFlashPx = 120;
        public double debrisFlashStrength = 0.35;
        public double debrisFlashSec = 0.3;

        [Tooltip("S3: by level, every this many seconds of the run clock a comet crosses the screen in cometCrossSec, shedding " +
                 "cometDustShare of the dust cap along the way (never past the cap). Its path passes the gravity source between " +
                 "cometPassMinRadii and cometPassMaxRadii gravity radii.")]
        public double[] cometEverySec = { 30, 25, 20 };
        public double cometCrossSec = 6;
        public double cometDustShare = 0.25;
        public double cometPassMinRadii = 0.8;
        public double cometPassMaxRadii = 2;
        [Tooltip("S3: shed dust lands up to this far to either side of the path (px) and is born moving the comet's way at this share of its speed.")]
        public double cometShedSpreadPx = 60;
        public double cometDustSpeedShare = 0.25;
        [Tooltip("S3 look (x effect intensity): a big faint coma (diameter px, strength, color) round a small bright core.")]
        public double cometComaPx = 240;
        public double cometComaStrength = 0.28;
        public Color cometComaColor = new Color(0.75f, 0.9f, 1f, 1f);
        public double cometCorePx = 34;
        public double cometCoreStrength = 0.9;
        [Tooltip("S3 dust tail: warm, wide, bending away to one side (curve = sideways bend at its end, share of its length).")]
        public double cometDustTailPx = 620;
        public double cometDustTailWidthPx = 80;
        public double cometDustTailCurve = 0.3;
        public double cometDustTailBright = 0.55;
        public Color cometDustTailColor = new Color(1f, 0.78f, 0.5f, 1f);
        [Tooltip("S3 ion tail: blue, narrow, straight back from the head, longer than the dust tail.")]
        public double cometIonTailPx = 860;
        public double cometIonTailWidthPx = 22;
        public double cometIonTailBright = 0.7;
        public Color cometIonTailColor = new Color(0.45f, 0.7f, 1f, 1f);

        [Header("G1 깊어지는 중력, G2 잔류 중력, G3 고요한 중심")]
        [Tooltip("G1: after this many seconds of one hold the gravity radius grows, over deepHoldRampSec, up to +deepHoldMax.")]
        public double deepHoldStartSec = 2;
        public double deepHoldRampSec = 4;
        public double deepHoldMax = 0.2;
        [Tooltip("G2: seconds the gravity keeps pulling after a release.")]
        public double lingerSec = 0.5;
        [Tooltip("G3: below this speed (px/s) while holding the gravity source counts as still, and its pull is x stillPullMult.")]
        public double stillSpeedPx = 40;
        public double stillPullMult = 1.3;

        [Header("C1 연쇄 완성, C2 열 번째, C3 시작 러시, C4 쉬운 묶음")]
        [Tooltip("C1: a completion within chainWindowSec of the last one adds chainStep to the income, up to chainMax.")]
        public double chainWindowSec = 1;
        public double chainStep = 0.05;
        public double chainMax = 0.25;
        [Tooltip("C2: by level, every n-th completion of a run is a x nthMult bundle (20 / 15 / 10).")]
        public int[] everyNth = { 20, 15, 10 };
        public double nthMult = 2;
        [Tooltip("C3 시작 러시: the first this many seconds of a run pay x startRushMult (bodies and fragments), time bar gold like T3.")]
        public double startRushSec = 10;
        public double startRushMult = 2;
        [Tooltip("C4: bundleAt goes down this much per level (3 -> 2.5 -> 2), never below 1.5.")]
        public double bundleAtCutPerLevel = 0.5;

        [Header("A1 공명하는 능력, A2 버프 가속, A5 블랙홀 여파")]
        [Tooltip("A1: when one ability fires, every other one gains this share of its cooldown as charge.")]
        public double resonanceChargeShare = 0.1;
        [Tooltip("A2: while the amplifier buff is on, the other abilities charge x this. 15th pass feedback: 2 -> 1.3 (the black " +
                 "hole fired back to back).")]
        public double buffChargeMult = 1.3;
        [Tooltip("15th pass feedback (10/22, 10/27): abilities whose charge no rule ever speeds up, neither A2 (buff) nor A1 " +
                 "(resonance): the black hole comes when its own cooldown says.")]
        [UnityEngine.Serialization.FormerlySerializedAs("buffChargeExclude")]
        public string[] chargeBoostExclude = { "blackhole" };
        [Tooltip("A5: after the black hole closes, the dust spawn runs x aftermathSpawnMult for this many seconds.")]
        public double aftermathSec = 6;
        public double aftermathSpawnMult = 4;
    }

    /// <summary>W4 (28 §7.2): how the spawn multipliers of one tick combine.</summary>
    public enum SpawnMultStacking
    {
        /// <summary>1 + Σ(m − 1): the extra parts add up.</summary>
        Add = 0,
        /// <summary>Π m: each multiplies the others (the 15th pass behaviour).</summary>
        Multiply = 1,
    }

    /// <summary>Silhouette the dust shader draws for a dust kind (20 §4). Only the shape branches; the hue is the palette's.</summary>
    public enum DustShape
    {
        /// <summary>Base dust: a round point.</summary>
        Dot = 0,
        /// <summary>Medium: a slanted chip.</summary>
        Shard = 1,
        /// <summary>Large: a lumpy clump.</summary>
        Clump = 2,
        /// <summary>Crystal: a six-pointed sparkle.</summary>
        Crystal = 3,
        /// <summary>Interstellar: a wide haze with four diffraction spikes.</summary>
        Interstellar = 4,
    }

    /// <summary>
    /// One kind of dust (20 §4). The first entry is the base dust: it is always there, its chance is whatever the others
    /// leave, and its mass / size / acceleration are the reference 1. Every other kind stays out of the field until its
    /// tree node is bought, then it is mixed in at <see cref="baseChance"/>, which the kind's chance node raises.
    /// Size is the cube root of the mass and the acceleration multiplier the −0.18 power of it, so heavier dust is bigger
    /// and slower; the numbers are written down here (rounded as in the spec table) instead of computed, and Validate Data
    /// checks that they still follow the two formulas.
    /// </summary>
    [Serializable]
    public sealed class DustKindDef
    {
        [Tooltip("Stable key for the tree nodes, the log and the string key dust.<id>.")]
        public string id = string.Empty;
        public double mass = 1;
        [Tooltip("The ring holding the unlock node (0 = the base dust, always there). Validate Data checks the tree against it.")]
        public int unlockRing;
        [Tooltip("Share of newly spawned dust once unlocked, before the chance node (0.03 = 3%).")]
        public double baseChance;
        [Tooltip("The kind's chance node: added share per level, and how many levels it has.")]
        public double chancePerLevel;
        public int chanceMaxLevel = 5;
        [Tooltip("Drawn size and pull acceleration relative to the base dust.")]
        public double sizeMult = 1;
        public double accelMult = 1;
        [Tooltip("Brightness relative to the base dust: heavier dust reads a little brighter.")]
        public double brightMult = 1;
        public DustShape shape = DustShape.Dot;

        /// <summary>Largest share this kind can reach, with its chance node at full level.</summary>
        public double MaxChance => baseChance + chancePerLevel * chanceMaxLevel;
    }

    /// <summary>
    /// Balance parameters. Fields map 1:1 to the spec §6 parameter table (snake_case → camelCase),
    /// plus presentation values that the spec leaves open. All numbers are double; no constants in code.
    /// Pixel values are relative to 1920x1080 and converted through <see cref="pixelsPerUnit"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "GameParams", menuName = "Incremental/Game Params")]
    public sealed class GameParams : ScriptableObject
    {
        [Header("Dust (spec §6)")]
        public double dustInitial = 100;
        public double spawnRate = 4;          // per second, upgrade target
        public double dustCap = 300;
        public double driftSpeed = 22;        // px/s (22 §8: 15 -> 22, influx is proportional to it)
        public double dustMass = 1;
        [Tooltip("10/8: the emptier the field, the faster it refills. The spawn rate (on screen and in the band outside it) is " +
                 "x(1 + this x (1 - dust / cap)): x1 at the cap, x(1 + this) on an empty screen. Without it an ability that sweeps " +
                 "the screen clean (수축) left it bare for most of the run. 0 = off.")]
        public double dustRefillBoost = 3;
        [Tooltip("24 §23.1.1: the starting dust keeps out of this share of the gravity radius around the gravity source. " +
                 "0 = laid evenly over the whole screen (the dust inside the radius is the first hold's catch); 1 = only outside " +
                 "the radius, as before 10/12.")]
        public double initialDustClearShare = 0;

        [Header("Gravity (spec §6)")]
        public double gravityRadius = 150;    // px (24 §20.3: 180 -> 150; the amplifier crystal buff makes up for it for a while)
        [Tooltip("24 §23.2: the gravity_radius nodes' sum is x this. 13th pass B1: the 0.7 of 10/12 is in the node values now " +
                 "(29 §3.3), so this is 1. Ring 1 is untouched. The debug key K cycles gravityRangePresets at runtime.")]
        public double gravityGrowthScale = 1.0;
        [Tooltip("24 §23.2: the debug key K cycles these (radius node scale, crystal radius x at unlock, crystal radius per " +
                 "ability_power). Runtime only; a fresh launch uses gravityGrowthScale and the AbilityTable crystal row.")]
        public GravityRangePreset[] gravityRangePresets =
        {
            // 13th pass B1: the radius nodes already hold x0.7, so the scales here are relative to that (the 10/12 values / 0.7).
            new GravityRangePreset { id = "now", growthScale = 1.0 / 0.7, crystalRadiusMult = 1.35, crystalRadiusPerPower = 1.0 },
            new GravityRangePreset { id = "plan1", growthScale = 1.0, crystalRadiusMult = 1.20, crystalRadiusPerPower = 0.5 },
            new GravityRangePreset { id = "plan2", growthScale = 0.5 / 0.7, crystalRadiusMult = 1.15, crystalRadiusPerPower = 0.5 },
        };
        public double pullAccel = 600;        // px/s^2, upgrade target
        public double dustMaxSpeed = 400;     // px/s
        public double captureRadius = 30;     // px

        [Header("Dust pull shaping (20 §3)")]
        [Tooltip("Share of the gravity radius the pull is at full strength within (20 §3 force curve).")]
        public double pullFullRatio = 0.75;
        [Tooltip("Pull left at the gravity radius itself, as a share of full; it falls to 0 at pullOuterRatio × the radius, " +
                 "so a still cursor keeps drawing dust in from outside the ring.")]
        public double pullEdgeShare = 0.15;
        public double pullOuterRatio = 1.4;
        [Tooltip("Within this many capture radii the sideways (tangential) speed is damped, so dust stops orbiting the cursor.")]
        public double captureAssistRatio = 2.5;
        [Tooltip("What is left of the tangential speed after one second inside the assist radius (0.6 = 40% damped per second).")]
        public double tangentialKeepPerSec = 0.6;

        [Header("Widening world (22 §6)")]
        [Tooltip("How much wider the play world gets per ring: the linear scale of ring k is 1 + this x (k - 1). 22 §6 " +
                 "asked for 0.06 (ring 11: 1.60 wide, 2.56 in area). The frame budget allows it, but the balance does not: " +
                 "a wider world spreads the same spawn rate over more area, so less of it lands inside the gravity radius " +
                 "and a full playthrough runs 105 runs / 164 min instead of 74 / 112. 0.0375 is the value F verified.")]
        public double worldScalePerRing = 0.0375;
        [Tooltip("How long the world takes to grow after a gate is bought (seconds).")]
        public double worldExpandSec = 0.6;
        [Tooltip("Smallest a body may be drawn on screen (px), so an asteroid or a fragment does not become a dot as the " +
                 "camera pulls back (22 §6).")]
        public double bodyMinScreenPx = 8;

        [Header("Body completion (24 §19.2)")]
        [Tooltip("Seconds after a body is completed at the highest unlocked tier before the next one can be, while holding. " +
                 "The mass past one threshold is not thrown away: it stays held and becomes the next body once the interval " +
                 "is over, so the throughput is about the same and a burst of completions is spread out evenly. " +
                 "0 = as before: every threshold's worth of mass becomes a body in the same tick. The run's end follows the old rule either way.")]
        public double bodyMinIntervalSec = 0.4;
        [Tooltip("24 §21.3 묶음 완성: while holding at the highest tier, once the mass held has piled up to this many thresholds, the " +
                 "next completion is one body worth all of them: income x N, N bodies in the result, drawn bigger (+bundleSizeGrowth " +
                 "of its size per body past the first, up to x bundleSizeMax) with a bigger pop (planetPopScale x bundlePopMult) and " +
                 "its x N label x bundleLabelScale. 0 = off: one body per interval, the rest of the mass waits.")]
        public int bundleAt = 3;
        [Tooltip("The ending starts when this many blue giants (the last tier) have been made in all, this run's included; " +
                 "1 = the first one, as before. Developer choice 11/5 (report Balance §7.4): ring 11 lasts several runs, " +
                 "and the HUD shows how many are made. 20,000: the bot makes about 660, 1,300, 2,200, then 3,500 a run there, " +
                 "so ring 11 takes 8 runs.")]
        public int endingBodies = 20000;
        [Tooltip("29 §5: the rule nodes' numbers (temporary).")]
        public RuleParams rules = new RuleParams();
        [Tooltip("29 §10.7 S4 무르익는 하늘: the spawn_ramp nodes reach their full share this many seconds into a run (spawn x " +
                 "(1 + sum x min(1, run seconds / this))).")]
        public double spawnRampSec = 60;
        [Tooltip("W4 (28 §7.2): how the spawn multipliers of one tick stack (refill boost, S4 ramp, D5 pulse, A5 aftermath). " +
                 "Multiply = their product (x34.9 at ring 11); Add = 1 + the sum of (multiplier - 1). 16th pass: the developer chose " +
                 "Multiply (ring 11 income +14%, build fps -8%, Reports/Balance.md §5); the ring costs are tuned for it.")]
        public SpawnMultStacking spawnMultStacking = SpawnMultStacking.Multiply;
        public double bundleSizeGrowth = 0.12;
        public double bundleSizeMax = 2.0;
        public double bundlePopMult = 1.6;
        public double bundleLabelScale = 1.6;
        [Tooltip("24 §23.6: when a new x N label appears, the ones still showing are gone within this many seconds, so labels " +
                 "of back-to-back bundles do not pile up on each other.")]
        public double bundleLabelYieldSec = 0.15;

        [Header("Vortex and trails (22 §5)")]
        [Tooltip("Share of the pull that is turned sideways (counter-clockwise), so dust spirals in instead of falling " +
                 "straight. 0 brings back the straight lines of 20 §3.")]
        public double vortexShare = 0.25;
        [Tooltip("Fastest sideways speed the vortex will push a dust to (px/s). The swirl fades out as the dust reaches " +
                 "it and pushes back above it, so a dust can never gather enough sideways speed to orbit for ever: " +
                 "wherever the pull reaches, the inward part wins and the dust spirals in.")]
        public double vortexTerminalPx = 300;
        [Tooltip("Positions kept per trailed dust, and the fixed time between two of them (seconds).")]
        public int trailPoints = 8;
        public double trailSampleSec = 0.08;
        [Tooltip("Width of the head of a trail as a share of that dust's drawn size; it narrows to 0 at the tail.")]
        public double trailWidthShare = 0.6;
        [Tooltip("Trails drawn at once. Over it, the heavier kinds win, then the ones closer to the gravity source.")]
        public int trailBudget = 300;
        [Tooltip("The trails that only just make it into trailBudget are drawn fainter: the last this-share of the budget " +
                 "fades from full to nothing in that same order. A trail then grows in as its dust moves up the order " +
                 "instead of appearing at full length the moment it gets a place. 0 = the hard cut of 22 §5.")]
        public double trailBudgetFadeShare = 0.35;

        [Header("Gravity source follow (22 §3)")]
        [Tooltip("On since 22 §3: the gravity source follows the cursor at its effective top speed at most and a thin line " +
                 "joins the two, so a fast sweep leaves the gravity behind. Off puts it back on the cursor exactly.")]
        public bool followEnabled = true;
        [Tooltip("Base top speed, px/s. The follow_speed nodes add to it (22 §3: five nodes of +15%p make 1.75 ×).")]
        public double followSpeedPx = 220;
        [Tooltip("The debug key (Insert) cycles off → these multiples of the effective speed → off (22 §3).")]
        public double[] followDebugMults = { 1, 1.5, 2 };
        [Tooltip("24 §23.1.1: a run starts with the gravity source in the middle of the screen. On, the pointer is moved " +
                 "there too (Mouse.WarpCursorPosition); off, only the gravity source starts there and follows the pointer.")]
        public bool warpPointerOnRunStart = true;
        [Tooltip("The line drawn from the cursor to the gravity source while following: width (px) and color.")]
        public double followLineWidthPx = 1.5;
        public Color followLineColor = new Color(1f, 1f, 1f, 0.35f);

        [Header("Run time (28 §2)")]
        [Tooltip("28 §2 (D21): seconds a run lasts before any run_time node. The clock runs down 1 per second whether the " +
                 "player holds or not, and the run ends at 0. The run_time nodes add seconds to it.")]
        public double runTimeSec = 30;

        [Header("Dust kinds (20 §4)")]
        [Tooltip("Entry 0 is the base dust and is always in the field; the rest are unlocked in the tree and mixed in by " +
                 "chance. The chances never overlap: one roll at spawn picks the kind, and whatever is left over is base dust.")]
        public DustKindDef[] dustKinds =
        {
            new DustKindDef { id = "base", mass = 1, unlockRing = 0, sizeMult = 1, accelMult = 1, brightMult = 1, shape = DustShape.Dot },
            new DustKindDef
            {
                id = "medium", mass = 5, unlockRing = 3, baseChance = 0.03, chancePerLevel = 0.04, chanceMaxLevel = 3,
                sizeMult = 1.7, accelMult = 0.75, brightMult = 1.15, shape = DustShape.Shard,
            },
            new DustKindDef
            {
                id = "large", mass = 25, unlockRing = 5, baseChance = 0.03, chancePerLevel = 0.02, chanceMaxLevel = 3,
                sizeMult = 2.9, accelMult = 0.55, brightMult = 1.3, shape = DustShape.Clump,
            },
            new DustKindDef
            {
                id = "crystal", mass = 125, unlockRing = 7, baseChance = 0.02, chancePerLevel = 0.04 / 3, chanceMaxLevel = 3,
                sizeMult = 4.9, accelMult = 0.40, brightMult = 1.45, shape = DustShape.Crystal,
            },
            new DustKindDef
            {
                id = "interstellar", mass = 625, unlockRing = 9, baseChance = 0.02, chancePerLevel = 0.04 / 3, chanceMaxLevel = 3,
                sizeMult = 8.5, accelMult = 0.30, brightMult = 1.6, shape = DustShape.Interstellar,
            },
        };

        [Header("Fragments (20 §5)")]
        [Tooltip("A fragment sells for this share of its tier's price. The tree decides whether fragments happen at all " +
                 "and how likely they are; this is the lever if they end up worth too much of a run.")]
        public double fragmentSaleShare = 0.5;
        [Tooltip("Fragments only come from tiers up to unlockedMaxTier − this, before the frag_offset nodes reduce it. " +
                 "The cap never falls below tier 1, so the first fragment node is worth something the ring it is bought in.")]
        public int fragmentBaseOffset = 4;
        [Tooltip("A fragment is drawn at this share of its tier's display size, and starts this far (in forming-body radii) " +
                 "off the body it fell from.")]
        public double fragmentScale = 0.6;
        public double fragmentSpawnRadii = 1.0;

        [Header("Economy (spec §6)")]
        public double saleMult = 1.0;         // upgrade target
        public double thresholdMult = 1.0;    // upgrade target (required mass multiplier)
        [Tooltip("The most the threshold_mult nodes can take off the required mass: 0.9 = down to a tenth. What the nodes " +
                 "add up to beyond this does nothing. It has to stay below 1, or the required mass could reach 0.")]
        public double maxReduction = 0.9;

        [Header("Presentation (not in the spec table)")]
        public double pixelsPerUnit = 100;
        [Tooltip("0..1. Every flash / shake / pop is multiplied by this.")]
        public double effectIntensity = 1;
        [Tooltip("Max random heading change of drifting dust, radians per second.")]
        public double driftNoise = 2.0;
        [Tooltip("How fast dust speed relaxes back to driftSpeed after being pulled, 1/s.")]
        public double driftRelaxRate = 2.0;
        [Tooltip("Outward speed (px/s) of dust scattered when released below tier 1.")]
        public double scatterSpeedPx = 200;
        [Tooltip("Extra scale at planet spawn (0.5 = 150%), multiplied by effectIntensity.")]
        public double planetPopScale = 0.5;
        public double planetPopDurationSec = 0.15;

        [Header("Planet departure (13 §2, 18 §A2)")]
        [Tooltip("After the pop, the planet stays in place this long.")]
        public double planetHoldSec = 0.15;
        [Tooltip("Then it flies to the vanishing point, shrinking and fading.")]
        public double planetDepartSec = 0.45;
        [Tooltip("Vanishing point in viewport coordinates (0..1); beyond 1 is outside the screen.")]
        public Vector2 vanishPoint = new Vector2(1.05f, 1.05f);
        [Tooltip("Faint glow at the screen edge toward the vanishing point: size (px) and alpha.")]
        public double vanishGlowPx = 520;
        public double vanishGlowAlpha = 0.18;

        [Header("Planet shader (14 §3)")]
        [Tooltip("Ambient light on the dark side of lit bodies (0..1).")]
        public double planetAmbient = 0.08;
        [Tooltip("Light direction = screen direction to the light mixed with this much toward the viewer, so the terminator is not an exact half.")]
        public double planetLightZ = 0.4;
        [Tooltip("Rim light strength and falloff power.")]
        public double planetRimStrength = 0.35;
        public double planetRimPower = 3;
        [Tooltip("Disc radius (px) at which fine surface detail is fully shown; smaller discs fade it out so it does not shimmer.")]
        public double planetDetailPx = 10;
        [Tooltip("How strongly crater walls tilt the surface normal.")]
        public double planetCraterRelief = 0.6;
        [Tooltip("Spin axis tilt toward the viewer, degrees (rings show as ellipses, poles are visible).")]
        public double planetAxisPitchDeg = 20;

        [Header("Forming body (14 §4)")]
        [Tooltip("Look below tier 1: a dark clump of dust.")]
        public PlanetLook formingClumpLook = new PlanetLook
        {
            surface = SurfaceType.Rock,
            baseColor = new Color(0.36f, 0.34f, 0.33f), darkColor = new Color(0.16f, 0.15f, 0.15f),
            glowColor = new Color(0.7f, 0.75f, 0.85f),
            noiseScale = 4f, patchLevel = 0.5f, patchSoftness = 0.3f,
            irregularity = 0.42f,
            spinDegPerSec = 70f, axisTiltDeg = 30f,
        };
        [Tooltip("Clump diameter at zero mass and at the tier 1 threshold, px.")]
        public double formingClumpMinPx = 6;
        public double formingClumpMaxPx = 16;
        [Tooltip("How fast the drawn size follows the mass, 1/s (smooths the per-dust steps).")]
        public double formingSizeLerpRate = 12;
        [Tooltip("Pop when a threshold is crossed: extra scale (× effectIntensity) and duration.")]
        public double formingPopScale = 0.35;
        public double formingPopSec = 0.2;
        [Tooltip("Mass gauge: a thin ring this far outside the body, px; width and alphas.")]
        public double gaugeGapPx = 8;
        public double gaugeWidthPx = 3;
        public double gaugeBgAlpha = 0.18;
        public double gaugeFillAlpha = 0.8;

        [Header("Dust look (14 §5)")]
        [Tooltip("Bright core diameter and halo diameter, px.")]
        public double dustCorePx = 4;
        public double dustHaloPx = 14;
        public double dustHaloAlpha = 0.35;
        [Tooltip("Per-dust size and brightness variation (0.3 = ±30%).")]
        public double dustSizeJitter = 0.3;
        public double dustBrightJitter = 0.3;
        [Tooltip("A new dust fades in from nothing over this many seconds, so one created in plain view does not pop in. " +
                 "Dust is kept out of the gravity radius when it is created but not out of the weak band outside it, " +
                 "and by ring 11 about a fifth of new dust lands there. 0 = there at once.")]
        public double dustSpawnFadeSec = 0.2;
        [Tooltip("Longest a dust may be drawn, as a multiple of its own size. Since 22 §5 this is a ceiling, not the " +
                 "shape: the smear itself is dustStreakExposureSec x the speed.")]
        public double dustStretchMax = 4;
        [Tooltip("Speed (px/s) that counts as full stretch for the brightness and dimming curves of 14 §5.")]
        public double dustStretchFullSpeedPx = 400;
        [Tooltip("How long a 'shutter' the motion smear stands for (seconds). The smear is that time times the dust's " +
                 "speed, so it is the same length for every kind: small dust turns into a streak and heavy dust, which is " +
                 "many times wider, barely changes shape. Multiplying the size instead drew the heavy kinds as bars (22 §5).")]
        public double dustStreakExposureSec = 0.05;
        [Tooltip("Brightness of a fully stretched streak relative to a still dot.")]
        public double dustStreakDim = 1;
        [Tooltip("Extra brightness inside the gravity radius while holding (at the center; fades to 0 at the edge).")]
        public double dustGravityBrighten = 1.5;
        [Tooltip("Brightness of dust outside the active gravity field (15 §3): only dust being pulled keeps full brightness, so the eye goes to the cursor.")]
        public double dustOutsideDim = 0.5;
        [Tooltip("Band outside the gravity radius over which dust dims, px; and the fade time when a hold starts or stops, seconds.")]
        public double dustDimEdgePx = 60;
        public double dustHoldFadeSec = 0.25;
        [Tooltip("Width of a fully stretched streak relative to a still dot (15 §3); the tail end narrows to a point.")]
        public double dustStreakWidth = 0.5;

        [Header("Overexposure (26 §5.5)")]
        [Tooltip("The debug key X compares the game with and without the four measures below; this is what a fresh launch uses.")]
        public bool exposureFix = true;
        [Tooltip("Density: with more dust on screen than this, every dust and ribbon is drawn dimmer, brightness × max(floor, sqrt(ref / count)).")]
        public double dustDensityRef = 1500;
        public double dustDensityFloor = 0.5;
        [Tooltip("Near the forming body: within this many of its radii the dust and ribbons dim toward this share at the center, so the surface shows.")]
        public double dustCenterDimRadii = 2.5;
        public double dustCenterDim = 0.25;
        [Tooltip("The excite brightness (AbilityTable.exciteBrightness) is divided by 1 + (kind size − 1) × this, so a large dust does not flash white.")]
        public double exciteSizeFalloff = 1.0;
        [Tooltip("Cap on one dust's drawn brightness. 2 is the old cap, where every color channel clips to white; lower keeps the hue.")]
        public double dustBrightCap = 1.5;

        [Header("Early dust (26 §5.5)")]
        [Tooltip("Rings 1, 2, …: drawn size and brightness multipliers while that ring is the highest unlocked (look only; count and mass unchanged). Past the array: 1.")]
        public double[] earlyDustSizeMult = { 1.6, 1.3 };
        public double[] earlyDustBrightMult = { 1.35, 1.15 };

        [Header("Gate expansion ring (26 §5.5)")]
        [Tooltip("A light ring spreads from the screen center in step with the zoom-out after a gate purchase (worldExpandSec): strength (× effect intensity), width, center glow, color, and the starting diameter as a share of the screen height.")]
        public double gateRingStrength = 0.35;
        public double gateRingWidthPx = 28;
        public double gateRingCoreGlow = 0.08;
        public Color gateRingColor = new Color(0.72f, 0.86f, 1f);
        public double gateRingStartShare = 0.2;

        [Header("Background (14 §6)")]
        [Tooltip("By central star stage: 0 protostar (below the first star tier), 1 red dwarf, 2 sun-like, 3 blue giant, 4 remnant nebula (after the ending, 15 §5). " +
                 "Dust takes a warm hue of its palette and background stars stay neutral white, so the two never read alike (15 §3).")]
        public BackdropPalette[] palettes =
        {
            new BackdropPalette
            {
                background = new Color(0.02f, 0.02f, 0.05f), glowColor = new Color(0.3f, 0.35f, 0.6f), glowStrength = 0.008f, glowRadiusPx = 800f,
                dustA = new Color(1f, 0.84f, 0.58f), dustB = new Color(1f, 0.74f, 0.48f), starTint = new Color(0.88f, 0.9f, 0.94f),
            },
            new BackdropPalette
            {
                background = new Color(0.05f, 0.02f, 0.07f), glowColor = new Color(0.9f, 0.25f, 0.2f), glowStrength = 0.025f, glowRadiusPx = 800f,
                dustA = new Color(1f, 0.72f, 0.52f), dustB = new Color(1f, 0.6f, 0.45f), starTint = new Color(0.88f, 0.9f, 0.94f),
            },
            new BackdropPalette
            {
                background = new Color(0.035f, 0.045f, 0.1f), glowColor = new Color(1f, 0.72f, 0.38f), glowStrength = 0.04f, glowRadiusPx = 850f,
                dustA = new Color(1f, 0.88f, 0.55f), dustB = new Color(1f, 0.78f, 0.42f), starTint = new Color(0.88f, 0.9f, 0.94f),
            },
            new BackdropPalette
            {
                background = new Color(0.05f, 0.08f, 0.18f), glowColor = new Color(0.6f, 0.78f, 1f), glowStrength = 0.035f, glowRadiusPx = 900f,
                dustA = new Color(1f, 0.82f, 0.62f), dustB = new Color(1f, 0.7f, 0.56f), starTint = new Color(0.88f, 0.9f, 0.94f),
            },
            new BackdropPalette
            {
                background = new Color(0.012f, 0.014f, 0.03f), glowColor = new Color(0.55f, 0.35f, 0.85f), glowStrength = 0.012f, glowRadiusPx = 700f,
                dustA = new Color(1f, 0.8f, 0.6f), dustB = new Color(1f, 0.66f, 0.6f), starTint = new Color(0.88f, 0.9f, 0.94f),
                nebulaA = new Color(0.1f, 0.55f, 0.55f), nebulaB = new Color(0.6f, 0.12f, 0.5f), nebulaStrength = 0.09f, nebulaScalePx = 650f,
            },
        };
        [Tooltip("Palette change when the stage changes outside an ignition, seconds (at load it snaps).")]
        public double paletteBlendSec = 1.5;
        [Tooltip("Background star layers: cell size px, share of cells with a star, star radius px, brightness. A: many faint, B: few brighter.")]
        public Vector4 bgStarLayerA = new Vector4(22f, 0.3f, 0.6f, 0.16f);
        public Vector4 bgStarLayerB = new Vector4(110f, 0.4f, 0.9f, 0.34f);
        [Tooltip("Twinkle speed (rad/s) and depth (0..1).")]
        public double bgTwinkleSpeed = 0.7;
        public double bgTwinkleDepth = 0.5;

        [Header("Visual pass: background (26 §12.1)")]
        [Tooltip("B1a: the nebula, which used to come on only after the ending, is on all the time and faint: this share of the " +
                 "ending's nebula strength, in colors taken from the palette of the stage now. Must stay below the dust.")]
        public bool backdropNebula = true;
        public double backdropNebulaStrength = 0.25;
        [Tooltip("B1a: share of the palette's light bleed color (A) and background color brightened to full (B) the faint nebula is made of.")]
        public double backdropNebulaGlowMix = 1.0;
        public double backdropNebulaBgMix = 0.55;
        [Tooltip("B1b (12차 회신): the faint nebula takes a color of its own for every ring instead of the stage's, at " +
                 "ringNebulaStrength. Style 0 = (가) the ring's place between the anchors below (rings 1, 6, 11: teal, purple, " +
                 "gold-magenta), 1 = (나) one hue drifting a little per ring, 2 = (다) the stage's light bleed color, strong. " +
                 "Off = B1a only. Until the ending; after it the remnant nebula is stronger and stays.")]
        public bool ringNebula = true;
        public int ringNebulaStyle = 0;
        public double ringNebulaStrength = 0.045;
        public Color[] ringNebulaA = { new Color(0.10f, 0.45f, 0.50f), new Color(0.35f, 0.12f, 0.55f), new Color(0.80f, 0.58f, 0.15f) };
        public Color[] ringNebulaB = { new Color(0.12f, 0.25f, 0.55f), new Color(0.20f, 0.15f, 0.60f), new Color(0.70f, 0.12f, 0.50f) };
        [Tooltip("B1b: seconds the nebula takes to change to the next ring's color after a gate.")]
        public double ringNebulaBlendSec = 2.0;
        [Tooltip("B2: the background moves against the gravity source's offset from the middle of the screen, as a share of the " +
                 "screen size when the gravity source is at the edge: far stars, near stars, nebula. Run screen only.")]
        public bool parallax = true;
        public double parallaxFar = 0.005;
        public double parallaxNear = 0.015;
        public double parallaxNebula = 0.003;
        [Tooltip("B2: seconds the background takes to catch up (exponential, about 63% in this time).")]
        public double parallaxSmoothSec = 0.3;
        [Tooltip("B3: one very dim, large far body in a corner of the screen, drawn by the Starfield shader: 0 spiral galaxy, " +
                 "1 the edge of a ringed giant planet, 2 a galaxy seen edge-on. It changes to the next one with every gate bought.")]
        public bool farObject = true;
        public double farObjectAlpha = 0.06;
        [Tooltip("B3: its size as a share of the screen height, and how fast it turns, degrees per second.")]
        public double farObjectSizeShare = 0.55;
        public double farObjectSpinDegPerSec = 1.2;
        [Tooltip("B3: seconds the old body fades out and the new one in after a gate.")]
        public double farObjectFadeSec = 2.0;
        [Tooltip("B4: while holding, the nebula is wound round the gravity source by up to this many radians (counter-clockwise, " +
                 "like the vortex), within nebulaSwirlReach gravity radii. It comes in over nebulaSwirlInSec and lets go the same way.")]
        public bool nebulaSwirl = true;
        public double nebulaSwirlRad = 0.4;
        public double nebulaSwirlReach = 3.0;
        public double nebulaSwirlInSec = 0.5;

        [Header("Visual pass: lenses (26 §12.2)")]
        [Tooltip("D1: while holding, the stars and the dust round the gravity source are drawn pushed gently outward: reach = the " +
                 "gravity radius x gravityLensReach, push = gravityLensStrength x (held mass / threshold) x (1 + ring x " +
                 "gravityLensRingBonus) of the reach at most. Lets go over gravityLensReleaseSec. No disc is cleared.")]
        public bool gravityLens = true;
        public double gravityLensReach = 0.65;
        public double gravityLensStrength = 0.14;
        public double gravityLensRingBonus = 0.05;
        public double gravityLensReleaseSec = 0.3;
        [Tooltip("D2 (off by default): where the implode ring passes, a band implodeRippleWidth x its radius wide pushes the stars " +
                 "and dust out a little and lets go again; implodeRippleStrength of the band width at most.")]
        public bool implodeRipple = true;
        public double implodeRippleWidth = 0.15;
        public double implodeRippleStrength = 0.15;
        [Tooltip("D4 (off by default): a bundle sends one ripple band out from where it was made, to bundleRippleRadiusPx in " +
                 "bundleRippleSec; push = bundleRippleStrength x ln N of the band width, fading as it goes.")]
        public bool bundleRipple = true;
        public double bundleRippleSec = 0.4;
        public double bundleRippleRadiusPx = 420;
        public double bundleRippleWidth = 0.25;
        public double bundleRippleStrength = 0.35;

        [Header("Visual pass: effects (26 §12.3)")]
        [Tooltip("E2: the x N label pops from bundlePopFrom to 1 in bundlePopSec, is bundlePopLogScale x log10 N larger, goes white " +
                 "-> gold -> orange at x3, x10, x30, and a bundle within bundleRollSec of the last one adds to that label, its number rolling up.")]
        public bool bundlePop = true;
        public double bundlePopFrom = 2.2;
        public double bundlePopSec = 0.25;
        public double bundlePopLogScale = 0.6;
        [Tooltip("E2 (12차 회신): a soft glow behind the x N label in its own color, alpha (0 = none) and how far it spreads " +
                 "(TextMeshPro underlay, no texture). Follows the effect intensity.")]
        public double bundleGlowAlpha = 0.55;
        public double bundleGlowSpread = 0.6;
        public double bundleRollSec = 1.0;
        public double bundleRollCountSec = 0.3;
        public Color bundleColorGold = new Color(1f, 0.84f, 0.35f);
        public Color bundleColorOrange = new Color(1f, 0.55f, 0.2f);
        [Tooltip("E4: at the press the gravity ring grows from holdPulseFrom to 1 in holdPulseInSec, brightened by holdPulseFlash; " +
                 "at the release a copy spreads to holdPulseOut and fades in holdPulseOutSec.")]
        public bool holdPulse = true;
        public double holdPulseFrom = 0.85;
        public double holdPulseInSec = 0.2;
        public double holdPulseFlash = 0.5;
        public double holdPulseOut = 1.15;
        public double holdPulseOutSec = 0.25;
        [Tooltip("E5: while the amplifier crystal's buff is on, a faint gold frame on the outer buffVignetteEdge of the screen, " +
                 "alpha buffVignetteAlpha, pulsing slowly, fading with the buff time left; x buffVignetteStackMult with 2 stacks.")]
        public bool buffVignette = true;
        public double buffVignetteAlpha = 0.08;
        public double buffVignetteEdge = 0.12;
        public double buffVignettePulseSec = 2.4;
        public double buffVignettePulseDepth = 0.3;
        public double buffVignetteStackMult = 1.5;
        public Color buffVignetteColor = new Color(1f, 0.8f, 0.35f);
        [Tooltip("E1 (off by default): a bundle of hitStopMinBundle or more, a new tier made for the first time, and the black hole's " +
                 "release stop the simulation for hitStopSec (input and drawing go on) and shake the view shakePx for shakeSec.")]
        public bool hitStopShake = false;
        public double hitStopSec = 0.05;
        public int hitStopMinBundle = 5;
        public double shakePx = 6;
        public double shakeSec = 0.15;

        [Header("Flash rule (15 §3)")]
        [Tooltip("Every flash (star ignition, result ignition, supernova): peak alpha at most flashAlphaCap (then × effectIntensity), " +
                 "rise at least flashMinRiseSec, and a radial falloff from its source: flashEdgeShare of the center brightness at flashRadiusPx " +
                 "(540 = half the 1080p screen height, so a flash at the screen center is at most flashEdgeShare × at every edge). " +
                 "20 §6 (W5-1): 0.3 → 0.15, so the edges of the screen stay darker at a blast's brightest frame.")]
        public double flashAlphaCap = 0.35;
        public double flashMinRiseSec = 0.1;
        public double flashEdgeShare = 0.15;
        public double flashRadiusPx = 540;

        [Header("Star ignition (14 §6, 10 §4.3)")]
        [Tooltip("First star ever on the run screen: screen flash + light ring + palette change, seconds. Logic time is untouched.")]
        public double ignitionFirstSec = 1.5;
        [Tooltip("Every later star: short flash + light ring, seconds.")]
        public double ignitionRepeatSec = 0.4;
        [Tooltip("Peak flash alpha (× effectIntensity, first / later star), the time to the peak (seconds) and the flash color.")]
        public double ignitionFlashAlpha = 0.3;
        public double ignitionRepeatFlashAlpha = 0;
        public double ignitionFlashRiseSec = 0.1;
        public Color ignitionFlashColor = new Color(1f, 0.97f, 0.9f);
        [Tooltip("Light ring: final diameter px and ring width px (first / later).")]
        public double ignitionRingPx = 2600;
        public double ignitionRepeatRingPx = 400;
        public double ignitionRingWidthPx = 60;
        public double ignitionRingStrength = 0.9;
        [Tooltip("20th pass: the ring strength of every later star. They go off several times a second at the cursor from the red " +
                 "dwarf up, at the first star's strength until now.")]
        public double ignitionRepeatRingStrength = 0.2;
        [Tooltip("Soft glow at the ring's center (share of the ring strength) and the share of the ignition time the flash fades over.")]
        public double ignitionRingCoreGlow = 0.6;
        public double ignitionFlashDecayShare = 0.6;

        [Header("Gallery debug key (14 §3)")]
        [Tooltip("Gap between bodies in the tier gallery, px.")]
        public double galleryGapPx = 44;
        public double galleryZoomMin = 0.5;
        public double galleryZoomMax = 3;
        [Tooltip("Zoom change per mouse wheel notch.")]
        public double galleryZoomStep = 0.1;

        [Header("Result solar system (13 §3)")]
        [Tooltip("Central star offset from the screen center, px (right).")]
        public double starOffsetPx = 220;
        public double orbitR0Px = 110;
        public double orbitStepPx = 52;
        [Tooltip("Highest tier that gets an orbit; tiers above are stars in the sky.")]
        public int orbitMaxTier = 8;
        public double orbitAlpha = 0.15;
        public double orbitAlphaUsed = 0.3;
        [Tooltip("Angular speed of the innermost orbit, degrees per second; ω(r) = ω0 × (r0 / r)^1.5.")]
        public double orbitOmega0Deg = 40;
        [Tooltip("Planet size on the result screen = sizePx × this.")]
        public double orbitPlanetScale = 0.5;
        [Tooltip("Tiers up to this one become an asteroid belt when there are more than orbitBeltThreshold planets.")]
        public int orbitBeltMaxTier = 3;
        public int orbitBeltThreshold = 16;
        public int orbitBeltMaxDots = 240;
        public double orbitBeltJitterPx = 8;
        public double orbitBeltDotMinPx = 2;
        public double orbitBeltDotMaxPx = 4;
        [Tooltip("Belt dot brightness multiplier on the tier color, so a belt reads as a band (15 §3).")]
        public double orbitBeltDotBrightness = 1.5;
        [Tooltip("Tiers above orbitBeltMaxTier show at most this many planets, then ×N.")]
        public int orbitIndividualMax = 12;
        [Tooltip("Stars (tiers above orbitMaxTier) made this run, drawn in the sky at most this many.")]
        public int skyStarsPerRun = 20;
        [Tooltip("Sky star diameter = the tier's sizePx × this; they are placed at random within skyStarArea (px from the screen center: xMin, yMin, xMax, yMax).")]
        public double skyStarScale = 0.2;
        public Vector4 skyStarArea = new Vector4(-200f, -480f, 900f, 480f);
        [Tooltip("Sky stars keep at least this far (px) outside the outermost orbit so they do not read as planets.")]
        public double skyStarOrbitClearPx = 40;
        [Tooltip("Entry animation and income count-up, seconds (13 §5).")]
        public double resultEntrySec = 1.2;
        public Color protostarColor = new Color(1f, 0.55f, 0.2f);
        [Tooltip("Central star below the first star tier: a faint Star with only a corona (14 §7). Its glow breathes.")]
        public PlanetLook protostarLook = new PlanetLook
        {
            surface = SurfaceType.Star,
            baseColor = new Color(0.8f, 0.45f, 0.2f), darkColor = new Color(0.36f, 0.12f, 0.05f),
            glowColor = new Color(1f, 0.52f, 0.2f),
            noiseScale = 3f, spinDegPerSec = 4f,
            glowSize = 1.8f, glowStrength = 0.6f,
        };
        [Tooltip("Protostar glow breathing: depth (share of the glow) and speed (rad/s).")]
        public double protostarPulse = 0.25;
        public double protostarPulseSpeed = 1.3;
        [Tooltip("Central star disc size and ignition flash base size (px) by stage: protostar, red dwarf, sun-like, blue giant, black hole (15 §5).")]
        public float[] starCorePx = { 30f, 38f, 52f, 72f, 56f };
        public float[] starGlowPx = { 170f, 200f, 260f, 340f, 300f };
        [Tooltip("Central star after the ending (15 §5): a black disc, a tilted bright accretion disc (the ring, turning at the spin speed) and a faint glow at the disc edge.")]
        public PlanetLook blackHoleLook = new PlanetLook
        {
            surface = SurfaceType.BlackHole,
            baseColor = new Color(1f, 0.88f, 0.66f), darkColor = new Color(0.85f, 0.3f, 0.6f),
            glowColor = new Color(0.62f, 0.8f, 1f),
            noiseScale = 3f, spinDegPerSec = 35f, axisTiltDeg = 16f,
            glowSize = 0.3f, glowStrength = 0.9f,
            ringInner = 1.35f, ringOuter = 3.3f, ringColor = new Color(1f, 1f, 1f, 0.95f),
        };
        [Tooltip("Result screen flash when tier 9 is made for the first time: seconds, radius growth relative to the glow, and peak alpha (flash rule, 15 §3).")]
        public double ignitionSec = 0.9;
        public double ignitionScale = 4;
        public double resultIgnitionFlashAlpha = 0.3;

        [Header("Supernova ending, run screen (15 §4.2)")]
        [Tooltip("After the first blue giant: every dust falls into it for endingPullSec, then the screen darkens over endingFadeSec and the run ends.")]
        public double endingPullSec = 2;
        public double endingFadeSec = 1;
        [Tooltip("The pull toward the blue giant (no radius limit): acceleration and top speed (px/s², px/s) and damping of the sideways speed (1/s) so dust falls in instead of orbiting.")]
        public double endingPullAccelPx = 1000;
        public double endingPullMaxSpeedPx = 1400;
        public double endingPullDamping = 3;
        [Tooltip("Dust within this distance of the blue giant glows brighter as it falls in, px.")]
        public double endingDustGlowRadiusPx = 420;
        [Tooltip("Darkness at the end of the fade (0..1).")]
        public double endingFadeAlpha = 1;
        [Tooltip("The blue giant's glow swells by this share while the dust falls in.")]
        public double endingStarGlowGain = 0.6;

        [Header("Supernova ending, result screen (15 §4.3)")]
        [Tooltip("Seconds from the result screen entry: end of the calm (the star grows unstable), of the collapse, of the blast and of the shock ring; " +
                 "the remnant runs until supernovaRemnantEndSec, then the credits.")]
        public double supernovaCalmEndSec = 3.5;
        public double supernovaCollapseEndSec = 4.3;
        public double supernovaBlastEndSec = 4.8;
        public double supernovaShockEndSec = 8;
        public double supernovaRemnantEndSec = 12;
        [Tooltip("Calm: the central star's size pulse goes from start to end frequency (Hz) and amplitude (share of the size), and its colors move this far toward white.")]
        public double supernovaPulseStartHz = 0.7;
        public double supernovaPulseEndHz = 4;
        public double supernovaPulseStartAmp = 0.02;
        public double supernovaPulseEndAmp = 0.14;
        public double supernovaWhiten = 0.85;
        [Tooltip("Glow of the central star: swing per unit of the size pulse, gain by the calm end, and further gain over the collapse.")]
        public double supernovaCalmGlowPulse = 2;
        public double supernovaCalmGlowGain = 0.5;
        public double supernovaCollapseGlowGain = 1;
        [Tooltip("Blast: flash peak alpha (flash rule, 15 §3), rise and total seconds from the collapse end, color; and the soft light at the center (FxRing center glow): strength at its peak and size px.")]
        public double supernovaFlashAlpha = 0.35;
        public double supernovaFlashRiseSec = 0.12;
        public double supernovaFlashSec = 1.4;
        public Color supernovaFlashColor = new Color(0.9f, 0.95f, 1f);
        public double supernovaCoreGlow = 1.2;
        public double supernovaCoreGlowPx = 700;
        [Tooltip("Shock ring: start and end radius (px), ring width (px), strength, color; at effect intensity 0 it keeps supernovaShockMinIntensity of its brightness.")]
        public double supernovaShockStartPx = 60;
        public double supernovaShockEndPx = 1250;
        public double supernovaShockWidthPx = 70;
        public double supernovaShockStrength = 1;
        [Tooltip("Shock ring growth: radius share = 1 − (1 − t)^ease (1 = constant speed, larger = faster start).")]
        public double supernovaShockEase = 1.4;
        public Color supernovaShockColor = new Color(0.72f, 0.86f, 1f);
        public double supernovaShockMinIntensity = 0.3;
        [Tooltip("An orbit line fades out over this many seconds once the ring has passed it.")]
        public double supernovaOrbitFadeSec = 0.25;
        [Tooltip("Scatter: dust per px of a planet's diameter (clamped to min..max per planet), dust per belt dot, dust thrown out by the star itself at the blast.")]
        public double supernovaDustPerPx = 0.45;
        public int supernovaDustPerPlanetMin = 4;
        public int supernovaDustPerPlanetMax = 26;
        public int supernovaDustPerBeltDot = 1;
        public int supernovaEjectaDust = 900;
        [Tooltip("Ejecta start within this radius of the center, px; scattered dust leaves outward with this much random spread (share of the outward direction).")]
        public double supernovaEjectaRadiusPx = 6;
        public double supernovaDustSpread = 0.35;
        [Tooltip("Scattered dust leaves outward at this speed (px/s) ± the jitter share, slows with the drag (1/s) down to the remnant drift speed (px/s); it bounces off the screen edges so the remnant stays on screen.")]
        public double supernovaDustSpeedPx = 420;
        public double supernovaDustSpeedJitter = 0.55;
        public double supernovaDustDrag = 1.1;
        public double remnantDriftSpeedPx = 7;
        [Tooltip("Brightness of the remnant dust (it is not being pulled, but it is the scene).")]
        public double remnantDustBrightness = 0.8;
        [Tooltip("Remnant: the palette blends to the remnant nebula over this many seconds from the shock end; the black hole fades in from blackHoleFadeStartSec over blackHoleFadeSec.")]
        public double remnantPaletteBlendSec = 3;
        public double blackHoleFadeStartSec = 8.5;
        public double blackHoleFadeSec = 3;
        [Tooltip("Skipping (Space / click after the blast) fast-forwards the remnant dust by this many seconds so it has settled.")]
        public double supernovaSkipSettleSec = 6;

        [Header("Credits (15 §4.4)")]
        [Tooltip("Each credit line fades in, holds and fades out over creditLineSec (fade in / out creditFadeSec each), one after another from supernovaRemnantEndSec.")]
        public double creditLineSec = 5;
        public double creditFadeSec = 1;
        [Tooltip("Credit text: font sizes (title line / others), position of the line center from the screen center (px, 1080p reference), color.")]
        public int creditTitleFontSize = 60;
        public int creditFontSize = 38;
        public Vector2 creditOffsetPx = new Vector2(0f, -230f);
        public Color creditColor = new Color(0.92f, 0.94f, 1f);
        [Tooltip("\"Continue\" prompt at the end: font size, position from the bottom center (px), and its slow breathing (depth 0..1, rad/s).")]
        public int continueFontSize = 32;
        public Vector2 continueOffsetPx = new Vector2(0f, 90f);
        public double continuePulseDepth = 0.35;
        public double continuePulseSpeed = 2.2;

        [Header("Result growth highlight (14 §7)")]
        [Tooltip("×N and \"new\" labels sit outside each orbit at this angle (degrees, 0 = right, counter-clockwise), with a dark backing.")]
        public double orbitLabelAngleDeg = -60;
        public double orbitLabelGapPx = 6;
        public Color orbitLabelBacking = new Color(0f, 0f, 0f, 0.6f);
        [Tooltip("A tier made for the first time: its orbit pulses this many times over this many seconds after the entry, once.")]
        public double newTierHighlightSec = 2;
        public int newTierPulses = 2;
        [Tooltip("Orbit line alpha of a new tier after the pulse, and its width multiplier at the pulse peak.")]
        public double newTierOrbitAlpha = 0.45;
        public double newTierOrbitWidth = 3;
        [Tooltip("A star tier made for the first time: one of its sky stars pulses with this extra size at the pulse peak (15 §3).")]
        public double newTierStarPulseScale = 0.6;

        [Header("Skill tree view (12 §5, §9)")]
        [Tooltip("Ring k radius = treeRingR0Px + k × treeRingStepPx (reference 1080p). 29: 40 → 140 so the inner rings hold five categories of side lines.")]
        public double treeRingR0Px = 140;
        public double treeRingStepPx = 115;
        public double treeHoldDelaySec = 0.35;
        public double treeHoldRepeatSec = 0.08;
        public double treeZoomMin = 0.25;
        public double treeZoomMax = 1.6;
        [Tooltip("Seconds of the camera move to the frontier when the tree opens.")]
        public double treeFocusSec = 0.35;

        [Header("Dust cap policy (22 §7)")]
        [Tooltip("The largest dust count the game will ever ask for. The renderers size their buffers for it once, so a " +
                 "run never stalls growing them, and Validate Data checks the last ring's effective cap stays under it.")]
        public double dustCapCeiling = 8000;
        [Tooltip("Reserved for the options screen's dust quality (22 §7): the shares of the effective cap the settings " +
                 "offer, highest first. Only the data is prepared this week; nothing reads it yet.")]
        public double[] dustQualityShares = { 1, 0.7, 0.45 };

        [Header("Dust outside the screen")]
        [Tooltip("Dust also lives in a band this wide (px) around the visible area, out of sight, so that whatever reaches " +
                 "past the screen has something to pull in: the gravity source at an edge, 수축 at its last level, a " +
                 "satellite far out, a meteor's wake. 0 = no dust outside the screen, as before.")]
        public double dustMarginPx = 200;
        [Tooltip("The most dust the band is filled with, as a share of the dust cap. It is part of the cap and not on top " +
                 "of it: the total never passes the cap, so what is kept outside is room the screen does not have.")]
        public double dustMarginCapShare = 0.15;
        [Tooltip("How fast the band is filled again after something pulled dust out of it: this share of the spawn rate, " +
                 "on top of the spawn on screen, which is unchanged. It is also the most the band can add to the supply of " +
                 "dust. The band has about half the area of the screen, so 0.25 fills it about half as densely.")]
        public double dustMarginSpawnShare = 0.25;
        [Tooltip("Dust of the band comes onto the screen only when it is faster than this (px/s), which means something set " +
                 "it moving: a pull, a push, a wake. While it merely drifts it is turned back at the edge, so the band does " +
                 "not leak in. Dust on screen never leaves the screen. Must be above driftSpeed.")]
        public double dustEdgePassSpeedPx = 45;

        [Header("Performance measurement (22 §4)")]
        [Tooltip("Dust counts the benchmark measures the run screen at, in order.")]
        public double[] perfBenchDustCounts = { 1000, 3700, 8000, 9472 };
        [Tooltip("Seconds of each scene that are thrown away before the sample starts, and how long the sample lasts.")]
        public double perfBenchWarmupSec = 2;
        public double perfBenchSampleSec = 6;
        [Tooltip("16th pass (28 §7.3-8): the last scene is a ring 11 run the bot plays with every node and rule owned and the " +
                 "dust spawning as in the game (refill, S4 ramp, D5 pulses, comets, debris, splits). Its warmup is long enough " +
                 "for the S4 ramp to be most of the way up, and its sample long enough to hold a comet or two.")]
        public double perfBenchNaturalWarmupSec = 40;
        public double perfBenchNaturalSampleSec = 40;
        [Tooltip("Seconds before the very first scene is measured: the window opening and the first shader variants are " +
                 "one-off stalls that would otherwise land in scene 1.")]
        public double perfBenchSettleSec = 4;
        [Tooltip("11th pass F: the dust mesh is built by a Burst job over the worker threads (same arithmetic, same picture). " +
                 "Off = the same code on the main thread, one dust after another, for comparison (-perfnojobs in a build).")]
        public bool dustMeshJobs = true;
        [Tooltip("Dust per job batch of the mesh job.")]
        public int dustMeshJobBatch = 256;

        [Header("Save (02 §6)")]
        [Tooltip("While a run is going, its progress is saved this often (seconds) so a killed game keeps the run's income.")]
        public double pendingSaveIntervalSec = 5;

        /// <summary>Number of dust kinds, the base dust included (20 §4).</summary>
        public int DustKindCount => dustKinds != null ? dustKinds.Length : 0;

        /// <summary>The kind at that index, or null. Index 0 is the base dust.</summary>
        public DustKindDef DustKind(int index) =>
            dustKinds != null && index >= 0 && index < dustKinds.Length ? dustKinds[index] : null;

        /// <summary>Index of the dust kind with this id, or -1.</summary>
        public int DustKindIndex(string id)
        {
            if (dustKinds == null || id == null) return -1;
            for (int i = 0; i < dustKinds.Length; i++)
                if (dustKinds[i] != null && dustKinds[i].id == id) return i;
            return -1;
        }

        /// <summary>24 §23.2: index of the gravity range preset with this node scale, or -1 when none has it.</summary>
        public int GravityRangePresetIndex(double growthScale)
        {
            if (gravityRangePresets == null) return -1;
            for (int i = 0; i < gravityRangePresets.Length; i++)
                if (gravityRangePresets[i] != null && Math.Abs(gravityRangePresets[i].growthScale - growthScale) < 1e-9) return i;
            return -1;
        }
    }
}
