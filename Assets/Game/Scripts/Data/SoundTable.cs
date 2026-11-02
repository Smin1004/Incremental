using System;
using System.Collections.Generic;
using UnityEngine;

namespace Incremental
{
    /// <summary>The oscillator of a synthesized sound (30 §1).</summary>
    public enum Wave { Sine, Triangle, Saw, Square, Noise }

    /// <summary>The mixer group a sound plays in (30 §5). UI sounds follow the effects slider times SoundTable.uiGain.</summary>
    public enum SoundGroup { Sfx, Ui }

    /// <summary>
    /// One short sound (30 §1-2): a row of the sound table, baked into an AudioClip when the game starts. Everything
    /// the synthesizer needs is here; the code only decides when it plays and at which pitch.
    /// </summary>
    [Serializable]
    public sealed class SoundDef
    {
        [Tooltip("Stable key the game plays it by (SoundIds).")]
        public string id = string.Empty;
        [Tooltip("What it should sound like, for the sound board and the report.")]
        public string note = string.Empty;
        public SoundGroup group = SoundGroup.Sfx;

        [Header("Tone")]
        public Wave wave = Wave.Sine;
        [Tooltip("Pitch of the first note, Hz.")]
        public float freqHz = 440f;
        [Tooltip("The pitch slides to freqHz × this (1 = no slide).")]
        public float glideToRatio = 1f;
        [Tooltip("Seconds the slide takes; 0 = over the whole sound.")]
        public float glideSec;
        [Tooltip("Notes in semitones over freqHz, played together (a chord) or one after another (arpStepSec > 0). Empty = one note.")]
        public float[] chordSemis = new float[0];
        [Tooltip("Seconds between the notes of chordSemis; 0 = all at once.")]
        public float arpStepSec;
        [Tooltip("Partials as frequency ratios (1, 2.76, 5.4 … is a bell). Empty = the wave alone.")]
        public float[] partialRatios = new float[0];
        [Tooltip("Gain of each partial (missing entries = 1 / index).")]
        public float[] partialGains = new float[0];
        [Tooltip("The higher partials die faster: partial k decays by exp(-t × this × k).")]
        public float partialDamp;
        [Tooltip("A second oscillator this many cents apart (0 = none), for width.")]
        public float detuneCents;
        [Tooltip("Share of white noise mixed in, 0..1.")]
        [Range(0f, 1f)] public float noiseMix;

        [Header("Envelope (seconds)")]
        public float attackSec = 0.005f;
        public float decaySec = 0.1f;
        [Range(0f, 1f)] public float sustain = 0.5f;
        [Tooltip("How long the note is held before the release starts.")]
        public float durationSec = 0.2f;
        public float releaseSec = 0.2f;

        [Header("Filter (Hz, 0 = off)")]
        public float lowpassHz;
        [Tooltip("The low-pass cutoff slides to this over the sound (0 = it stays).")]
        public float lowpassEndHz;
        public float highpassHz;

        [Header("Echo")]
        public float echoSec;
        [Range(0f, 0.95f)] public float echoFeedback;
        [Range(0f, 1f)] public float echoMix;

        [Header("Playback")]
        [Tooltip("Loudness 0..1. The clip is baked at full scale and this is applied when it plays, so it can be tuned live.")]
        [Range(0f, 1f)] public float volume = 0.5f;
        [Tooltip("Random pitch ± this many semitones per play.")]
        public float pitchJitterSemis;
        [Tooltip("Copies of this sound that may ring at once; the oldest is cut for a new one.")]
        public int voices = 2;
        [Tooltip("Plays per second at most (30 §1-3); one asked for sooner is dropped.")]
        public float perSecond = 10f;
        [Tooltip("How far the background music dips while it plays, 0..1 (30 §1-5).")]
        [Range(0f, 1f)] public float duck;
        [Tooltip("Seconds the dip is held.")]
        public float duckHoldSec;
        [Tooltip("Id of another sound started with this one (a layer), or empty.")]
        public string alsoPlay = string.Empty;
    }

    /// <summary>
    /// A drone synthesized live (30 §2: the hold, the black hole): two detuned saws and a sine an octave down, through a
    /// low-pass. The pitch and the cutoff move between their low and high values with a 0..1 progress.
    /// </summary>
    [Serializable]
    public sealed class DroneParams
    {
        public float baseHz = 55f;
        [Tooltip("At progress 1 the pitch is baseHz × this.")]
        public float topRatio = 1.5f;
        [Tooltip("Semitones added per tier the held mass has reached.")]
        public float semisPerTier;
        public float detuneCents = 8f;
        [Range(0f, 1f)] public float subMix = 0.5f;
        public float lowpassLoHz = 200f;
        public float lowpassHiHz = 1200f;
        [Range(0f, 1f)] public float gain = 0.2f;
        public float attackSec = 0.3f;
        public float releaseSec = 0.4f;
        [Tooltip("Slow wobble of the pitch: rate (Hz) and depth (share of the pitch).")]
        public float lfoHz;
        public float lfoDepth;
    }

    /// <summary>
    /// 30 §2 먼지 흡수: thin sparkle ticks whose density follows the dust captured per second, like rain. Synthesized
    /// live, so ten thousand captures a second are one sound and not ten thousand.
    /// </summary>
    [Serializable]
    public sealed class RainParams
    {
        public float grainHzMin = 2500f;
        public float grainHzMax = 7000f;
        [Tooltip("Decay time of one tick.")]
        public float grainSec = 0.025f;
        [Tooltip("Ticks per second at most.")]
        public float maxGrainsPerSec = 120f;
        [Tooltip("Captures per second that give half of maxGrainsPerSec (the curve flattens above it).")]
        public float capturedForHalf = 300f;
        [Tooltip("Gain at a trickle and at full density.")]
        [Range(0f, 1f)] public float gainLo = 0.05f;
        [Range(0f, 1f)] public float gainHi = 0.12f;
        [Tooltip("Seconds the captured-per-second reading is smoothed over.")]
        public float smoothingSec = 0.25f;
        public float highpassHz = 1500f;
    }

    /// <summary>
    /// 30 §3 (가): one draft of the background music, synthesized live. Three layers: a low drone, slow chords and high
    /// sparkles. Each layer comes in from a ring, and the ring sets how bright the chords are (30 A4).
    /// </summary>
    [Serializable]
    public sealed class BgmParams
    {
        public string id = string.Empty;
        public string note = string.Empty;
        [Range(0f, 1f)] public float gain = 0.25f;
        [Tooltip("The key: every note is a number of semitones over this.")]
        public float rootHz = 65.41f;

        [Header("Drone")]
        [Range(0f, 1f)] public float droneGain = 0.5f;
        public float droneLowpassHz = 300f;
        public int droneFromRing = 1;

        [Header("Chords")]
        [Range(0f, 1f)] public float chordGain = 0.4f;
        public Wave chordWave = Wave.Triangle;
        public float chordSec = 8f;
        public float chordFadeSec = 3f;
        [Tooltip("Root of each chord in turn, semitones over rootHz.")]
        public float[] chordRoots = { 12f, 9f, 5f, 2f };
        [Tooltip("The voicing, semitones over each chord root.")]
        public float[] chordShape = { 0f, 7f, 14f };
        public float chordDetuneCents = 6f;
        public float chordLowpassHz = 900f;
        public int chordFromRing = 1;

        [Header("Sparkles")]
        [Range(0f, 1f)] public float sparkleGain;
        public float sparklePerSec = 0.6f;
        [Tooltip("Semitones over rootHz of the lowest sparkle; each one adds up to an octave and a scale note.")]
        public float sparkleSemis = 48f;
        public float sparkleDecaySec = 1.2f;
        public int sparkleFromRing = 1;

        [Header("Space")]
        public float echoSec = 0.45f;
        [Range(0f, 0.95f)] public float echoFeedback = 0.5f;
        [Range(0f, 1f)] public float echoMix = 0.35f;
        [Tooltip("The right channel's echo time is echoSec × this, for width.")]
        public float echoStereoRatio = 1.33f;

        [Header("Rings")]
        [Tooltip("Low-pass of the chords × this, one entry per ring (1..11); the last entry holds past it.")]
        public float[] ringBrightness = { 0.6f, 0.65f, 0.7f, 0.8f, 0.9f, 1f, 1.1f, 1.25f, 1.4f, 1.6f, 1.8f };
    }

    /// <summary>
    /// 30 §1-2: every sound of the game as data, the way AbilityTable holds the abilities. The field initializers are
    /// the seed (Validate Data warns where the asset has been tuned away from them).
    /// </summary>
    [CreateAssetMenu(menuName = "Incremental/Sound Table", fileName = "SoundTable")]
    public sealed class SoundTable : ScriptableObject
    {
        [Header("Mixer (30 §5)")]
        [Range(0f, 1f)] public float masterGain = 0.8f;
        [Range(0f, 1f)] public float sfxGain = 1f;
        [Range(0f, 1f)] public float uiGain = 0.8f;
        [Range(0f, 1f)] public float bgmGain = 1f;
        [Tooltip("How fast the music dips under a loud sound, and how fast it comes back (seconds).")]
        public float duckAttackSec = 0.08f;
        public float duckReleaseSec = 1.2f;
        [Tooltip("AudioSources for the short sounds; a new sound takes the one that has rung longest when all are busy.")]
        public int poolSize = 24;
        [Tooltip("Writes a [Sound] console line for each play.")]
        public bool logPlays;

        [Header("Body completion (30 §1-4)")]
        [Tooltip("The scale the completion notes are picked from, semitones within an octave (5 notes = pentatonic).")]
        public float[] completeScale = { 0f, 2f, 4f, 7f, 9f };
        [Tooltip("Scale degree of a tier 1 body (0 = SoundDef.freqHz, 5 = an octave up with a 5-note scale).")]
        public int completeTopDegree = 5;
        [Tooltip("Degrees down per tier, so higher tiers ring lower and, at the slower pitch, longer.")]
        public float completeDegreesPerTier = 1f;
        [Tooltip("Each completion adds 0..this degrees at random, so a run of them is a melody and not one note.")]
        public int completeDegreeSpread = 2;
        [Tooltip("Loudness × (1 + this × (tier − 1)): the rare big bodies are louder (30 §1-5).")]
        public float completeVolumePerTier = 0.06f;
        [Tooltip("x N bundles: from each count on, one more chord note (30 §2: x3 / x10 / x30).")]
        public float[] bundleThresholds = { 3f, 10f, 30f };
        [Tooltip("Scale degrees of those chord notes over the body's own note.")]
        public int[] bundleDegrees = { 2, 4, 7 };
        [Tooltip("Seconds between the chord notes as they stack up.")]
        public float bundleArpSec = 0.06f;

        [Header("Run clock (30 §2 시작·막판 러시)")]
        [Tooltip("The last this many seconds of a run beat once a second.")]
        public float lastPulseSec = 10f;
        [Tooltip("Semitones the beat climbs from the first to the last second.")]
        public float lastPulseRise = 5f;

        [Header("Result income roll (30 §2)")]
        public float rollTicksPerSec = 16f;
        [Tooltip("Semitones the ticks climb over the roll.")]
        public float rollPitchRise = 7f;
        [Tooltip("When the visual roll is instant (effect intensity 0), the ticks still run this long.")]
        public float rollMinSec = 0.3f;

        [Header("Node purchase (30 §2)")]
        public float buyPitchPerLevel = 1f;
        public float buyPitchMax = 12f;

        [Header("Live sounds")]
        public DroneParams holdDrone = new DroneParams
        {
            baseHz = 55f, topRatio = 2f, semisPerTier = 0.5f, detuneCents = 9f, subMix = 0.55f,
            lowpassLoHz = 160f, lowpassHiHz = 1400f, gain = 0.14f, attackSec = 0.25f, releaseSec = 0.35f,
        };
        public DroneParams blackHoleDrone = new DroneParams
        {
            baseHz = 36.7f, topRatio = 1f, detuneCents = 14f, subMix = 0.7f,
            lowpassLoHz = 220f, lowpassHiHz = 220f, gain = 0.3f, attackSec = 0.4f, releaseSec = 0.3f, lfoHz = 0.35f, lfoDepth = 0.015f,
        };
        public RainParams rain = new RainParams();
        [Tooltip("Black hole drone: how far the music dips while it lasts.")]
        [Range(0f, 1f)] public float blackHoleDuck = 0.7f;

        [Header("Background music (30 §3 (가))")]
        [Tooltip("The draft a launch starts with: 1, 2, or 0 for none. The debug key I cycles them.")]
        public int bgmDraft = 1;
        [Tooltip("Seconds of the fade when the draft changes.")]
        public float bgmSwitchFadeSec = 0.4f;
        public BgmParams[] bgm =
        {
            new BgmParams
            {
                id = "draft1", note = "낮은 드론 + 느린 화음. 링 4부터 화음, 링 8부터 아주 작은 반짝임", gain = 0.3f, rootHz = 65.41f,
                droneGain = 0.55f, droneLowpassHz = 260f, droneFromRing = 1,
                chordGain = 0.35f, chordWave = Wave.Triangle, chordSec = 10f, chordFadeSec = 4f,
                chordRoots = new[] { 12f, 9f, 5f, 7f }, chordShape = new[] { 0f, 7f, 14f }, chordDetuneCents = 5f, chordLowpassHz = 700f, chordFromRing = 4,
                sparkleGain = 0.08f, sparklePerSec = 0.25f, sparkleSemis = 48f, sparkleDecaySec = 1.6f, sparkleFromRing = 8,
                echoSec = 0.6f, echoFeedback = 0.55f, echoMix = 0.3f, echoStereoRatio = 1.33f,
                ringBrightness = new[] { 0.6f, 0.65f, 0.7f, 0.8f, 0.9f, 1f, 1.1f, 1.25f, 1.4f, 1.6f, 1.8f },
            },
            new BgmParams
            {
                id = "draft2", note = "패드 + 높은 반짝임. 링 6부터 낮은 드론", gain = 0.3f, rootHz = 65.41f,
                droneGain = 0.3f, droneLowpassHz = 220f, droneFromRing = 6,
                chordGain = 0.45f, chordWave = Wave.Saw, chordSec = 7f, chordFadeSec = 3f,
                chordRoots = new[] { 12f, 17f, 9f, 14f }, chordShape = new[] { 0f, 4f, 7f, 14f }, chordDetuneCents = 12f, chordLowpassHz = 650f, chordFromRing = 1,
                sparkleGain = 0.22f, sparklePerSec = 1.4f, sparkleSemis = 48f, sparkleDecaySec = 0.9f, sparkleFromRing = 1,
                echoSec = 0.42f, echoFeedback = 0.6f, echoMix = 0.4f, echoStereoRatio = 1.4f,
                ringBrightness = new[] { 0.55f, 0.6f, 0.7f, 0.75f, 0.85f, 0.95f, 1.05f, 1.2f, 1.35f, 1.5f, 1.7f },
            },
        };

        [Header("Short sounds (30 §2)")]
        public List<SoundDef> sounds = new List<SoundDef>
        {
            new SoundDef
            {
                id = SoundIds.HoldStart, note = "홀드 시작: 낮은 \"웅\" 한 번", wave = Wave.Sine, freqHz = 82f, glideToRatio = 0.75f, glideSec = 0.35f,
                partialRatios = new[] { 1f, 2f, 3f }, partialGains = new[] { 1f, 0.35f, 0.12f }, partialDamp = 6f,
                attackSec = 0.02f, decaySec = 0.18f, sustain = 0.3f, durationSec = 0.2f, releaseSec = 0.3f, lowpassHz = 900f,
                volume = 0.35f, pitchJitterSemis = 0.3f, voices = 2, perSecond = 4f,
            },
            new SoundDef
            {
                id = SoundIds.Complete, note = "천체 완성: 짧은 종소리, 5음 음계. 티어가 높을수록 낮고 길게", wave = Wave.Sine, freqHz = 523.25f,
                partialRatios = new[] { 1f, 2f, 2.76f, 5.4f }, partialGains = new[] { 1f, 0.3f, 0.25f, 0.1f }, partialDamp = 3f,
                attackSec = 0.003f, decaySec = 0.5f, sustain = 0f, durationSec = 0.5f, releaseSec = 0.6f,
                echoSec = 0.28f, echoFeedback = 0.35f, echoMix = 0.25f,
                volume = 0.32f, voices = 6, perSecond = 6f,
            },
            new SoundDef
            {
                id = SoundIds.Bundle, note = "×N 묶음: 완성음 위에 쌓이는 화음 음 하나", wave = Wave.Triangle, freqHz = 523.25f,
                partialRatios = new[] { 1f, 2f, 3f }, partialGains = new[] { 1f, 0.25f, 0.1f }, partialDamp = 2f,
                attackSec = 0.01f, decaySec = 0.6f, sustain = 0.1f, durationSec = 0.6f, releaseSec = 0.8f,
                echoSec = 0.3f, echoFeedback = 0.4f, echoMix = 0.3f,
                volume = 0.22f, voices = 6, perSecond = 20f, duck = 0.25f, duckHoldSec = 0.5f,
            },
            new SoundDef
            {
                id = SoundIds.CrystalTake, note = "결정 획득: 올라가는 아르페지오", wave = Wave.Sine, freqHz = 1046.5f,
                chordSemis = new[] { 0f, 4f, 7f, 12f, 16f }, arpStepSec = 0.045f,
                partialRatios = new[] { 1f, 3f }, partialGains = new[] { 1f, 0.15f }, partialDamp = 4f,
                attackSec = 0.003f, decaySec = 0.25f, sustain = 0f, durationSec = 0.25f, releaseSec = 0.3f,
                echoSec = 0.18f, echoFeedback = 0.3f, echoMix = 0.25f,
                volume = 0.3f, voices = 2, perSecond = 4f, duck = 0.2f, duckHoldSec = 0.4f,
            },
            new SoundDef
            {
                id = SoundIds.Implode, note = "수축 충격파: \"우웅\" (아래 쉭과 같이)", wave = Wave.Sine, freqHz = 120f, glideToRatio = 0.45f, glideSec = 0.6f,
                partialRatios = new[] { 1f, 2f }, partialGains = new[] { 1f, 0.3f }, partialDamp = 3f,
                attackSec = 0.01f, decaySec = 0.4f, sustain = 0.3f, durationSec = 0.4f, releaseSec = 0.4f, lowpassHz = 600f,
                volume = 0.45f, voices = 1, perSecond = 2f, duck = 0.35f, duckHoldSec = 0.6f, alsoPlay = SoundIds.ImplodeWhoosh,
            },
            new SoundDef
            {
                id = SoundIds.ImplodeWhoosh, note = "수축의 쉭: 높아지는 잡음", wave = Wave.Noise, freqHz = 100f, noiseMix = 1f,
                attackSec = 0.05f, decaySec = 0.3f, sustain = 0.2f, durationSec = 0.35f, releaseSec = 0.3f,
                lowpassHz = 600f, lowpassEndHz = 6000f, highpassHz = 300f,
                volume = 0.25f, voices = 1, perSecond = 2f,
            },
            new SoundDef
            {
                id = SoundIds.BlackHoleInhale, note = "블랙홀 들이마심: 내려가는 저음과 빨려 드는 바람 (그 뒤 드론, 방출)", wave = Wave.Saw, freqHz = 110f, glideToRatio = 0.33f,
                detuneCents = 15f, noiseMix = 0.35f,
                attackSec = 0.6f, decaySec = 0.2f, sustain = 0.8f, durationSec = 0.85f, releaseSec = 0.25f,
                lowpassHz = 2500f, lowpassEndHz = 250f,
                volume = 0.4f, voices = 1, perSecond = 1f, duck = 0.5f, duckHoldSec = 1f,
            },
            new SoundDef
            {
                id = SoundIds.BlackHoleRelease, note = "블랙홀 방출: \"쾅\"", wave = Wave.Sine, freqHz = 70f, glideToRatio = 0.5f, glideSec = 0.4f, noiseMix = 0.45f,
                attackSec = 0.002f, decaySec = 0.5f, sustain = 0.2f, durationSec = 0.5f, releaseSec = 0.9f,
                lowpassHz = 3000f, lowpassEndHz = 200f,
                echoSec = 0.22f, echoFeedback = 0.35f, echoMix = 0.3f,
                volume = 0.6f, voices = 1, perSecond = 1f, duck = 0.6f, duckHoldSec = 1f,
            },
            new SoundDef
            {
                id = SoundIds.NodeBuy, note = "노드 구매: 틱. 레벨이 오를수록 조금 높게", group = SoundGroup.Ui, wave = Wave.Triangle, freqHz = 1318.5f,
                attackSec = 0.001f, decaySec = 0.04f, sustain = 0f, durationSec = 0.04f, releaseSec = 0.04f, highpassHz = 400f,
                volume = 0.3f, pitchJitterSemis = 0.1f, voices = 4, perSecond = 25f,
            },
            new SoundDef
            {
                id = SoundIds.Gate, note = "관문 구매: 큰 화음 (넓어지는 소리와 같이)", group = SoundGroup.Ui, wave = Wave.Triangle, freqHz = 261.63f,
                chordSemis = new[] { 0f, 7f, 12f, 16f, 19f, 24f }, arpStepSec = 0.03f, detuneCents = 6f,
                partialRatios = new[] { 1f, 2f }, partialGains = new[] { 1f, 0.2f }, partialDamp = 1f,
                attackSec = 0.02f, decaySec = 1f, sustain = 0.35f, durationSec = 1.2f, releaseSec = 1.6f,
                echoSec = 0.35f, echoFeedback = 0.45f, echoMix = 0.3f,
                volume = 0.45f, voices = 1, perSecond = 1f, duck = 0.6f, duckHoldSec = 2f, alsoPlay = SoundIds.GateSwell,
            },
            new SoundDef
            {
                id = SoundIds.GateSwell, note = "관문의 넓어지는 소리: 열리는 잡음", group = SoundGroup.Ui, wave = Wave.Noise, noiseMix = 1f,
                attackSec = 0.6f, decaySec = 0.4f, sustain = 0.5f, durationSec = 1.2f, releaseSec = 1.2f,
                lowpassHz = 400f, lowpassEndHz = 5000f, highpassHz = 200f,
                volume = 0.2f, voices = 1, perSecond = 1f,
            },
            new SoundDef
            {
                id = SoundIds.RunEnd, note = "판 끝 (시간 0): 내려가는 음 + 바람", wave = Wave.Triangle, freqHz = 392f, glideToRatio = 0.5f, glideSec = 1.2f,
                chordSemis = new[] { 0f, 7f }, noiseMix = 0.3f, detuneCents = 8f,
                attackSec = 0.02f, decaySec = 0.6f, sustain = 0.5f, durationSec = 0.9f, releaseSec = 0.9f,
                lowpassHz = 2500f, lowpassEndHz = 500f,
                echoSec = 0.3f, echoFeedback = 0.35f, echoMix = 0.25f,
                volume = 0.4f, voices = 1, perSecond = 1f, duck = 0.4f, duckHoldSec = 1.2f,
            },
            // ---------------- 2단계 (30 §2 나머지) ----------------
            new SoundDef
            {
                id = SoundIds.CrystalAppear, note = "결정 출현: 맑은 핑", wave = Wave.Sine, freqHz = 1567.98f,
                partialRatios = new[] { 1f, 2.76f }, partialGains = new[] { 1f, 0.2f }, partialDamp = 5f,
                attackSec = 0.002f, decaySec = 0.3f, sustain = 0f, durationSec = 0.3f, releaseSec = 0.4f,
                echoSec = 0.22f, echoFeedback = 0.35f, echoMix = 0.3f,
                volume = 0.22f, voices = 1, perSecond = 2f,
            },
            new SoundDef
            {
                id = SoundIds.CrystalEnd, note = "결정 버프 끝: 부드러운 하강", wave = Wave.Triangle, freqHz = 1046.5f,
                chordSemis = new[] { 7f, 4f, 0f }, arpStepSec = 0.09f,
                attackSec = 0.01f, decaySec = 0.25f, sustain = 0.1f, durationSec = 0.25f, releaseSec = 0.35f, lowpassHz = 3000f,
                volume = 0.16f, voices = 1, perSecond = 1f,
            },
            new SoundDef
            {
                id = SoundIds.OrbitPass, note = "궤도석: 근점을 지날 때 작은 휙", wave = Wave.Noise, noiseMix = 1f,
                attackSec = 0.08f, decaySec = 0.1f, sustain = 0.3f, durationSec = 0.12f, releaseSec = 0.15f,
                lowpassHz = 1200f, lowpassEndHz = 4000f, highpassHz = 600f,
                volume = 0.08f, voices = 2, perSecond = 3f,
            },
            new SoundDef
            {
                id = SoundIds.Meteor, note = "유성 / 유성우: 쉭 + 불똥 지글거림", wave = Wave.Noise, noiseMix = 1f,
                attackSec = 0.05f, decaySec = 0.3f, sustain = 0.4f, durationSec = 0.6f, releaseSec = 0.5f,
                lowpassHz = 6000f, lowpassEndHz = 1200f, highpassHz = 900f,
                volume = 0.2f, voices = 2, perSecond = 3f, alsoPlay = SoundIds.MeteorSizzle,
            },
            new SoundDef
            {
                id = SoundIds.MeteorSizzle, note = "유성의 지글거림: 잘게 끊기는 높은 잡음", wave = Wave.Square, freqHz = 23f, noiseMix = 0.6f,
                attackSec = 0.1f, decaySec = 0.4f, sustain = 0.3f, durationSec = 0.7f, releaseSec = 0.4f, highpassHz = 3500f,
                volume = 0.08f, voices = 2, perSecond = 3f,
            },
            new SoundDef
            {
                id = SoundIds.Comet, note = "혜성: 긴 바람, 차갑고 높게", wave = Wave.Noise, noiseMix = 1f,
                attackSec = 1.2f, decaySec = 0.5f, sustain = 0.8f, durationSec = 2.4f, releaseSec = 1.8f,
                lowpassHz = 3000f, lowpassEndHz = 7000f, highpassHz = 2000f,
                volume = 0.18f, voices = 1, perSecond = 0.3f, alsoPlay = SoundIds.CometTone,
            },
            new SoundDef
            {
                id = SoundIds.CometTone, note = "혜성의 높은 음: 아주 작게 떨리는 사인", wave = Wave.Sine, freqHz = 2093f, detuneCents = 14f,
                attackSec = 1f, decaySec = 0.5f, sustain = 0.7f, durationSec = 2.4f, releaseSec = 1.8f,
                echoSec = 0.4f, echoFeedback = 0.4f, echoMix = 0.3f,
                volume = 0.05f, voices = 1, perSecond = 0.3f,
            },
            new SoundDef
            {
                id = SoundIds.DustPulse, note = "먼지 맥동: 아주 작은 \"솨\"", wave = Wave.Noise, noiseMix = 1f,
                attackSec = 0.3f, decaySec = 0.3f, sustain = 0.5f, durationSec = 0.6f, releaseSec = 0.7f,
                lowpassHz = 900f, lowpassEndHz = 2200f, highpassHz = 200f,
                volume = 0.1f, voices = 1, perSecond = 0.5f,
            },
            new SoundDef
            {
                id = SoundIds.DustCluster, note = "먼지 무리: 반짝", wave = Wave.Sine, freqHz = 2637f,
                chordSemis = new[] { 0f, 7f, 12f }, arpStepSec = 0.03f,
                attackSec = 0.002f, decaySec = 0.12f, sustain = 0f, durationSec = 0.12f, releaseSec = 0.2f,
                echoSec = 0.15f, echoFeedback = 0.3f, echoMix = 0.25f,
                volume = 0.1f, voices = 2, perSecond = 2f,
            },
            new SoundDef
            {
                id = SoundIds.Debris, note = "잔해: 톡", wave = Wave.Triangle, freqHz = 330f, glideToRatio = 0.8f,
                attackSec = 0.001f, decaySec = 0.05f, sustain = 0f, durationSec = 0.05f, releaseSec = 0.06f, lowpassHz = 2500f,
                volume = 0.12f, pitchJitterSemis = 1.5f, voices = 3, perSecond = 4f,
            },
            new SoundDef
            {
                id = SoundIds.RunStart, note = "판 시작: 짧은 상승음", wave = Wave.Triangle, freqHz = 261.63f, glideToRatio = 2f, glideSec = 0.35f,
                chordSemis = new[] { 0f, 7f }, detuneCents = 6f,
                attackSec = 0.05f, decaySec = 0.2f, sustain = 0.4f, durationSec = 0.35f, releaseSec = 0.3f, lowpassHz = 2500f,
                echoSec = 0.2f, echoFeedback = 0.3f, echoMix = 0.2f,
                volume = 0.22f, voices = 1, perSecond = 1f,
            },
            new SoundDef
            {
                id = SoundIds.LastPulse, note = "막판 10초: 맥박 (초마다, 0초에 가까울수록 조금 높게)", wave = Wave.Sine, freqHz = 65f, glideToRatio = 0.7f, glideSec = 0.12f,
                partialRatios = new[] { 1f, 2f }, partialGains = new[] { 1f, 0.3f }, partialDamp = 8f,
                attackSec = 0.003f, decaySec = 0.12f, sustain = 0f, durationSec = 0.12f, releaseSec = 0.15f, lowpassHz = 800f,
                volume = 0.32f, voices = 1, perSecond = 3f,
            },
            new SoundDef
            {
                id = SoundIds.FirstTier, note = "새 티어 첫 완성: 특별한 차임 (게임 전체 10번)", wave = Wave.Sine, freqHz = 783.99f,
                chordSemis = new[] { 0f, 4f, 7f, 12f, 16f, 19f }, arpStepSec = 0.08f,
                partialRatios = new[] { 1f, 2f, 2.76f, 5.4f }, partialGains = new[] { 1f, 0.35f, 0.25f, 0.1f }, partialDamp = 1.5f,
                attackSec = 0.003f, decaySec = 1f, sustain = 0.15f, durationSec = 1f, releaseSec = 1.5f,
                echoSec = 0.33f, echoFeedback = 0.45f, echoMix = 0.35f,
                volume = 0.45f, voices = 1, perSecond = 1f, duck = 0.6f, duckHoldSec = 2f,
            },
            new SoundDef
            {
                id = SoundIds.Transition, note = "화면 전환: 짧은 쉭", group = SoundGroup.Ui, wave = Wave.Noise, noiseMix = 1f,
                attackSec = 0.08f, decaySec = 0.08f, sustain = 0.4f, durationSec = 0.15f, releaseSec = 0.15f,
                lowpassHz = 800f, lowpassEndHz = 3500f, highpassHz = 300f,
                volume = 0.12f, voices = 1, perSecond = 4f,
            },
            new SoundDef
            {
                id = SoundIds.Button, note = "버튼: 작은 클릭", group = SoundGroup.Ui, wave = Wave.Triangle, freqHz = 1760f,
                attackSec = 0.001f, decaySec = 0.02f, sustain = 0f, durationSec = 0.02f, releaseSec = 0.03f, highpassHz = 500f,
                volume = 0.22f, voices = 2, perSecond = 12f,
            },
            new SoundDef
            {
                id = SoundIds.RollTick, note = "결과 수입 굴림: 숫자가 오르는 동안 빠른 틱 (조금씩 높아짐)", group = SoundGroup.Ui, wave = Wave.Sine, freqHz = 2093f,
                attackSec = 0.001f, decaySec = 0.025f, sustain = 0f, durationSec = 0.025f, releaseSec = 0.02f,
                volume = 0.12f, voices = 3, perSecond = 30f,
            },
            new SoundDef
            {
                id = SoundIds.SupernovaCollapse, note = "초신성 무너짐: 길게 내려가는 저음, 그 뒤 정적", wave = Wave.Saw, freqHz = 220f, glideToRatio = 0.15f,
                detuneCents = 18f, noiseMix = 0.2f,
                attackSec = 0.4f, decaySec = 0.5f, sustain = 0.8f, durationSec = 2.2f, releaseSec = 0.4f,
                lowpassHz = 3000f, lowpassEndHz = 120f,
                volume = 0.55f, voices = 1, perSecond = 0.2f, duck = 1f, duckHoldSec = 3f,
            },
            new SoundDef
            {
                id = SoundIds.SupernovaBlast, note = "초신성 폭발: 가장 큰 소리", wave = Wave.Sine, freqHz = 55f, glideToRatio = 0.5f, glideSec = 1f, noiseMix = 0.55f,
                attackSec = 0.002f, decaySec = 1.2f, sustain = 0.3f, durationSec = 1.5f, releaseSec = 3f,
                lowpassHz = 6000f, lowpassEndHz = 150f,
                echoSec = 0.35f, echoFeedback = 0.5f, echoMix = 0.35f,
                volume = 0.9f, voices = 1, perSecond = 0.2f, duck = 1f, duckHoldSec = 4f, alsoPlay = SoundIds.SupernovaShimmer,
            },
            new SoundDef
            {
                id = SoundIds.SupernovaShimmer, note = "초신성의 빛: 폭발 뒤 길게 남는 높은 화음", wave = Wave.Sine, freqHz = 1046.5f,
                chordSemis = new[] { 0f, 7f, 12f, 16f, 19f, 24f }, arpStepSec = 0.12f, detuneCents = 8f,
                attackSec = 0.6f, decaySec = 1.5f, sustain = 0.4f, durationSec = 3f, releaseSec = 3f,
                echoSec = 0.45f, echoFeedback = 0.5f, echoMix = 0.4f,
                volume = 0.25f, voices = 1, perSecond = 0.2f,
            },
            new SoundDef
            {
                id = SoundIds.TitleEnter, note = "타이틀에서 들어가기: 상승음 (먼지가 빨려 드는 0.6초 전환과 같이)", group = SoundGroup.Ui, wave = Wave.Triangle, freqHz = 196f,
                glideToRatio = 4f, glideSec = 0.6f, chordSemis = new[] { 0f, 7f, 12f }, detuneCents = 8f, noiseMix = 0.15f,
                attackSec = 0.3f, decaySec = 0.2f, sustain = 0.8f, durationSec = 0.6f, releaseSec = 0.6f,
                lowpassHz = 800f, lowpassEndHz = 6000f,
                echoSec = 0.25f, echoFeedback = 0.35f, echoMix = 0.3f,
                volume = 0.35f, voices = 1, perSecond = 1f, duck = 0.5f, duckHoldSec = 1f,
            },
        };

        Dictionary<string, SoundDef> byId;

        public SoundDef Get(string id)
        {
            if (byId == null || byId.Count != sounds.Count)
            {
                byId = new Dictionary<string, SoundDef>();
                foreach (var s in sounds)
                    if (s != null && !string.IsNullOrEmpty(s.id)) byId[s.id] = s;
            }
            return id != null && byId.TryGetValue(id, out var d) ? d : null;
        }

        /// <summary>After an inspector edit the id lookup is rebuilt.</summary>
        void OnValidate() => byId = null;

        /// <summary>The draft for a 1-based number, or null for 0 and anything out of range.</summary>
        public BgmParams Draft(int number) => bgm != null && number >= 1 && number <= bgm.Length ? bgm[number - 1] : null;

        /// <summary>Semitones over the base note of scale degree <paramref name="degree"/> (negative goes down an octave per scale length).</summary>
        public float DegreeSemis(int degree)
        {
            int n = completeScale != null ? completeScale.Length : 0;
            if (n == 0) return degree;
            int octave = Mathf.FloorToInt(degree / (float)n);
            int index = degree - octave * n;
            return octave * 12f + completeScale[index];
        }

        /// <summary>The scale degree a body of <paramref name="tier"/> rings at before the random spread.</summary>
        public int TierDegree(int tier) => completeTopDegree - Mathf.RoundToInt((tier - 1) * completeDegreesPerTier);
    }

    /// <summary>The ids the game plays by. Validate Data checks each one has a row.</summary>
    public static class SoundIds
    {
        public const string HoldStart = "hold_start";
        public const string Complete = "complete";
        public const string Bundle = "bundle";
        public const string CrystalTake = "crystal_take";
        public const string Implode = "implode";
        public const string ImplodeWhoosh = "implode_whoosh";
        public const string BlackHoleInhale = "blackhole_inhale";
        public const string BlackHoleRelease = "blackhole_release";
        public const string NodeBuy = "node_buy";
        public const string Gate = "gate";
        public const string GateSwell = "gate_swell";
        public const string RunEnd = "run_end";
        public const string CrystalAppear = "crystal_appear";
        public const string CrystalEnd = "crystal_end";
        public const string OrbitPass = "orbit_pass";
        public const string Meteor = "meteor";
        public const string MeteorSizzle = "meteor_sizzle";
        public const string Comet = "comet";
        public const string CometTone = "comet_tone";
        public const string DustPulse = "dust_pulse";
        public const string DustCluster = "dust_cluster";
        public const string Debris = "debris";
        public const string RunStart = "run_start";
        public const string LastPulse = "last_pulse";
        public const string FirstTier = "first_tier";
        public const string Transition = "transition";
        public const string Button = "button";
        public const string RollTick = "roll_tick";
        public const string SupernovaCollapse = "supernova_collapse";
        public const string SupernovaBlast = "supernova_blast";
        public const string SupernovaShimmer = "supernova_shimmer";
        public const string TitleEnter = "title_enter";

        public static readonly string[] Required =
        {
            HoldStart, Complete, Bundle, CrystalTake, Implode, BlackHoleInhale, BlackHoleRelease, NodeBuy, Gate, RunEnd,
            CrystalAppear, CrystalEnd, OrbitPass, Meteor, Comet, DustPulse, DustCluster, Debris, RunStart, LastPulse, FirstTier,
            Transition, Button, RollTick, SupernovaCollapse, SupernovaBlast, TitleEnter,
        };
    }
}
