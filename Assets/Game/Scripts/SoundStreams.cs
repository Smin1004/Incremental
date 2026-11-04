using System;
using UnityEngine;

namespace Incremental
{
    /// <summary>
    /// A sound synthesized live on the audio thread (30 A1: the hold drone, the dust rain, the background music). The
    /// GameObject's AudioSource loops a silent clip, and OnAudioFilterRead writes the sound over it. The main thread only
    /// sets targets (gain, pitch, density); the audio thread glides to them, so nothing clicks.
    /// </summary>
    public abstract class SoundStream : MonoBehaviour
    {
        protected int sampleRate = 48000;
        /// <summary>Gain the stream glides to; written by the main thread.</summary>
        public volatile float targetGain;
        protected float gain;
        uint rngState = 0x2545F491u;

        /// <summary>The gain right now, as the audio thread last left it.</summary>
        public float CurrentGain => gain;

        /// <summary>True while it is making sound (for the F1 count).</summary>
        public bool Audible => gain > 1e-3f || targetGain > 1e-3f;

        public void Init(AudioClip silence, uint seed)
        {
            sampleRate = AudioSettings.outputSampleRate;
            rngState = seed == 0 ? 1u : seed;
            var src = GetComponent<AudioSource>();
            src.clip = silence;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.Play();
        }

        protected float Rand01() => (Synth.Noise(ref rngState) + 1f) * 0.5f;

        /// <summary>Per-sample smoothing coefficient for a time constant in seconds.</summary>
        protected float Coef(float sec) => 1f - (float)Math.Exp(-1.0 / (Math.Max(1e-4, sec) * sampleRate));

        void OnAudioFilterRead(float[] data, int channels)
        {
            Generate(data, channels);
        }

        /// <summary>Writes data.Length / channels frames into <paramref name="data"/> (interleaved), replacing what is there.</summary>
        protected abstract void Generate(float[] data, int channels);
    }

    /// <summary>
    /// 30 §2: the hold drone and the black hole drone. Two detuned saws and a sine an octave down through a 12 dB
    /// low-pass; <see cref="progress"/> moves the pitch and the cutoff up.
    /// </summary>
    public sealed class DroneStream : SoundStream
    {
        public volatile float progress;
        /// <summary>Semitones added on top (the tier the hold has reached).</summary>
        public volatile float semis;
        DroneParams p = new DroneParams();
        double ph1, ph2, phSub, phLfo;
        float freq, cut, y1, y2;

        /// <summary>Copies the parameters (main thread; the audio thread reads the copy).</summary>
        public void SetParams(DroneParams source)
        {
            if (source == null) return;
            var c = new DroneParams
            {
                baseHz = source.baseHz, topRatio = source.topRatio, semisPerTier = source.semisPerTier, detuneCents = source.detuneCents,
                subMix = source.subMix, lowpassLoHz = source.lowpassLoHz, lowpassHiHz = source.lowpassHiHz, gain = source.gain,
                attackSec = source.attackSec, releaseSec = source.releaseSec, lfoHz = source.lfoHz, lfoDepth = source.lfoDepth,
            };
            p = c;
        }

        protected override void Generate(float[] data, int channels)
        {
            var q = p;
            int frames = data.Length / channels;
            float tg = targetGain * q.gain;
            float k = Mathf.Clamp01(progress);
            float wantFreq = q.baseHz * Mathf.Lerp(1f, q.topRatio, k) * Mathf.Pow(2f, semis / 12f);
            float wantCut = Mathf.Lerp(q.lowpassLoHz, q.lowpassHiHz, k);
            if (freq <= 0f) { freq = wantFreq; cut = wantCut; }
            float att = Coef(q.attackSec), rel = Coef(q.releaseSec), glide = Coef(0.15f);
            float detune = Mathf.Pow(2f, q.detuneCents / 1200f);
            double dt = 1.0 / sampleRate;
            if (gain < 1e-5f && tg < 1e-5f)
            {
                Array.Clear(data, 0, data.Length);
                gain = 0f;
                return;
            }
            for (int i = 0; i < frames; i++)
            {
                gain += (tg - gain) * (tg > gain ? att : rel);
                freq += (wantFreq - freq) * glide;
                cut += (wantCut - cut) * glide;
                float lfo = q.lfoDepth > 0f ? 1f + q.lfoDepth * Synth.Sin(phLfo) : 1f;
                phLfo += q.lfoHz * dt;
                double f = freq * lfo;
                ph1 += f * dt;
                ph2 += f * detune * dt;
                phSub += f * 0.5 * dt;
                float saw = (float)((ph1 - Math.Floor(ph1)) + (ph2 - Math.Floor(ph2)) - 1.0);
                float x = saw * (1f - q.subMix) + Synth.Sin(phSub) * q.subMix;
                float a = Synth.OnePole(cut, sampleRate);
                y1 += a * (x - y1);
                y2 += a * (y1 - y2);
                float o = y2 * gain;
                for (int c = 0; c < channels; c++) data[i * channels + c] = o;
            }
            if (ph1 > 1e6) { ph1 -= Math.Floor(ph1); ph2 -= Math.Floor(ph2); phSub -= Math.Floor(phSub); phLfo -= Math.Floor(phLfo); }
        }
    }

    /// <summary>
    /// 30 §2 먼지 흡수: tiny sine ticks at random high pitches and pans, started at random at <see cref="grainsPerSec"/>.
    /// A trickle of dust is a few drops; a black hole is a downpour.
    /// </summary>
    public sealed class RainStream : SoundStream
    {
        public volatile float grainsPerSec;
        RainParams p = new RainParams();
        const int MaxGrains = 32;
        readonly double[] gPhase = new double[MaxGrains];
        readonly double[] gInc = new double[MaxGrains];
        readonly float[] gAmp = new float[MaxGrains];
        readonly float[] gPan = new float[MaxGrains];
        float hpL, hpR;

        public void SetParams(RainParams source)
        {
            if (source == null) return;
            p = new RainParams
            {
                grainHzMin = source.grainHzMin, grainHzMax = source.grainHzMax, grainSec = source.grainSec, maxGrainsPerSec = source.maxGrainsPerSec,
                capturedForHalf = source.capturedForHalf, gainLo = source.gainLo, gainHi = source.gainHi, smoothingSec = source.smoothingSec,
                highpassHz = source.highpassHz,
            };
        }

        public int ActiveGrains
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MaxGrains; i++) if (gAmp[i] > 1e-4f) n++;
                return n;
            }
        }

        protected override void Generate(float[] data, int channels)
        {
            var q = p;
            int frames = data.Length / channels;
            float rate = Mathf.Max(0f, grainsPerSec);
            float chance = rate / sampleRate;
            float decay = (float)Math.Exp(-1.0 / (Math.Max(1e-3, q.grainSec) * sampleRate));
            float share = q.maxGrainsPerSec > 0f ? Mathf.Clamp01(rate / q.maxGrainsPerSec) : 0f;
            float amp = Mathf.Lerp(q.gainLo, q.gainHi, share);
            float tg = targetGain;
            float smooth = Coef(0.05f);
            float hpA = Synth.OnePole(q.highpassHz, sampleRate);
            float lnLo = Mathf.Log(Mathf.Max(20f, q.grainHzMin)), lnHi = Mathf.Log(Mathf.Max(20f, q.grainHzMax));
            for (int i = 0; i < frames; i++)
            {
                gain += (tg - gain) * smooth;
                if (chance > 0f && Rand01() < chance)
                {
                    int slot = -1;
                    for (int g = 0; g < MaxGrains; g++) if (gAmp[g] <= 1e-4f) { slot = g; break; }
                    if (slot >= 0)
                    {
                        float hz = Mathf.Exp(Mathf.Lerp(lnLo, lnHi, Rand01()));
                        gPhase[slot] = 0;
                        gInc[slot] = hz / sampleRate;
                        gAmp[slot] = amp * (0.5f + 0.5f * Rand01());
                        gPan[slot] = Rand01();
                    }
                }
                float l = 0f, r = 0f;
                for (int g = 0; g < MaxGrains; g++)
                {
                    float a = gAmp[g];
                    if (a <= 1e-4f) continue;
                    gPhase[g] += gInc[g];
                    float s = Synth.Sin(gPhase[g]) * a;
                    l += s * (1f - gPan[g]);
                    r += s * gPan[g];
                    gAmp[g] = a * decay;
                }
                // The high-pass keeps the drops thin.
                hpL += hpA * (l - hpL);
                hpR += hpA * (r - hpR);
                l = (l - hpL) * gain;
                r = (r - hpR) * gain;
                if (channels == 1) data[i] = (l + r) * 0.5f;
                else
                {
                    data[i * channels] = l;
                    data[i * channels + 1] = r;
                    for (int c = 2; c < channels; c++) data[i * channels + c] = 0f;
                }
            }
        }
    }

    /// <summary>
    /// 30 §3 (가): the background music. A drone on the key note, a slow chord progression that crossfades between two
    /// banks, and sparkles from the completion scale, through a stereo echo. The ring brightens the chords and opens
    /// layers (BgmParams.*FromRing).
    /// </summary>
    public sealed class BgmStream : SoundStream
    {
        public volatile int ring = 1;
        /// <summary>30 §4: on the title every layer plays, whatever the ring (11/4: the drone alone was not heard on laptop speakers).</summary>
        public volatile bool titleMode;
        BgmParams p;
        float[] scale = { 0f, 2f, 4f, 7f, 9f };

        const int MaxNotes = 6;
        const int MaxSparkles = 8;
        readonly double[,] bankPhase = new double[2, MaxNotes * 2];
        readonly float[,] bankFreq = new float[2, MaxNotes];
        readonly int[] bankNotes = new int[2];
        readonly float[] bankLevel = new float[2];
        int liveBank;
        int chordIndex = -1;
        double chordClock;
        double drPh1, drPh2;
        float padY1, padY2, drY1, drY2;
        float droneLayer, chordLayer, sparkleLayer;
        readonly double[] spPhase = new double[MaxSparkles];
        readonly double[] spInc = new double[MaxSparkles];
        readonly float[] spAmp = new float[MaxSparkles];
        readonly float[] spPan = new float[MaxSparkles];
        float[] echoL = new float[1], echoR = new float[1];
        int echoWL, echoWR;
        uint oscRng = 1;

        /// <summary>The draft playing, or null for none. Main thread.</summary>
        public BgmParams Params => p;

        public void SetParams(BgmParams source, float[] completeScale)
        {
            if (completeScale != null && completeScale.Length > 0) scale = (float[])completeScale.Clone();
            if (source == null)
            {
                p = null;
                return;
            }
            var c = JsonUtility.FromJson<BgmParams>(JsonUtility.ToJson(source));
            int l = Mathf.Max(1, Mathf.RoundToInt(c.echoSec * sampleRate));
            int r = Mathf.Max(1, Mathf.RoundToInt(c.echoSec * Mathf.Max(0.1f, c.echoStereoRatio) * sampleRate));
            if (echoL.Length != l) { echoL = new float[l]; echoWL = 0; }
            if (echoR.Length != r) { echoR = new float[r]; echoWR = 0; }
            chordIndex = -1;
            chordClock = 0;
            p = c;
        }

        protected override void Generate(float[] data, int channels)
        {
            var q = p;
            int frames = data.Length / channels;
            if (q == null || (gain < 1e-5f && targetGain < 1e-5f))
            {
                Array.Clear(data, 0, data.Length);
                gain = q == null ? 0f : gain;
                return;
            }
            int rg = Mathf.Max(1, ring);
            float bright = q.ringBrightness != null && q.ringBrightness.Length > 0 ? q.ringBrightness[Mathf.Min(rg, q.ringBrightness.Length) - 1] : 1f;
            float padA = Synth.OnePole(q.chordLowpassHz * bright, sampleRate);
            float drA = Synth.OnePole(q.droneLowpassHz, sampleRate);
            float fade = Coef(Mathf.Max(0.05f, q.chordFadeSec) * 0.5f);
            float layerK = Coef(2f);
            float gainK = Coef(0.2f);
            float detune = Mathf.Pow(2f, q.chordDetuneCents / 1200f);
            float tg = targetGain * q.gain;
            bool title = titleMode;
            float wantDrone = title || rg >= q.droneFromRing ? 1f : 0f;
            float wantChord = title || rg >= q.chordFromRing ? 1f : 0f;
            float wantSparkle = title || rg >= q.sparkleFromRing ? 1f : 0f;
            float spChance = q.sparklePerSec / sampleRate;
            float spDecay = (float)Math.Exp(-1.0 / (Math.Max(0.01, q.sparkleDecaySec) * sampleRate));
            double dt = 1.0 / sampleRate;
            double droneHz = q.rootHz;

            for (int i = 0; i < frames; i++)
            {
                gain += (tg - gain) * gainK;
                droneLayer += (wantDrone - droneLayer) * layerK;
                chordLayer += (wantChord - chordLayer) * layerK;
                sparkleLayer += (wantSparkle - sparkleLayer) * layerK;

                chordClock -= dt;
                if (chordClock <= 0)
                {
                    chordClock = Math.Max(0.5, q.chordSec);
                    NextChord(q);
                }

                // Chords: two banks, the live one fading in and the other out.
                float pad = 0f;
                for (int b = 0; b < 2; b++)
                {
                    float want = b == liveBank ? 1f : 0f;
                    bankLevel[b] += (want - bankLevel[b]) * fade;
                    if (bankLevel[b] < 1e-4f) continue;
                    float sum = 0f;
                    int n = bankNotes[b];
                    for (int k = 0; k < n; k++)
                    {
                        double f = bankFreq[b, k];
                        bankPhase[b, k * 2] += f * dt;
                        bankPhase[b, k * 2 + 1] += f * detune * dt;
                        sum += Synth.Osc(q.chordWave, bankPhase[b, k * 2], ref oscRng) + Synth.Osc(q.chordWave, bankPhase[b, k * 2 + 1], ref oscRng);
                    }
                    pad += n > 0 ? sum * 0.5f / n * bankLevel[b] : 0f;
                }
                padY1 += padA * (pad - padY1);
                padY2 += padA * (padY1 - padY2);

                // Drone: the key note and its octave.
                drPh1 += droneHz * dt;
                drPh2 += droneHz * 2.0 * dt;
                float dr = Synth.Sin(drPh1) * 0.7f + Synth.Osc(Wave.Triangle, drPh2, ref oscRng) * 0.3f;
                drY1 += drA * (dr - drY1);
                drY2 += drA * (drY1 - drY2);

                // Sparkles: bell drops from the scale, an octave of spread.
                if (sparkleLayer > 0.01f && Rand01() < spChance)
                {
                    int slot = -1;
                    for (int s = 0; s < MaxSparkles; s++) if (spAmp[s] <= 1e-4f) { slot = s; break; }
                    if (slot >= 0)
                    {
                        float semi = q.sparkleSemis + scale[Mathf.Min(scale.Length - 1, (int)(Rand01() * scale.Length))] + (Rand01() < 0.5f ? 0f : 12f);
                        spPhase[slot] = 0;
                        spInc[slot] = q.rootHz * Math.Pow(2.0, semi / 12.0) / sampleRate;
                        spAmp[slot] = 0.6f + 0.4f * Rand01();
                        spPan[slot] = 0.2f + 0.6f * Rand01();
                    }
                }
                float spL = 0f, spR = 0f;
                for (int s = 0; s < MaxSparkles; s++)
                {
                    float a = spAmp[s];
                    if (a <= 1e-4f) continue;
                    spPhase[s] += spInc[s];
                    float v = (Synth.Sin(spPhase[s]) + 0.25f * Synth.Sin(spPhase[s] * 2.76)) * a;
                    spL += v * (1f - spPan[s]);
                    spR += v * spPan[s];
                    spAmp[s] = a * spDecay;
                }

                float mono = drY2 * q.droneGain * droneLayer + padY2 * q.chordGain * chordLayer;
                float dryL = mono + spL * q.sparkleGain * sparkleLayer;
                float dryR = mono + spR * q.sparkleGain * sparkleLayer;
                float dl = echoL[echoWL], dRt = echoR[echoWR];
                echoL[echoWL] = dryL + dl * q.echoFeedback;
                echoR[echoWR] = dryR + dRt * q.echoFeedback;
                if (++echoWL >= echoL.Length) echoWL = 0;
                if (++echoWR >= echoR.Length) echoWR = 0;
                float outL = (dryL + dl * q.echoMix) * gain;
                float outR = (dryR + dRt * q.echoMix) * gain;
                if (channels == 1) data[i] = (outL + outR) * 0.5f;
                else
                {
                    data[i * channels] = outL;
                    data[i * channels + 1] = outR;
                    for (int c = 2; c < channels; c++) data[i * channels + c] = 0f;
                }
            }
        }

        void NextChord(BgmParams q)
        {
            int roots = q.chordRoots != null ? q.chordRoots.Length : 0;
            if (roots == 0) return;
            chordIndex = (chordIndex + 1) % roots;
            liveBank = 1 - liveBank;
            int n = Mathf.Min(MaxNotes, q.chordShape != null ? q.chordShape.Length : 0);
            bankNotes[liveBank] = n;
            for (int k = 0; k < n; k++)
            {
                bankFreq[liveBank, k] = q.rootHz * Mathf.Pow(2f, (q.chordRoots[chordIndex] + q.chordShape[k]) / 12f);
                bankPhase[liveBank, k * 2] = Rand01();
                bankPhase[liveBank, k * 2 + 1] = Rand01();
            }
        }
    }
}
