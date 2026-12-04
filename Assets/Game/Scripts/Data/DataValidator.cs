using System;
using System.Collections.Generic;

namespace Incremental
{
    /// <summary>Result of <see cref="DataValidator.Validate"/>: errors break the game, warnings are balance switches worth a look.</summary>
    public sealed class ValidationReport
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// Consistency checks for the celestial table and the skill tree (12 §3). Used by the editor menu Incremental/Validate Data
    /// and by the EditMode tests.
    /// </summary>
    public static class DataValidator
    {
        /// <summary>Two nodes of the same ring closer than this (degrees) overlap in the tree view.</summary>
        public const float MinAngleGapDeg = 5f;

        /// <summary>29 Q3: the number of nodes tree v2 aims for.</summary>
        public const int TreeMinNodes = 130, TreeMaxNodes = 160;

        /// <summary>
        /// 29 Q3, 13th pass B5: the project tree has 140~160 nodes; 29 §10.4 (14th pass) took it to 138, so the floor is 130 now. Only for the project's table (the small test tables
        /// of the EditMode tests are not trees of that size).
        /// </summary>
        public static void ValidateTreeSize(NodeTable t, ValidationReport r)
        {
            int count = 0;
            foreach (var n in t.nodes) if (n != null && n.enabled) count++;
            if (count < TreeMinNodes || count > TreeMaxNodes)
                r.Errors.Add($"NodeTable: {count} nodes, outside the {TreeMinNodes}~{TreeMaxNodes} of 29 Q3 (§10.4: 138).");
        }

        /// <summary>
        /// 13th pass B5: what each line of the tree adds up to with every node at its last level, beside the same line of
        /// the v1 tree (29 §3: the sums stay the same, except run time and radius). One markdown table. A line is a stat,
        /// per dust kind or ability where the stat names one; dust_mass multiplies. Endless nodes are listed per level.
        /// </summary>
        public static string LineTotals(NodeTable now, NodeTable v1)
        {
            var keys = new List<string>();
            var a = Totals(now, keys);
            var b = v1 != null ? Totals(v1, keys) : new Dictionary<string, double[]>();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("| 줄 | v1 합 | v2 합 | v2/v1 | v2 노드·레벨 | 끝없음 (레벨당) v1 / v2 |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (var k in keys)
            {
                a.TryGetValue(k, out var x);
                b.TryGetValue(k, out var y);
                double xs = x != null ? x[0] : 0, ys = y != null ? y[0] : 0;
                string ratio = ys != 0 && xs != 0 ? (k.StartsWith(StatIds.DustMass) ? (Math.Log(xs) / Math.Log(Math.Max(1.000001, ys))).ToString("0.00") : (xs / ys).ToString("0.00")) : "-";
                sb.Append("| ").Append(k).Append(" | ").Append(y != null ? Num(ys) : "-").Append(" | ").Append(x != null ? Num(xs) : "-")
                  .Append(" | ").Append(ratio).Append(" | ").Append(x != null ? x[1] + "·" + x[2] : "-")
                  .Append(" | ").Append(y != null && y[3] > 0 ? Num(y[3]) : "-").Append(" / ").Append(x != null && x[3] > 0 ? Num(x[3]) : "-").AppendLine(" |");
            }
            return sb.ToString();
        }

        static string Num(double v) => Math.Abs(v) >= 100 ? v.ToString("0") : v.ToString("0.###");

        /// <summary>Per line: [0] capped sum (product for dust_mass), [1] nodes, [2] levels, [3] endless per level.</summary>
        static Dictionary<string, double[]> Totals(NodeTable t, List<string> keys)
        {
            var d = new Dictionary<string, double[]>();
            foreach (var n in t.nodes)
            {
                if (n == null || !n.enabled || n.kind != NodeKind.Stat) continue;
                string k = n.statId + (StatIds.NeedsAbility(n.statId) ? " " + n.abilityId : StatIds.NeedsDustKind(n.statId) ? " " + n.dustKindId : string.Empty);
                if (!d.TryGetValue(k, out var v))
                {
                    v = new double[] { n.statId == StatIds.DustMass ? 1 : 0, 0, 0, 0 };
                    d[k] = v;
                    if (!keys.Contains(k)) keys.Add(k);
                }
                if (n.maxLevel <= 0)
                {
                    v[3] += n.effectPerLevel;
                    continue;
                }
                if (n.statId == StatIds.DustMass) v[0] *= Math.Pow(n.effectPerLevel, n.maxLevel);
                else v[0] += n.effectPerLevel * n.maxLevel;
                v[1] += 1;
                v[2] += n.maxLevel;
            }
            return d;
        }

        /// <summary>
        /// With <paramref name="p"/> the dust kind nodes are checked against GameParams.dustKinds too (20 §4); without it
        /// (the small test tables) that part is skipped. The same goes for <paramref name="a"/> and the ability nodes
        /// (24 §8).
        /// </summary>
        public static ValidationReport Validate(CelestialTable c, NodeTable t, GameParams p = null, AbilityTable a = null)
        {
            var r = new ValidationReport();
            if (c == null) r.Errors.Add("CelestialTable is missing.");
            if (t == null) r.Errors.Add("NodeTable is missing.");
            if (!r.Ok) return r;

            ValidateTiers(c, r);
            foreach (var key in EndingView.CreditKeys)
                if (!UIStrings.Has(key)) r.Errors.Add($"UIStrings: missing key '{key}' (credits, 15 §4.4).");
            ValidateNodes(c, t, r);
            ValidateGates(c, t, r);
            ValidateRules(t, r);
            ValidateGraph(t, r);
            ValidateAngles(t, r);
            ValidateRingCostMult(c, t, r);
            if (p != null) ValidateDustNodes(p, t, r);
            if (p != null) ValidateDustCapCeiling(p, c, t, r);
            if (a != null) ValidateAbilities(a, c, t, r);
            return r;
        }

        /// <summary>
        /// The ability axis (24 §8): every row has an id, its two string keys and exactly one unlock node in the ring its
        /// data names; every unlock and ability stat node points at a row that exists; and each row's own rules hold with
        /// every one of its stat nodes at full level (cooldown > 0, satellites within their ceiling, the meteor's share
        /// within its ceiling).
        /// </summary>
        static void ValidateAbilities(AbilityTable a, CelestialTable c, NodeTable t, ValidationReport r)
        {
            if (!(a.exciteSec > 0)) r.Errors.Add("AbilityTable: exciteSec must be > 0 (24 §8).");
            if (a.exciteBrightness < 0) r.Errors.Add("AbilityTable: exciteBrightness must be >= 0.");
            if (!(a.exciteDriftRelaxMult >= 0))
                r.Errors.Add("AbilityTable: exciteDriftRelaxMult must be >= 0 (24 §16.1); 1 leaves excited dust as it was, 0 never slows it.");
            if (!(a.exciteSpeedCapMult >= 1))
                r.Errors.Add("AbilityTable: exciteSpeedCapMult must be >= 1 (24 §18.1); below 1 an ability would slow the dust it touches.");
            if (!(a.maxCooldownReduction >= 0) || !(a.maxCooldownReduction < 1))
                r.Errors.Add("AbilityTable: maxCooldownReduction must be within 0..1 (1 excluded); at 1 a cooldown could reach 0.");
            var ids = new HashSet<string>();
            foreach (var def in a.Rows)
            {
                if (def == null || string.IsNullOrEmpty(def.id))
                {
                    r.Errors.Add("AbilityTable: a row is missing or has no id.");
                    continue;
                }
                if (!ids.Add(def.id)) r.Errors.Add($"AbilityTable: ability id '{def.id}' appears twice.");
                if (!UIStrings.Has(UIStrings.AbilityKey(def.id)))
                    r.Errors.Add($"UIStrings: missing key '{UIStrings.AbilityKey(def.id)}' (ability name, 24 §8).");
                if (!UIStrings.Has(UIStrings.AbilityEffectKey(def.id)))
                    r.Errors.Add($"UIStrings: missing key '{UIStrings.AbilityEffectKey(def.id)}' (ability unlock line, 24 §6).");
                if (def.unlockRing < 1 || def.unlockRing > c.MaxTier)
                    r.Errors.Add($"AbilityTable: '{def.id}' unlockRing {def.unlockRing} is outside 1..{c.MaxTier}.");
                def.Check(Stats.AbilityAt(t, def.id, int.MaxValue), c, r);

                int unlocks = 0, evolves = 0;
                foreach (var n in t.nodes)
                {
                    if (n == null || n.abilityId != def.id) continue;
                    if (n.IsAbilityUnlock) unlocks++;
                    if (n.IsAbilityEvolve) evolves++;
                }
                if (unlocks != 1)
                    r.Errors.Add($"NodeTable: ability '{def.id}' has {unlocks} unlock nodes, expected exactly one (24 §8).");
                if (evolves > 1)
                    r.Errors.Add($"NodeTable: ability '{def.id}' has {evolves} evolve nodes, expected at most one (24 §21.2).");
                if (evolves == 1)
                {
                    if (!UIStrings.Has(UIStrings.AbilityEvolveKey(def.id)))
                        r.Errors.Add($"UIStrings: missing key '{UIStrings.AbilityEvolveKey(def.id)}' (evolution name, 24 §21.2).");
                    if (!UIStrings.Has(UIStrings.AbilityEvolveEffectKey(def.id)))
                        r.Errors.Add($"UIStrings: missing key '{UIStrings.AbilityEvolveEffectKey(def.id)}' (evolve node line, 24 §21.2).");
                }
            }
            foreach (var n in t.nodes)
            {
                if (n == null) continue;
                bool needsAbility = n.IsAbilityUnlock || n.IsAbilityEvolve || (n.kind == NodeKind.Stat && StatIds.NeedsAbility(n.statId));
                if (!needsAbility)
                {
                    if (!string.IsNullOrEmpty(n.abilityId))
                        r.Warnings.Add($"NodeTable: '{n.id}' names ability '{n.abilityId}' but does not use it.");
                    continue;
                }
                var def = a.Get(n.abilityId);
                if (def == null)
                {
                    r.Errors.Add($"NodeTable: '{n.id}' names ability '{n.abilityId}', which is not a row of the AbilityTable (24 §8).");
                    continue;
                }
                if (n.IsAbilityUnlock)
                {
                    if (n.maxLevel != 1) r.Errors.Add($"NodeTable: ability unlock '{n.id}' must have maxLevel 1.");
                    if (n.minTier != def.unlockRing)
                        r.Errors.Add($"NodeTable: '{n.id}' is in ring {n.minTier}, but ability '{def.id}' says ring {def.unlockRing} (24 §6).");
                }
                else if (n.IsAbilityEvolve)
                {
                    if (n.maxLevel != 1) r.Errors.Add($"NodeTable: ability evolve '{n.id}' must have maxLevel 1 (24 §21.2).");
                    if (n.minTier < def.unlockRing)
                        r.Errors.Add($"NodeTable: '{n.id}' is in ring {n.minTier}, before ability '{def.id}' is unlocked in ring {def.unlockRing}.");
                }
                else if (!def.Uses(n.statId))
                    r.Warnings.Add($"NodeTable: '{n.id}' raises {n.statId}, which ability '{def.id}' does not read; buying it would do nothing.");
            }
        }

        /// <summary>
        /// The dust kind axis (20 §4): every kind but the base has exactly one unlock node, in the ring its data names,
        /// every unlock and chance node points at a kind that exists, and no node raises the retired compound dust mass.
        /// </summary>
        static void ValidateDustNodes(GameParams p, NodeTable t, ValidationReport r)
        {
            foreach (var n in t.nodes)
            {
                if (n == null) continue;
                bool needsKind = n.IsDustUnlock || (n.kind == NodeKind.Stat && StatIds.NeedsDustKind(n.statId));
                if (!needsKind)
                {
                    if (!string.IsNullOrEmpty(n.dustKindId))
                        r.Warnings.Add($"NodeTable: '{n.id}' names dust kind '{n.dustKindId}' but does not use it.");
                    continue;
                }
                int k = p.DustKindIndex(n.dustKindId);
                if (k <= 0)
                {
                    r.Errors.Add($"NodeTable: '{n.id}' names dust kind '{n.dustKindId}', which is not one of GameParams.dustKinds (the base dust cannot be unlocked).");
                    continue;
                }
                if (n.IsDustUnlock)
                {
                    if (n.maxLevel != 1) r.Errors.Add($"NodeTable: dust kind unlock '{n.id}' must have maxLevel 1.");
                    if (n.minTier != p.DustKind(k).unlockRing)
                        r.Errors.Add($"NodeTable: '{n.id}' is in ring {n.minTier}, but dust kind '{n.dustKindId}' says ring {p.DustKind(k).unlockRing} (20 §4).");
                }
                else if (n.maxLevel != p.DustKind(k).chanceMaxLevel)
                    r.Errors.Add($"NodeTable: '{n.id}' has {n.maxLevel} levels, but dust kind '{n.dustKindId}' says {p.DustKind(k).chanceMaxLevel} (20 §4).");
            }
            for (int k = 1; k < p.DustKindCount; k++)
            {
                var def = p.DustKind(k);
                if (def == null || string.IsNullOrEmpty(def.id)) continue;
                int unlocks = 0, chances = 0;
                foreach (var n in t.nodes)
                {
                    if (n == null || n.dustKindId != def.id) continue;
                    if (n.IsDustUnlock) unlocks++;
                    else if (n.statId == StatIds.DustChance)
                    {
                        chances++;
                        // The node and the kind are two copies of one number; a mismatch makes the tooltip lie about
                        // the share the node actually gives (20 §4).
                        if (n.effectPerLevel != def.chancePerLevel)
                            r.Errors.Add($"NodeTable: '{n.id}' adds {n.effectPerLevel} per level, but dust kind '{def.id}' says {def.chancePerLevel} (20 §4).");
                    }
                }
                if (unlocks != 1)
                    r.Errors.Add($"NodeTable: dust kind '{def.id}' has {unlocks} unlock nodes, expected exactly one (20 §4).");
                if (chances != 1 && def.chancePerLevel > 0)
                    r.Warnings.Add($"NodeTable: dust kind '{def.id}' has {chances} chance nodes, expected one (20 §4).");
            }
        }

        // Tiers: 1..N contiguous ascending, required mass strictly increasing, positive price, string key present.
        static void ValidateTiers(CelestialTable c, ValidationReport r)
        {
            if (c.tiers.Count == 0) r.Errors.Add("CelestialTable: no tiers.");
            for (int i = 0; i < c.tiers.Count; i++)
            {
                var tier = c.tiers[i];
                if (tier.tier != i + 1)
                    r.Errors.Add($"CelestialTable: entry {i} has tier {tier.tier}, expected {i + 1} (tiers must start at 1, contiguous, ascending).");
                if (i > 0 && tier.requiredMass <= c.tiers[i - 1].requiredMass)
                    r.Errors.Add($"CelestialTable: tier {tier.tier} requiredMass {tier.requiredMass} is not greater than tier {c.tiers[i - 1].tier} ({c.tiers[i - 1].requiredMass}).");
                if (tier.requiredMass <= 0) r.Errors.Add($"CelestialTable: tier {tier.tier} requiredMass must be > 0.");
                if (tier.salePrice <= 0) r.Errors.Add($"CelestialTable: tier {tier.tier} salePrice must be > 0.");
                if (!UIStrings.Has(UIStrings.TierKey(tier.tier)))
                    r.Errors.Add($"UIStrings: missing key '{UIStrings.TierKey(tier.tier)}'.");
                if (tier.sizePx <= 0) r.Errors.Add($"CelestialTable: tier {tier.tier} sizePx must be > 0.");
                else if (i > 0 && tier.sizePx <= c.tiers[i - 1].sizePx)
                    r.Warnings.Add($"CelestialTable: tier {tier.tier} sizePx {tier.sizePx} is not larger than tier {c.tiers[i - 1].tier}; the forming body shrinks at that step.");
                ValidateLook("CelestialTable: tier " + tier.tier, tier.look, r);
            }
        }

        /// <summary>Planet shader look ranges (14 §3). Also used for the looks in GameParams.</summary>
        public static void ValidateLook(string where, PlanetLook l, ValidationReport r)
        {
            if (l == null)
            {
                r.Errors.Add(where + ": look is missing.");
                return;
            }
            if (!(l.noiseScale > 0)) r.Errors.Add(where + ": look.noiseScale must be > 0.");
            if (l.glowSize < 0 || l.glowStrength < 0) r.Errors.Add(where + ": look.glowSize and glowStrength must be >= 0.");
            if (l.tailLength < 0) r.Errors.Add(where + ": look.tailLength must be >= 0.");
            if (l.tailLength > 0)
            {
                // 18 §A3: a tail needs a width, may only widen, and must fade toward its end.
                if (!(l.tailWidth > 0)) r.Errors.Add(where + ": look.tailWidth must be > 0 when there is a tail.");
                if (l.tailSpread < 0) r.Errors.Add(where + ": look.tailSpread must be >= 0.");
                if (!(l.tailFadePower > 0)) r.Errors.Add(where + ": look.tailFadePower must be > 0.");
            }
            if (l.patchLevel < 0 || l.patchLevel > 1 || l.patchSoftness < 0 || l.patchSoftness > 1)
                r.Errors.Add(where + ": look.patchLevel and patchSoftness must be within 0..1.");
            if (l.craterDensity < 0 || l.craterDensity > 1) r.Errors.Add(where + ": look.craterDensity must be within 0..1.");
            if (l.craterDensity > 0 && (!(l.craterSize > 0) || !(l.craterScale > 0)))
                r.Errors.Add(where + ": look has craters but craterSize or craterScale is not > 0.");
            if (l.polarCap < 0 || l.polarCap > 1) r.Errors.Add(where + ": look.polarCap must be within 0..1.");
            if (l.irregularity < 0 || l.irregularity > 0.6f) r.Errors.Add(where + ": look.irregularity must be within 0..0.6.");
            if (l.cloudCover < 0 || l.cloudCover > 1) r.Errors.Add(where + ": look.cloudCover must be within 0..1.");
            if (l.emission < 0 || l.emission > 1) r.Errors.Add(where + ": look.emission must be within 0..1.");
            if (float.IsNaN(l.spinDegPerSec) || float.IsInfinity(l.spinDegPerSec)) r.Errors.Add(where + ": look.spinDegPerSec is not a number.");
            if (l.HasRing)
            {
                if (!(l.ringInner > 1f)) r.Errors.Add(where + ": look.ringInner must be > 1 (outside the disc).");
                if (!(l.ringOuter > l.ringInner)) r.Errors.Add(where + ": look.ringOuter must be > ringInner.");
                if (!(l.ringColor.a > 0)) r.Warnings.Add(where + ": look has a ring with alpha 0 (invisible).");
            }
            else if (l.ringOuter < 0) r.Errors.Add(where + ": look.ringOuter must be >= 0.");
            if (l.surface == SurfaceType.Gas && !(l.bandCount > 0)) r.Errors.Add(where + ": Gas look needs bandCount > 0.");
            if (l.spotSize < 0 || l.spotSize > 0.5f || l.spotLatitude < -1 || l.spotLatitude > 1)
                r.Errors.Add(where + ": look.spotSize must be within 0..0.5 and spotLatitude within -1..1.");
            if (l.surface == SurfaceType.Star && !(l.glowStrength > 0 && l.glowSize > 0)) r.Warnings.Add(where + ": Star look without a corona.");
            if (l.surface == SurfaceType.BlackHole && !l.HasRing) r.Warnings.Add(where + ": BlackHole look without an accretion disc (ring).");
            if (l.surface == SurfaceType.Terran && l.cloudCover > 0 && l.cloudSpinMult == 0) r.Warnings.Add(where + ": clouds do not move (cloudSpinMult 0).");
        }

        /// <summary>
        /// 26 §4: the UI theme. Missing files (fonts, shader, panel material) and values that would leave the UI blank or
        /// divide by zero are errors; how it looks is the developer's to tune and is not checked.
        /// </summary>
        /// <summary>
        /// 30 §1: the sound table. A missing row the game plays, a broken reference or a value that would make the synthesizer
        /// produce nothing (or something inaudible) is an error; the rest is tuned by ear.
        /// </summary>
        public static ValidationReport ValidateSounds(SoundTable t)
        {
            var r = new ValidationReport();
            if (t == null)
            {
                r.Errors.Add("SoundTable: missing (menu Incremental/Setup/1. Create Data Assets)");
                return r;
            }
            var ids = new HashSet<string>();
            foreach (var d in t.sounds)
            {
                if (d == null || string.IsNullOrEmpty(d.id))
                {
                    r.Errors.Add("SoundTable.sounds: a row without an id");
                    continue;
                }
                if (!ids.Add(d.id)) r.Errors.Add($"SoundTable.sounds: id '{d.id}' twice");
                if (!(d.freqHz > 0f) && d.wave != Wave.Noise) r.Errors.Add($"SoundTable.{d.id}: freqHz must be above 0");
                if (!(d.durationSec > 0f) || !(d.releaseSec > 0f)) r.Errors.Add($"SoundTable.{d.id}: durationSec and releaseSec must be above 0");
                if (d.attackSec < 0f || d.decaySec < 0f) r.Errors.Add($"SoundTable.{d.id}: negative attack or decay");
                if (d.volume <= 0f || d.volume > 1f) r.Errors.Add($"SoundTable.{d.id}: volume {d.volume} outside (0, 1]");
                if (d.voices < 1) r.Errors.Add($"SoundTable.{d.id}: voices must be 1 or more");
                if (!(d.perSecond > 0f)) r.Errors.Add($"SoundTable.{d.id}: perSecond must be above 0 (30 §1-3)");
                if (d.glideToRatio <= 0f) r.Errors.Add($"SoundTable.{d.id}: glideToRatio must be above 0");
                if (d.echoFeedback >= 1f) r.Errors.Add($"SoundTable.{d.id}: echoFeedback must stay under 1");
                if (Synth.DrySec(d) + Synth.EchoTailSec(d) > 10f) r.Warnings.Add($"SoundTable.{d.id}: longer than 10 s");
            }
            foreach (var d in t.sounds)
                if (d != null && !string.IsNullOrEmpty(d.alsoPlay) && (!ids.Contains(d.alsoPlay) || d.alsoPlay == d.id))
                    r.Errors.Add($"SoundTable.{d.id}: alsoPlay '{d.alsoPlay}' is not another row");
            foreach (var id in SoundIds.Required)
                if (!ids.Contains(id)) r.Errors.Add($"SoundTable: no row '{id}' (the game plays it)");
            if (t.poolSize < 4) r.Errors.Add("SoundTable.poolSize: 4 or more");
            if (t.completeScale == null || t.completeScale.Length == 0) r.Errors.Add("SoundTable.completeScale: empty (30 §1-4)");
            if (t.bundleThresholds == null || t.bundleDegrees == null || t.bundleDegrees.Length < t.bundleThresholds.Length)
                r.Errors.Add("SoundTable.bundleDegrees: one degree per bundle threshold");
            if (t.rain.maxGrainsPerSec < 0f || t.rain.grainHzMin <= 0f || t.rain.grainHzMax < t.rain.grainHzMin) r.Errors.Add("SoundTable.rain: grain range or rate");
            if (t.bgm == null || t.bgm.Length == 0) r.Warnings.Add("SoundTable.bgm: no music draft");
            else
            {
                if (t.bgmDraft < 0 || t.bgmDraft > t.bgm.Length) r.Errors.Add($"SoundTable.bgmDraft: {t.bgmDraft} is not 0..{t.bgm.Length}");
                foreach (var b in t.bgm)
                {
                    if (b == null) continue;
                    if (b.chordRoots == null || b.chordRoots.Length == 0 || b.chordShape == null || b.chordShape.Length == 0)
                        r.Errors.Add($"SoundTable.bgm.{b.id}: chordRoots and chordShape need notes");
                    if (b.ringBrightness == null || b.ringBrightness.Length < 11)
                        r.Warnings.Add($"SoundTable.bgm.{b.id}: ringBrightness has fewer than 11 rings (the last entry holds)");
                    if (b.echoFeedback >= 1f) r.Errors.Add($"SoundTable.bgm.{b.id}: echoFeedback must stay under 1");
                }
            }
            return r;
        }

        public static ValidationReport ValidateTheme(UITheme t)
        {
            var r = new ValidationReport();
            if (t == null)
            {
                r.Errors.Add("UITheme: missing");
                return r;
            }
            if (t.fontRegular == null) r.Errors.Add("UITheme.fontRegular: no font file (Korean text would not show)");
            if (t.fontBold == null) r.Warnings.Add("UITheme.fontBold: no font file; the regular one is used for titles and values");
            if (t.textShader == null) r.Errors.Add("UITheme.textShader: not set (a build would not include the TextMeshPro shader)");
            if (t.panelMaterial == null) r.Errors.Add("UITheme.panelMaterial: not set (panels, buttons and bars would not be drawn)");
            if (t.treeIconMaterial == null) r.Errors.Add("UITheme.treeIconMaterial: not set (skill tree nodes would not be drawn)");
            if (t.tree.categoryColors == null || t.tree.categoryColors.Length < 5) r.Errors.Add("UITheme.tree.categoryColors: need one color per NodeCategory (5)");
            if (t.fontSamplingSize < 16 || t.fontPaddingPx < 1 || t.fontAtlasSize < 256)
                r.Errors.Add($"UITheme: font atlas settings too small (sampling {t.fontSamplingSize}, padding {t.fontPaddingPx}, atlas {t.fontAtlasSize})");
            foreach (var size in new[] { t.sizeDisplay, t.sizeTitle, t.sizeLarge, t.sizeBody, t.sizeSmall, t.sizeTiny })
                if (!(size > 0)) r.Errors.Add("UITheme: every type scale size must be above 0");
            if (t.directions == null || t.directions.Length == 0) r.Errors.Add("UITheme.directions: empty");
            else
            {
                if (t.direction < 0 || t.direction >= t.directions.Length)
                    r.Errors.Add($"UITheme.direction: {t.direction} is outside the {t.directions.Length} directions");
                var ids = new HashSet<string>();
                for (int i = 0; i < t.directions.Length; i++)
                {
                    var d = t.directions[i];
                    if (d == null || string.IsNullOrEmpty(d.id))
                    {
                        r.Errors.Add($"UITheme.directions[{i}]: no id");
                        continue;
                    }
                    if (!ids.Add(d.id)) r.Errors.Add($"UITheme.directions[{i}]: id '{d.id}' is used twice");
                    if (!UIStrings.Has(UIStrings.UiDirectionKey(d.id))) r.Errors.Add($"UITheme.directions[{i}]: UIStrings has no '{UIStrings.UiDirectionKey(d.id)}'");
                    if (d.panel == null || d.button == null || d.chip == null || d.bar == null || d.badge == null)
                        r.Errors.Add($"UITheme.directions[{i}] ('{d.id}'): a shape style is missing");
                }
            }
            if (!(t.timeLowAt >= 0 && t.timeLowAt < t.timeWarnAt && t.timeWarnAt <= 1))
                r.Errors.Add($"UITheme: need 0 <= timeLowAt ({t.timeLowAt}) < timeWarnAt ({t.timeWarnAt}) <= 1");
            if (t.incomeRollSec < 0 || t.rowStaggerSec < 0 || t.rowFadeSec < 0 || t.badgeFlashSec < 0 || t.buttonHoverSec < 0 || t.valuePopSec < 0)
                r.Errors.Add("UITheme: animation times must not be negative");
            if (!(t.resultRowHeightPx > 0) || !(t.resultIconPx > 0)) r.Errors.Add("UITheme: resultRowHeightPx and resultIconPx must be above 0");
            return r;
        }

        /// <summary>
        /// Presentation parameters (14): ranges that would break the shaders or the views. With the celestial table, also
        /// checks that there is a background palette for every central star stage.
        /// </summary>
        public static ValidationReport ValidateParams(GameParams p, CelestialTable c = null)
        {
            var r = new ValidationReport();
            if (p == null)
            {
                r.Errors.Add("GameParams is missing.");
                return r;
            }
            ValidateRunTime(p, r);
            ValidateRuleParams(p, r);
            ValidateExposure(p, r);
            ValidatePull(p, r);
            ValidateDustKinds(p, r);
            ValidateFragments(p, r);
            // 18 §A2: the pop, the stay in place and the flight to the vanishing point.
            if (p.planetPopDurationSec < 0 || p.planetHoldSec < 0) r.Errors.Add("GameParams: planetPopDurationSec and planetHoldSec must be >= 0.");
            if (!(p.planetDepartSec > 0)) r.Errors.Add("GameParams: planetDepartSec must be > 0.");
            if (p.planetAmbient < 0 || p.planetAmbient > 1) r.Errors.Add("GameParams: planetAmbient must be within 0..1.");
            if (!(p.planetLightZ >= 0)) r.Errors.Add("GameParams: planetLightZ must be >= 0.");
            if (!(p.planetDetailPx > 0)) r.Errors.Add("GameParams: planetDetailPx must be > 0.");
            if (p.planetAxisPitchDeg <= 1 || p.planetAxisPitchDeg >= 89) r.Errors.Add("GameParams: planetAxisPitchDeg must be within 1..89 (rings need a visible tilt).");
            if (!(p.galleryZoomMin > 0) || !(p.galleryZoomMax >= p.galleryZoomMin)) r.Errors.Add("GameParams: gallery zoom range is invalid.");
            if (p.effectIntensity < 0 || p.effectIntensity > 1) r.Errors.Add("GameParams: effectIntensity must be within 0..1.");
            ValidateLook("GameParams: formingClumpLook", p.formingClumpLook, r);
            if (!(p.formingClumpMinPx > 0) || !(p.formingClumpMaxPx >= p.formingClumpMinPx))
                r.Errors.Add("GameParams: formingClumpMinPx must be > 0 and formingClumpMaxPx >= formingClumpMinPx.");
            if (!(p.formingSizeLerpRate > 0)) r.Errors.Add("GameParams: formingSizeLerpRate must be > 0.");
            if (!(p.dustHaloPx > 0) || !(p.dustCorePx > 0) || p.dustCorePx > p.dustHaloPx)
                r.Errors.Add("GameParams: dust core and halo must be > 0 with the core inside the halo.");
            if (p.dustSizeJitter < 0 || p.dustSizeJitter >= 1 || p.dustBrightJitter < 0 || p.dustBrightJitter >= 1)
                r.Errors.Add("GameParams: dust jitter must be within 0..1 (exclusive).");
            if (!(p.dustStretchMax >= 1)) r.Errors.Add("GameParams: dustStretchMax must be >= 1.");
            if (!(p.dustStretchFullSpeedPx > p.driftSpeed)) r.Errors.Add("GameParams: dustStretchFullSpeedPx must be above driftSpeed.");

            if (p.palettes == null || p.palettes.Length == 0) r.Errors.Add("GameParams: palettes is empty (14 §6).");
            else
            {
                if (c != null)
                {
                    int stages = CentralStages(p, c);
                    if (p.palettes.Length < stages)
                        r.Errors.Add($"GameParams: {p.palettes.Length} palettes for {stages} central star stages (protostar + one per star tier + remnant, 15 §5).");
                }
                for (int i = 0; i < p.palettes.Length; i++)
                {
                    var pal = p.palettes[i];
                    if (pal == null)
                    {
                        r.Errors.Add($"GameParams: palettes[{i}] is missing.");
                        continue;
                    }
                    if (pal.glowStrength < 0 || !(pal.glowRadiusPx > 0)) r.Errors.Add($"GameParams: palettes[{i}] glow strength must be >= 0 and radius > 0.");
                    // 15 §3: dust takes a warm hue, background stars stay neutral, so the two never read alike.
                    if (!IsWarm(pal.dustA) || !IsWarm(pal.dustB)) r.Warnings.Add($"GameParams: palettes[{i}] dust colors should be warm (red above blue), unlike the neutral stars (15 §3).");
                    if (Chroma(pal.starTint) > 0.1f) r.Warnings.Add($"GameParams: palettes[{i}] starTint should be neutral white (15 §3).");
                }
            }
            if (!(p.paletteBlendSec > 0)) r.Errors.Add("GameParams: paletteBlendSec must be > 0.");
            if (!(p.bgStarLayerA.x >= 4) || !(p.bgStarLayerB.x >= 4)) r.Errors.Add("GameParams: background star cells must be >= 4 px.");
            if (p.bgStarLayerA.y < 0 || p.bgStarLayerA.y > 1 || p.bgStarLayerB.y < 0 || p.bgStarLayerB.y > 1)
                r.Errors.Add("GameParams: background star density must be within 0..1.");
            if (!(p.ignitionFirstSec > 0) || !(p.ignitionRepeatSec > 0)) r.Errors.Add("GameParams: ignition durations must be > 0.");
            if (p.ignitionRepeatRingStrength < 0) r.Errors.Add("GameParams: ignitionRepeatRingStrength must be >= 0.");
            if (p.ignitionFlashAlpha < 0 || p.ignitionFlashAlpha > 1 || p.ignitionRepeatFlashAlpha < 0 || p.ignitionRepeatFlashAlpha > 1)
                r.Errors.Add("GameParams: ignition flash alphas must be within 0..1.");
            if (!(p.ignitionFlashRiseSec > 0) || !(p.ignitionFlashRiseSec < p.ignitionRepeatSec))
                r.Errors.Add("GameParams: ignitionFlashRiseSec must be > 0 and shorter than ignitionRepeatSec.");
            ValidateFlashRule(p, r);
            if (p.dustOutsideDim < 0 || p.dustOutsideDim > 1) r.Errors.Add("GameParams: dustOutsideDim must be within 0..1.");
            if (!(p.dustDimEdgePx > 0) || !(p.dustHoldFadeSec > 0)) r.Errors.Add("GameParams: dustDimEdgePx and dustHoldFadeSec must be > 0.");
            if (!(p.dustStreakWidth > 0) || p.dustStreakWidth > 1) r.Errors.Add("GameParams: dustStreakWidth must be within 0..1 (0 excluded).");
            if (!(p.orbitBeltDotBrightness > 0)) r.Errors.Add("GameParams: orbitBeltDotBrightness must be > 0.");
            if (p.newTierStarPulseScale < 0) r.Errors.Add("GameParams: newTierStarPulseScale must be >= 0.");

            ValidateLook("GameParams: protostarLook", p.protostarLook, r);
            if (p.protostarLook != null && p.protostarLook.surface != SurfaceType.Star)
                r.Errors.Add("GameParams: protostarLook must be a Star look (14 §7).");
            if (p.starCorePx == null || p.starCorePx.Length == 0 || p.starGlowPx == null || p.starGlowPx.Length == 0)
                r.Errors.Add("GameParams: starCorePx and starGlowPx need one entry per central star stage.");
            else if (c != null)
            {
                int stages = CentralStages(p, c);
                if (p.starCorePx.Length < stages || p.starGlowPx.Length < stages)
                    r.Warnings.Add($"GameParams: starCorePx / starGlowPx have fewer than {stages} entries; later stages reuse the last one.");
            }
            if (!(p.skyStarScale > 0) || !(p.skyStarArea.z > p.skyStarArea.x) || !(p.skyStarArea.w > p.skyStarArea.y))
                r.Errors.Add("GameParams: skyStarScale must be > 0 and skyStarArea must have max > min.");
            if (!(p.newTierHighlightSec > 0) || p.newTierPulses < 1) r.Errors.Add("GameParams: newTierHighlightSec must be > 0 and newTierPulses >= 1.");
            ValidateEnding(p, r);
            return r;
        }

        /// <summary>26 §5.5: the overexposure measures, the early dust look and the gate ring.</summary>
        static void ValidateExposure(GameParams p, ValidationReport r)
        {
            if (p.dustDensityRef < 0) r.Errors.Add("GameParams.dustDensityRef must be >= 0 (0 = no density dimming).");
            if (!(p.dustDensityFloor > 0 && p.dustDensityFloor <= 1)) r.Errors.Add("GameParams.dustDensityFloor must be in (0, 1].");
            if (p.dustCenterDimRadii < 0 || p.dustCenterDim < 0 || p.dustCenterDim > 1) r.Errors.Add("GameParams.dustCenterDimRadii must be >= 0 and dustCenterDim in [0, 1].");
            if (p.exciteSizeFalloff < 0) r.Errors.Add("GameParams.exciteSizeFalloff must be >= 0.");
            if (!(p.dustBrightCap > 0 && p.dustBrightCap <= 2)) r.Errors.Add("GameParams.dustBrightCap must be in (0, 2] (the vertex color holds brightness / 2).");
            foreach (var arr in new[] { p.earlyDustSizeMult, p.earlyDustBrightMult })
                if (arr != null) foreach (var m in arr) if (!(m > 0)) r.Errors.Add("GameParams.earlyDust*Mult entries must be above 0.");
            if (p.gateRingStrength < 0 || p.gateRingWidthPx <= 0 || p.gateRingStartShare < 0) r.Errors.Add("GameParams.gateRing*: strength >= 0, width > 0, start share >= 0.");
        }

        /// <summary>
        /// 28 §2: the base run length is positive, and the K key's presets have display names (they used to be checked
        /// with the stamina presets).
        /// </summary>
        static void ValidateRunTime(GameParams p, ValidationReport r)
        {
            if (!(p.runTimeSec > 0)) r.Errors.Add("GameParams: runTimeSec must be > 0 (28 §2).");
            if (p.gravityRangePresets != null)
                foreach (var g in p.gravityRangePresets)
                    if (g != null && !UIStrings.Has(UIStrings.GravityPresetKey(g.id)))
                        r.Errors.Add($"UIStrings: missing key '{UIStrings.GravityPresetKey(g.id)}' (gravity range preset, 24 §23.2).");
        }

        /// <summary>
        /// Dust kinds (20 §4): entry 0 is the base dust, ids are unique and named, the chances cannot add up past 1, and
        /// size / acceleration still follow the mass (cube root and the −0.18 power) within the rounding of the spec table.
        /// </summary>
        static void ValidateDustKinds(GameParams p, ValidationReport r)
        {
            if (p.dustKinds == null || p.dustKinds.Length == 0)
            {
                r.Errors.Add("GameParams: dustKinds is empty; entry 0 is the base dust (20 §4).");
                return;
            }
            var ids = new HashSet<string>();
            double maxTotal = 0;
            for (int i = 0; i < p.dustKinds.Length; i++)
            {
                var k = p.dustKinds[i];
                string where = $"GameParams: dustKinds[{i}]";
                if (k == null)
                {
                    r.Errors.Add(where + " is missing.");
                    continue;
                }
                if (string.IsNullOrEmpty(k.id)) r.Errors.Add(where + " has no id.");
                else if (!ids.Add(k.id)) r.Errors.Add($"GameParams: dust kind id '{k.id}' appears twice.");
                else if (!UIStrings.Has(UIStrings.DustKindKey(k.id))) r.Errors.Add($"UIStrings: missing key '{UIStrings.DustKindKey(k.id)}' (dust kind, 20 §4).");
                if (!(k.mass > 0)) r.Errors.Add(where + " mass must be > 0.");
                if (!(k.sizeMult > 0) || !(k.accelMult > 0) || !(k.brightMult > 0))
                    r.Errors.Add(where + " sizeMult, accelMult and brightMult must be > 0.");
                if (k.baseChance < 0 || k.chancePerLevel < 0 || k.chanceMaxLevel < 0)
                    r.Errors.Add(where + " chances and level count must be >= 0.");
                if (i == 0)
                {
                    // The base dust is the reference: it is always in the field and never rolled for.
                    if (k.mass != 1 || k.sizeMult != 1 || k.accelMult != 1)
                        r.Errors.Add(where + " is the base dust and must have mass, sizeMult and accelMult 1 (20 §4).");
                    if (k.baseChance != 0 || k.chancePerLevel != 0)
                        r.Errors.Add(where + " is the base dust and takes whatever the other kinds leave, so its chances must be 0.");
                    if (k.shape != DustShape.Dot) r.Warnings.Add(where + " is the base dust and should be drawn as a dot.");
                    continue;
                }
                if (!(k.baseChance > 0)) r.Errors.Add(where + " needs a baseChance > 0, or unlocking it does nothing.");
                if (k.unlockRing < 1) r.Errors.Add(where + " needs the ring of its unlock node (20 §4).");
                if (!(k.mass > p.dustKinds[i - 1].mass)) r.Errors.Add(where + " mass must be above the kind before it.");
                maxTotal += k.MaxChance;
                // 20 §4: size is mass^(1/3), pull acceleration mass^(−0.18). The asset rounds them, so allow 5%.
                double size = Math.Pow(k.mass, 1.0 / 3.0), accel = Math.Pow(k.mass, -0.18);
                if (Math.Abs(k.sizeMult - size) > size * 0.05)
                    r.Warnings.Add(where + $" sizeMult {k.sizeMult} is not the cube root of the mass ({size:F2}).");
                if (Math.Abs(k.accelMult - accel) > accel * 0.05)
                    r.Warnings.Add(where + $" accelMult {k.accelMult} is not mass^-0.18 ({accel:F2}).");
            }
            if (maxTotal >= 1)
                r.Errors.Add($"GameParams: the dust kind chances add up to {maxTotal:P0} at full level; they must leave room for the base dust (20 §4).");
        }

        /// <summary>
        /// Dust pull shaping (20 §3): the force curve only makes sense when the full-strength ring is inside the gravity
        /// radius, the radius keeps a share of the pull, the weak band reaches outside it, and the tangential damping bites.
        /// Also the gravity source follow (22 §3).
        /// </summary>
        static void ValidatePull(GameParams p, ValidationReport r)
        {
            if (!(p.pullFullRatio > 0) || !(p.pullFullRatio < 1))
                r.Errors.Add("GameParams: pullFullRatio must be within 0..1 (both excluded); it is where the pull starts falling off.");
            if (!(p.pullEdgeShare > 0) || !(p.pullEdgeShare < 1))
                r.Errors.Add("GameParams: pullEdgeShare must be within 0..1 (both excluded); 0 brings back the hard edge of 18 §B.");
            if (!(p.pullOuterRatio > 1))
                r.Errors.Add("GameParams: pullOuterRatio must be > 1; the weak pull has to reach outside the gravity radius (20 §3).");
            if (!(p.captureAssistRatio >= 1))
                r.Errors.Add("GameParams: captureAssistRatio must be >= 1 (it is measured in capture radii).");
            if (!(p.tangentialKeepPerSec > 0) || !(p.tangentialKeepPerSec < 1))
                r.Errors.Add("GameParams: tangentialKeepPerSec must be within 0..1 (both excluded); 1 damps nothing, 0 kills the sideways speed.");
            ValidateVortexAndTrails(p, r);
            if (!(p.followSpeedPx > 0)) r.Errors.Add("GameParams: followSpeedPx must be > 0 (22 §3).");
            if (!p.followEnabled)
                r.Warnings.Add("GameParams: followEnabled is off; 22 §3 turned the gravity source follow on as a rule.");
            if (p.followDebugMults == null || p.followDebugMults.Length == 0)
                r.Errors.Add("GameParams: followDebugMults is empty (the debug key has nothing to cycle, 22 §3).");
            else
            {
                for (int i = 0; i < p.followDebugMults.Length; i++)
                    if (!(p.followDebugMults[i] > 0)) r.Errors.Add($"GameParams: followDebugMults[{i}] must be > 0.");
                if (p.followDebugMults[0] != 1)
                    r.Warnings.Add("GameParams: followDebugMults[0] should be 1, the effective speed itself (22 §3).");
            }
            if (!(p.followLineWidthPx > 0)) r.Errors.Add("GameParams: followLineWidthPx must be > 0.");
        }

        /// <summary>
        /// The widening world (22 §6), the vortex and the trails (22 §5), and the measurement values (22 §4). The
        /// sideways share of the pull has to leave the pull itself the larger part or the dust orbits forever, a ribbon
        /// needs at least two points, and a body needs a floor on its screen size.
        /// </summary>
        static void ValidateVortexAndTrails(GameParams p, ValidationReport r)
        {
            if (p.worldScalePerRing < 0)
                r.Errors.Add("GameParams: worldScalePerRing must be >= 0 (22 §6); 0 keeps the world one size.");
            else if (p.worldScalePerRing > 0.2)
                r.Warnings.Add($"GameParams: worldScalePerRing {p.worldScalePerRing} makes the last ring more than 3x wide; " +
                               "everything in the world would be a speck (22 §6).");
            if (!(p.worldExpandSec > 0)) r.Errors.Add("GameParams: worldExpandSec must be > 0 (22 §6); the world grows over time, not in one frame.");
            if (!(p.bodyMinScreenPx > 0)) r.Errors.Add("GameParams: bodyMinScreenPx must be > 0 (22 §6); it is the floor on a body's screen size.");
            if (p.vortexShare < 0) r.Errors.Add("GameParams: vortexShare must be >= 0 (22 §5); 0 is the straight pull of 20 §3.");
            else if (p.vortexShare >= 1)
                r.Errors.Add("GameParams: vortexShare must be < 1 (22 §5); at or above 1 the sideways push wins and dust orbits instead of falling in.");
            if (!(p.vortexTerminalPx > 0))
                r.Errors.Add("GameParams: vortexTerminalPx must be > 0 (22 §5); without a ceiling the swirl lets dust orbit for ever.");
            if (p.trailPoints < 2) r.Errors.Add("GameParams: trailPoints must be >= 2 (22 §5); one point is not a ribbon.");
            if (!(p.trailSampleSec > 0)) r.Errors.Add("GameParams: trailSampleSec must be > 0 (22 §5).");
            if (!(p.trailWidthShare > 0) || !(p.trailWidthShare <= 1))
                r.Errors.Add("GameParams: trailWidthShare must be within 0..1 (0 excluded); it is a share of the dust's drawn size (22 §5).");
            if (p.trailBudget < 0) r.Errors.Add("GameParams: trailBudget must be >= 0 (22 §5).");
            if (p.trailBudgetFadeShare < 0 || p.trailBudgetFadeShare > 1)
                r.Errors.Add("GameParams: trailBudgetFadeShare must be within 0..1; it is a share of trailBudget.");
            if (p.dustSpawnFadeSec < 0) r.Errors.Add("GameParams: dustSpawnFadeSec must be >= 0; 0 shows a new dust at once.");
            if (!(p.dustStreakExposureSec > 0))
                r.Errors.Add("GameParams: dustStreakExposureSec must be > 0 (22 §5); it is the shutter the motion smear stands for.");
            if (!(p.dustStretchMax >= 1))
                r.Errors.Add("GameParams: dustStretchMax must be >= 1; it is the ceiling on the smear, in multiples of the dust's own size.");
            if (!(p.maxReduction >= 0) || !(p.maxReduction < 1))
                r.Errors.Add("GameParams: maxReduction must be within 0..1 (1 excluded); at 1 the threshold_mult nodes could take " +
                             "the required mass down to 0 (24 §17.2).");
            if (!(p.dustCapCeiling > 0)) r.Errors.Add("GameParams: dustCapCeiling must be > 0 (22 §7).");
            if (p.bundleAt < 0) r.Errors.Add("GameParams: bundleAt must be >= 0 (24 §21.3); 0 switches bundles off.");
            if (p.endingBodies < 1) r.Errors.Add("GameParams: endingBodies must be >= 1 (1 = the first blue giant starts the ending).");
            if (p.bundleSizeGrowth < 0 || !(p.bundleSizeMax >= 1))
                r.Errors.Add("GameParams: bundleSizeGrowth must be >= 0 and bundleSizeMax >= 1 (24 §21.3); a bundle is never smaller than one body.");
            if (p.bundlePopMult < 0 || !(p.bundleLabelScale > 0))
                r.Errors.Add("GameParams: bundlePopMult must be >= 0 and bundleLabelScale > 0 (24 §21.3).");
            if (p.bundleAt > 0 && !(p.bodyMinIntervalSec > 0))
                r.Warnings.Add("GameParams: bundleAt is on but bodyMinIntervalSec is 0, so no mass is ever held back and nothing is bundled (24 §21.3).");
            if (p.dustMarginPx < 0) r.Errors.Add("GameParams: dustMarginPx must be >= 0; 0 keeps every dust on screen.");
            if (p.dustMarginCapShare < 0 || p.dustMarginCapShare > 0.5)
                r.Errors.Add("GameParams: dustMarginCapShare must be within 0..0.5; it is the share of the dust cap kept outside the screen.");
            if (p.dustRefillBoost < 0) r.Errors.Add("GameParams: dustRefillBoost must be >= 0; 0 switches the refill boost off.");
            if (p.dustMarginSpawnShare < 0 || p.dustMarginSpawnShare > 1)
                r.Errors.Add("GameParams: dustMarginSpawnShare must be within 0..1; it is a share of the spawn rate.");
            if (p.dustMarginPx > 0 && !(p.dustEdgePassSpeedPx > p.driftSpeed))
                r.Errors.Add($"GameParams: dustEdgePassSpeedPx {p.dustEdgePassSpeedPx} must be above driftSpeed {p.driftSpeed}, " +
                             "or the band outside the screen leaks in by drifting.");
            if (p.dustQualityShares == null || p.dustQualityShares.Length == 0)
                r.Errors.Add("GameParams: dustQualityShares is empty; the options screen needs at least the full-quality share (22 §7).");
            else
            {
                if (p.dustQualityShares[0] != 1)
                    r.Errors.Add("GameParams: dustQualityShares[0] must be 1, the effective cap itself (22 §7).");
                for (int i = 1; i < p.dustQualityShares.Length; i++)
                    if (!(p.dustQualityShares[i] > 0) || p.dustQualityShares[i] >= p.dustQualityShares[i - 1])
                        r.Errors.Add($"GameParams: dustQualityShares[{i}] must be above 0 and below the share before it (22 §7).");
            }
            if (p.perfBenchDustCounts == null || p.perfBenchDustCounts.Length == 0)
                r.Errors.Add("GameParams: perfBenchDustCounts is empty (the 22 §4 measurement has no run scene).");
            if (!(p.perfBenchSampleSec > 0)) r.Errors.Add("GameParams: perfBenchSampleSec must be > 0 (22 §4).");
            if (p.perfBenchWarmupSec < 0) r.Errors.Add("GameParams: perfBenchWarmupSec must be >= 0 (22 §4).");
            if (p.perfBenchSettleSec < 0) r.Errors.Add("GameParams: perfBenchSettleSec must be >= 0 (22 §4).");
        }

        /// <summary>
        /// 22 §7: the dust cap the last ring reaches has to stay inside dustCapCeiling, because that is what the renderers
        /// size their buffers for. Needs the node table and the tier count, so it is its own check.
        /// </summary>
        static void ValidateDustCapCeiling(GameParams p, CelestialTable c, NodeTable t, ValidationReport r)
        {
            if (c == null || t == null || !(p.dustCapCeiling > 0)) return;
            var m = new MetaState();
            foreach (var n in t.nodes)
            {
                if (n == null || !n.enabled) continue;
                m.SetLevel(n.id, n.maxLevel > 0 ? n.maxLevel : 1);
            }
            Shop.RecomputeUnlockedMaxTier(t, m);
            double cap = Stats.Compute(p, t, m).dustCap;
            if (cap > p.dustCapCeiling)
                r.Errors.Add($"GameParams: with every node bought the dust cap reaches {cap:F0}, past dustCapCeiling {p.dustCapCeiling} (22 §7). " +
                             "Either raise the ceiling after measuring again, or lower the cap nodes / worldScalePerRing.");
        }

        /// <summary>Fragments (20 §5): a fragment is worth part of its tier, comes from below the top tier and is drawn smaller.</summary>
        static void ValidateFragments(GameParams p, ValidationReport r)
        {
            if (!(p.fragmentSaleShare > 0) || !(p.fragmentSaleShare < 1))
                r.Errors.Add("GameParams: fragmentSaleShare must be within 0..1 (both excluded); a fragment is worth part of its tier (20 §5).");
            if (p.fragmentBaseOffset < 1)
                r.Errors.Add("GameParams: fragmentBaseOffset must be >= 1, or fragments would come from the top tier itself (20 §5).");
            if (!(p.fragmentScale > 0) || !(p.fragmentScale < 1))
                r.Errors.Add("GameParams: fragmentScale must be within 0..1 (both excluded); a fragment is smaller than its tier.");
            if (p.fragmentSpawnRadii < 0) r.Errors.Add("GameParams: fragmentSpawnRadii must be >= 0.");
        }

        /// <summary>
        /// Flash rule (15 §3): the shape is sane, and every flash's peak alpha is at most flashAlphaCap and its rise takes at
        /// least flashMinRiseSec.
        /// </summary>
        static void ValidateFlashRule(GameParams p, ValidationReport r)
        {
            if (!(p.flashAlphaCap > 0) || p.flashAlphaCap > 1) r.Errors.Add("GameParams: flashAlphaCap must be within 0..1 (0 excluded).");
            if (!(p.flashMinRiseSec > 0)) r.Errors.Add("GameParams: flashMinRiseSec must be > 0.");
            if (!(p.flashEdgeShare > 0) || !(p.flashEdgeShare < 1)) r.Errors.Add("GameParams: flashEdgeShare must be within 0..1 (both excluded).");
            if (!(p.flashRadiusPx > 0)) r.Errors.Add("GameParams: flashRadiusPx must be > 0.");
            foreach (var f in FlashPeaks(p))
                if (f.Value > p.flashAlphaCap) r.Errors.Add($"GameParams: {f.Key} {f.Value} is above flashAlphaCap {p.flashAlphaCap} (15 §3).");
            foreach (var f in FlashRises(p))
                if (f.Value < p.flashMinRiseSec) r.Errors.Add($"GameParams: {f.Key} {f.Value} is shorter than flashMinRiseSec {p.flashMinRiseSec} (15 §3).");
        }

        /// <summary>Peak alpha of every flash in the game, by field name.</summary>
        public static Dictionary<string, double> FlashPeaks(GameParams p) => new Dictionary<string, double>
        {
            { "ignitionFlashAlpha", p.ignitionFlashAlpha },
            { "ignitionRepeatFlashAlpha", p.ignitionRepeatFlashAlpha },
            { "resultIgnitionFlashAlpha", p.resultIgnitionFlashAlpha },
            { "supernovaFlashAlpha", p.supernovaFlashAlpha },
        };

        /// <summary>Rise time of every flash in the game, by field name (the result ignition shares ignitionFlashRiseSec).</summary>
        public static Dictionary<string, double> FlashRises(GameParams p) => new Dictionary<string, double>
        {
            { "ignitionFlashRiseSec", p.ignitionFlashRiseSec },
            { "supernovaFlashRiseSec", p.supernovaFlashRiseSec },
        };

        /// <summary>Central star / palette stages: protostar, one per star tier, and the remnant after the ending (15 §5).</summary>
        public static int CentralStages(GameParams p, CelestialTable c) => BackdropView.RemnantStage(c.MaxTier, p.orbitMaxTier) + 1;

        /// <summary>Ending (15 §4, §5): a timeline in order, positive durations and counts, a proper black hole look.</summary>
        static void ValidateEnding(GameParams p, ValidationReport r)
        {
            if (!(p.endingPullSec > 0) || !(p.endingFadeSec > 0)) r.Errors.Add("GameParams: endingPullSec and endingFadeSec must be > 0.");
            if (!(p.endingPullAccelPx > 0) || !(p.endingPullMaxSpeedPx > 0) || p.endingPullDamping < 0)
                r.Errors.Add("GameParams: the ending pull needs accel and top speed > 0 and damping >= 0.");
            if (p.endingFadeAlpha < 0 || p.endingFadeAlpha > 1) r.Errors.Add("GameParams: endingFadeAlpha must be within 0..1.");
            double[] times = { p.resultEntrySec, p.supernovaCalmEndSec, p.supernovaCollapseEndSec, p.supernovaBlastEndSec, p.supernovaShockEndSec, p.supernovaRemnantEndSec };
            for (int i = 1; i < times.Length; i++)
                if (!(times[i] > times[i - 1]))
                    r.Errors.Add("GameParams: the supernova timeline must increase: resultEntrySec < supernovaCalmEndSec < CollapseEnd < BlastEnd < ShockEnd < RemnantEnd.");
            if (!(p.supernovaShockEase > 0)) r.Errors.Add("GameParams: supernovaShockEase must be > 0.");
            if (!(p.supernovaShockEndPx > p.supernovaShockStartPx) || !(p.supernovaShockWidthPx > 0))
                r.Errors.Add("GameParams: the shock ring must grow (supernovaShockEndPx > supernovaShockStartPx) and have a width > 0.");
            if (p.supernovaShockMinIntensity < 0 || p.supernovaShockMinIntensity > 1) r.Errors.Add("GameParams: supernovaShockMinIntensity must be within 0..1.");
            if (!(p.supernovaFlashSec > p.supernovaFlashRiseSec)) r.Errors.Add("GameParams: supernovaFlashSec must be longer than supernovaFlashRiseSec.");
            if (p.supernovaDustPerPlanetMin < 1 || p.supernovaDustPerPlanetMax < p.supernovaDustPerPlanetMin || p.supernovaDustPerBeltDot < 0 || p.supernovaEjectaDust < 0)
                r.Errors.Add("GameParams: supernova dust counts are invalid (per planet 1 <= min <= max, others >= 0).");
            if (!(p.supernovaDustSpeedPx > 0) || !(p.supernovaDustDrag > 0) || p.remnantDriftSpeedPx < 0)
                r.Errors.Add("GameParams: supernova dust speed and drag must be > 0 and the drift speed >= 0.");
            if (!(p.creditLineSec > 0) || !(p.creditFadeSec > 0) || p.creditFadeSec * 2 > p.creditLineSec)
                r.Errors.Add("GameParams: creditLineSec must be > 0 and hold two creditFadeSec.");
            if (p.creditTitleFontSize < 1 || p.creditFontSize < 1 || p.continueFontSize < 1) r.Errors.Add("GameParams: credit and continue font sizes must be >= 1.");
            if (!(p.blackHoleFadeSec > 0) || !(p.remnantPaletteBlendSec > 0)) r.Errors.Add("GameParams: blackHoleFadeSec and remnantPaletteBlendSec must be > 0.");
            ValidateLook("GameParams: blackHoleLook", p.blackHoleLook, r);
            if (p.blackHoleLook != null && p.blackHoleLook.surface != SurfaceType.BlackHole)
                r.Errors.Add("GameParams: blackHoleLook must be a BlackHole look (15 §5).");
        }

        static bool IsWarm(UnityEngine.Color c) => c.r > c.b + 0.05f;

        static float Chroma(UnityEngine.Color c) => Math.Max(c.r, Math.Max(c.g, c.b)) - Math.Min(c.r, Math.Min(c.g, c.b));

        // Per node: unique id, known stat, string keys, sane cost curve, ring in range.
        static void ValidateNodes(CelestialTable c, NodeTable t, ValidationReport r)
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < t.nodes.Count; i++)
            {
                var n = t.nodes[i];
                if (n == null || string.IsNullOrEmpty(n.id))
                {
                    r.Errors.Add($"NodeTable: entry {i} has an empty id.");
                    continue;
                }
                if (!seen.Add(n.id)) r.Errors.Add($"NodeTable: duplicate id '{n.id}'.");
                if (n.minTier < 1 || n.minTier > c.MaxTier)
                    r.Errors.Add($"NodeTable: '{n.id}' minTier {n.minTier} is outside 1..{c.MaxTier}.");
                if (n.baseCost <= 0) r.Errors.Add($"NodeTable: '{n.id}' baseCost must be > 0.");
                if (n.growth <= 0) r.Errors.Add($"NodeTable: '{n.id}' growth must be > 0.");
                if (n.maxLevel < 0) r.Errors.Add($"NodeTable: '{n.id}' maxLevel must be >= 0.");

                if (n.kind == NodeKind.Stat)
                {
                    if (!StatIds.IsKnown(n.statId)) r.Errors.Add($"NodeTable: '{n.id}' has unknown statId '{n.statId}'.");
                    else if (StatIds.NeedsDustKind(n.statId) && string.IsNullOrEmpty(n.dustKindId))
                        r.Errors.Add($"NodeTable: '{n.id}' raises {n.statId} but names no dust kind (20 §4).");
                    else if (StatIds.NeedsAbility(n.statId) && string.IsNullOrEmpty(n.abilityId))
                        r.Errors.Add($"NodeTable: '{n.id}' raises {n.statId} but names no ability (24 §8).");
                    else
                    {
                        if (!UIStrings.Has(UIStrings.StatNameKey(n.statId))) r.Errors.Add($"UIStrings: missing key '{UIStrings.StatNameKey(n.statId)}'.");
                        if (!UIStrings.Has(UIStrings.StatEffectKey(n.statId))) r.Errors.Add($"UIStrings: missing key '{UIStrings.StatEffectKey(n.statId)}'.");
                    }
                    if (n.statId == StatIds.DustMass ? n.effectPerLevel <= 1 : n.effectPerLevel <= 0)
                        r.Errors.Add($"NodeTable: '{n.id}' effectPerLevel {n.effectPerLevel} has no effect.");
                    if (n.maxLevel == 0 && n.minTier != c.MaxTier)
                        r.Warnings.Add($"NodeTable: '{n.id}' has unlimited levels outside the last ring ({c.MaxTier}).");
                    if (n.maxLevel == 0 && n.statId == StatIds.AbilityRange)
                        r.Errors.Add($"NodeTable: '{n.id}' raises {n.statId} without a maximum level; the last level is what reaches the whole screen (24 §16.1).");
                }
            }
        }

        /// <summary>29 §5: the rule numbers. Only what would break a rule is an error; the values are the balance pass's.</summary>
        static void ValidateRuleParams(GameParams p, ValidationReport r)
        {
            var q = p.rules;
            if (q == null)
            {
                r.Errors.Add("GameParams.rules is missing (29 §5).");
                return;
            }
            if (q.graceSecPerLevel < 0 || q.completeTimeSec < 0 || q.completeTimeMaxSec < 0 || q.crystalTimeSec < 0 || q.crystalTimeMaxSec < 0 || q.lingerSec < 0)
                r.Errors.Add("GameParams.rules: seconds must be >= 0.");
            if (q.rushLastSec < 0 || q.rushIncomeMult < 1) r.Errors.Add("GameParams.rules: rushLastSec >= 0 and rushIncomeMult >= 1 (T3).");
            if (q.fullStartShare == null || q.fullStartShare.Length == 0) r.Errors.Add("GameParams.rules.fullStartShare: needs one share per D1 level.");
            else foreach (var s in q.fullStartShare) if (s < 0 || s > 1) r.Errors.Add("GameParams.rules.fullStartShare: shares are 0..1 of the dust cap (D1).");
            if (q.goldChancePerLevel < 0 || q.goldChancePerLevel > 0.2 || q.goldMassMult < 1)
                r.Errors.Add("GameParams.rules: goldChancePerLevel within 0..0.2 and goldMassMult >= 1 (D4).");
            if (q.goldTwinkleHz < 0 || q.goldTwinkleDepth < 0 || q.goldTwinkleDepth > 1)
                r.Errors.Add("GameParams.rules: goldTwinkleHz >= 0 and goldTwinkleDepth within 0..1 (D4).");
            if (q.splitFlashMaxPerSec < 0) r.Errors.Add("GameParams.rules.splitFlashMaxPerSec must be >= 0 (0 = no limit, D2).");
            if (q.deepHoldStartSec < 0 || q.deepHoldRampSec < 0 || q.deepHoldMax < 0) r.Errors.Add("GameParams.rules: G1 values must be >= 0.");
            if (q.stillSpeedPx < 0 || q.stillPullMult < 1) r.Errors.Add("GameParams.rules: stillSpeedPx >= 0 and stillPullMult >= 1 (G3).");
            if (q.chainWindowSec <= 0 || q.chainStep < 0 || q.chainMax < 0) r.Errors.Add("GameParams.rules: chainWindowSec > 0, chainStep and chainMax >= 0 (C1).");
            if (q.everyNth == null || q.everyNth.Length == 0) r.Errors.Add("GameParams.rules.everyNth: needs one n per C2 level.");
            else foreach (var n in q.everyNth) if (n < 2) r.Errors.Add("GameParams.rules.everyNth: every n must be >= 2 (C2).");
            if (q.nthMult < 1) r.Errors.Add("GameParams.rules.nthMult must be >= 1 (C2).");
            if (q.startRushSec < 0 || q.startRushMult < 1) r.Errors.Add("GameParams.rules: startRushSec >= 0 and startRushMult >= 1 (C3).");
            if (q.splitChancePerLevel == null || q.splitChancePerLevel.Length == 0) r.Errors.Add("GameParams.rules.splitChancePerLevel: needs one chance per D2 level.");
            else foreach (var c in q.splitChancePerLevel) if (c < 0 || c > 1) r.Errors.Add("GameParams.rules.splitChancePerLevel: chances are 0..1 (D2).");
            if (q.splitPieces < 2 || q.splitPieceMassShare <= 0 || q.splitPieceSize <= 0 || q.splitKickPx < 0 || q.splitFlashSec < 0)
                r.Errors.Add("GameParams.rules: D2 needs splitPieces >= 2, splitPieceMassShare and splitPieceSize > 0, splitKickPx and splitFlashSec >= 0.");
            if (q.pulseEverySec == null || q.pulseEverySec.Length == 0) r.Errors.Add("GameParams.rules.pulseEverySec: needs one interval per D5 level.");
            else foreach (var e in q.pulseEverySec) if (e <= q.pulseSec) r.Errors.Add("GameParams.rules.pulseEverySec: every interval must be longer than pulseSec (D5).");
            if (q.pulseSec <= 0 || q.pulseSpawnMult < 1 || q.pulseInflowSpeedPx < 0 || q.pulseNebulaBoost < 0)
                r.Errors.Add("GameParams.rules: pulseSec > 0, pulseSpawnMult >= 1, pulseInflowSpeedPx and pulseNebulaBoost >= 0 (D5).");
            if (q.aftermathSec < 0 || q.aftermathSpawnMult < 1) r.Errors.Add("GameParams.rules: aftermathSec >= 0 and aftermathSpawnMult >= 1 (A5).");
            if (q.bundleAtCutPerLevel < 0) r.Errors.Add("GameParams.rules.bundleAtCutPerLevel must be >= 0 (C4).");
            if (q.resonanceChargeShare < 0 || q.resonanceChargeShare > 1 || q.buffChargeMult < 1)
                r.Errors.Add("GameParams.rules: resonanceChargeShare within 0..1 and buffChargeMult >= 1 (A1, A2).");
        }

        // 29 §5: a rule node names its rule, which has a name and a line in UIStrings, and has a level cap.
        static void ValidateRules(NodeTable t, ValidationReport r)
        {
            var seen = new HashSet<string>();
            foreach (var n in t.nodes)
            {
                if (n == null || !n.IsRule) continue;
                if (string.IsNullOrEmpty(n.ruleId)) { r.Errors.Add($"NodeTable: rule node '{n.id}' has no ruleId."); continue; }
                if (!seen.Add(n.ruleId)) r.Errors.Add($"NodeTable: rule '{n.ruleId}' has more than one node.");
                if (!UIStrings.Has(UIStrings.RuleNameKey(n.ruleId))) r.Errors.Add($"UIStrings: missing key '{UIStrings.RuleNameKey(n.ruleId)}'.");
                if (!UIStrings.Has(UIStrings.RuleEffectKey(n.ruleId))) r.Errors.Add($"UIStrings: missing key '{UIStrings.RuleEffectKey(n.ruleId)}'.");
                if (n.maxLevel < 1) r.Errors.Add($"NodeTable: rule node '{n.id}' needs a level cap (29 §5: ×1 to ×3).");
            }
        }

        // Gates: exactly one per tier 2..N, tier exists, one level.
        static void ValidateGates(CelestialTable c, NodeTable t, ValidationReport r)
        {
            var gateTiers = new HashSet<int>();
            foreach (var n in t.nodes)
            {
                if (n == null || !n.IsGate) continue;
                if (c.Get(n.tier) == null) r.Errors.Add($"NodeTable: gate '{n.id}' unlocks tier {n.tier}, which does not exist.");
                else if (n.tier <= 1) r.Errors.Add($"NodeTable: gate '{n.id}' unlocks tier {n.tier}; tier 1 is always unlocked.");
                if (!gateTiers.Add(n.tier)) r.Errors.Add($"NodeTable: more than one gate unlocks tier {n.tier}.");
                if (n.maxLevel != 1) r.Errors.Add($"NodeTable: gate '{n.id}' must have maxLevel 1.");
            }
            for (int i = 0; i < c.tiers.Count; i++)
            {
                int tier = c.tiers[i].tier;
                if (tier > 1 && !gateTiers.Contains(tier))
                    r.Errors.Add($"NodeTable: tier {tier} has no gate; gates are sequential, so tiers from {tier} up are unreachable.");
            }
        }

        // Prereqs exist, no cycles, every node reachable from the center; disabled nodes that cut a path are warned about.
        static void ValidateGraph(NodeTable t, ValidationReport r)
        {
            var ids = new HashSet<string>();
            foreach (var n in t.nodes) if (n != null && !string.IsNullOrEmpty(n.id)) ids.Add(n.id);

            foreach (var n in t.nodes)
            {
                if (n?.prereqs == null) continue;
                foreach (var p in n.prereqs)
                {
                    if (!ids.Contains(p)) r.Errors.Add($"NodeTable: '{n.id}' has prereq '{p}', which does not exist.");
                    else if (p == n.id) r.Errors.Add($"NodeTable: '{n.id}' lists itself as a prereq.");
                    else if (t.Get(p) != null && t.Get(p).minTier > n.minTier)
                        r.Errors.Add($"NodeTable: '{n.id}' (ring {n.minTier}) needs '{p}' of a later ring ({t.Get(p).minTier}).");
                }
            }

            foreach (var cycle in FindCycles(t)) r.Errors.Add("NodeTable: prereq cycle " + cycle + ".");

            var reachable = Reachable(t, false);
            var reachableEnabled = Reachable(t, true);
            foreach (var n in t.nodes)
            {
                if (n == null || string.IsNullOrEmpty(n.id)) continue;
                if (!reachable.Contains(n.id)) r.Errors.Add($"NodeTable: '{n.id}' cannot be reached from the center.");
                else if (n.enabled && !reachableEnabled.Contains(n.id))
                    r.Warnings.Add($"NodeTable: '{n.id}' is only reachable through disabled nodes ({string.Join(", ", n.prereqs)}).");
            }
        }

        /// <summary>Any-of reachability: a node is reachable when it has no prereqs or one of its prereqs is reachable.</summary>
        static HashSet<string> Reachable(NodeTable t, bool enabledOnly)
        {
            var reached = new HashSet<string>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var n in t.nodes)
                {
                    if (n == null || string.IsNullOrEmpty(n.id) || reached.Contains(n.id)) continue;
                    if (enabledOnly && !n.enabled) continue;
                    bool ok = n.prereqs == null || n.prereqs.Count == 0;
                    if (!ok)
                        foreach (var p in n.prereqs)
                            if (reached.Contains(p)) { ok = true; break; }
                    if (!ok) continue;
                    reached.Add(n.id);
                    changed = true;
                }
            }
            return reached;
        }

        static List<string> FindCycles(NodeTable t)
        {
            var cycles = new List<string>();
            var state = new Dictionary<string, int>(); // 0 new, 1 on stack, 2 done
            var stack = new List<string>();
            foreach (var n in t.nodes)
                if (n != null && !string.IsNullOrEmpty(n.id)) Visit(t, n.id, state, stack, cycles);
            return cycles;
        }

        static void Visit(NodeTable t, string id, Dictionary<string, int> state, List<string> stack, List<string> cycles)
        {
            state.TryGetValue(id, out int s);
            if (s == 2) return;
            if (s == 1)
            {
                int start = stack.IndexOf(id);
                cycles.Add(string.Join(" → ", stack.GetRange(start, stack.Count - start)) + " → " + id);
                return;
            }
            var n = t.Get(id);
            if (n == null) return;
            state[id] = 1;
            stack.Add(id);
            if (n.prereqs != null)
                foreach (var p in n.prereqs) Visit(t, p, state, stack, cycles);
            stack.RemoveAt(stack.Count - 1);
            state[id] = 2;
        }

        // Same ring, angles closer than MinAngleGapDeg: the tree view would draw them on top of each other.
        static void ValidateAngles(NodeTable t, ValidationReport r)
        {
            for (int i = 0; i < t.nodes.Count; i++)
            for (int j = i + 1; j < t.nodes.Count; j++)
            {
                var a = t.nodes[i];
                var b = t.nodes[j];
                if (a == null || b == null || a.minTier != b.minTier) continue;
                // 29 §3.5: two nodes of one ring set apart in radius do not overlap.
                if (Math.Abs(a.radiusOffset - b.radiusOffset) >= 0.3f) continue;
                float d = Math.Abs(a.angleDeg - b.angleDeg) % 360f;
                if (d > 180f) d = 360f - d;
                if (d < MinAngleGapDeg)
                    r.Errors.Add($"NodeTable: '{a.id}' and '{b.id}' overlap on ring {a.minTier} ({a.angleDeg}° / {b.angleDeg}°).");
            }
        }

        static void ValidateRingCostMult(CelestialTable c, NodeTable t, ValidationReport r)
        {
            int rings = c.MaxTier + 1;
            if (t.ringCostMult == null || t.ringCostMult.Length < rings)
                r.Warnings.Add($"NodeTable: ringCostMult has {(t.ringCostMult == null ? 0 : t.ringCostMult.Length)} entries, expected {rings} (missing rings count as 1).");
            if (t.ringCostMult != null)
                for (int i = 0; i < t.ringCostMult.Length; i++)
                    if (t.ringCostMult[i] <= 0) r.Errors.Add($"NodeTable: ringCostMult[{i}] must be > 0.");
        }
    }
}
