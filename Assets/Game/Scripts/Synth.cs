using System;
using UnityEngine;

namespace Incremental
{
    /// <summary>
    /// 30 §1: the synthesizer. Renders a SoundDef into samples (oscillators, partials, ADSR, a sliding low-pass, a
    /// high-pass, an echo), normalized so the loudest sample is exactly 1: nothing clips, and SoundDef.volume alone sets
    /// the loudness. Pure functions, so the tests can check lengths and peaks without an audio device.
    /// </summary>
    public static class Synth
    {
        const int TableBits = 12;
        const int TableSize = 1 << TableBits;
        static readonly float[] sineTable = BuildSine();

        static float[] BuildSine()
        {
            var t = new float[TableSize + 1];
            for (int i = 0; i <= TableSize; i++) t[i] = (float)Math.Sin(2.0 * Math.PI * i / TableSize);
            return t;
        }

        /// <summary>sin(2π × phase) for a phase in turns, from a table.</summary>
        public static float Sin(double phase)
        {
            double f = (phase - Math.Floor(phase)) * TableSize;
            int i = (int)f;
            float k = (float)(f - i);
            return sineTable[i] + (sineTable[i + 1] - sineTable[i]) * k;
        }

        /// <summary>One sample of a wave at <paramref name="phase"/> (turns). Noise draws from <paramref name="rng"/>.</summary>
        public static float Osc(Wave w, double phase, ref uint rng)
        {
            double p = phase - Math.Floor(phase);
            switch (w)
            {
                case Wave.Triangle: return (float)(p < 0.5 ? 4.0 * p - 1.0 : 3.0 - 4.0 * p);
                case Wave.Saw: return (float)(2.0 * p - 1.0);
                case Wave.Square: return p < 0.5 ? 1f : -1f;
                case Wave.Noise: return Noise(ref rng);
                default: return Sin(p);
            }
        }

        /// <summary>White noise in −1..1 (xorshift; never pass a state of 0).</summary>
        public static float Noise(ref uint s)
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            return (s & 0xFFFFFF) / (float)0x800000 - 1f;
        }

        /// <summary>The one-pole low-pass coefficient for a cutoff (Hz) at a sample rate.</summary>
        public static float OnePole(float hz, int sampleRate) => 1f - (float)Math.Exp(-2.0 * Math.PI * Math.Max(1f, hz) / sampleRate);

        /// <summary>Seconds the echo rings on after the dry sound has ended (until a repeat is under 2%, at most 8 repeats).</summary>
        public static float EchoTailSec(SoundDef d)
        {
            if (d.echoSec <= 0f || d.echoMix <= 0f) return 0f;
            int repeats = d.echoFeedback > 0.01f ? Mathf.Clamp(Mathf.CeilToInt(Mathf.Log(0.02f) / Mathf.Log(d.echoFeedback)), 1, 8) : 1;
            return d.echoSec * repeats;
        }

        /// <summary>Seconds from the first note's start to the end of the last note's release.</summary>
        public static float DrySec(SoundDef d)
        {
            int notes = d.chordSemis != null && d.chordSemis.Length > 0 ? d.chordSemis.Length : 1;
            return Mathf.Max(0f, d.arpStepSec) * (notes - 1) + Mathf.Max(0.001f, d.durationSec) + Mathf.Max(0.001f, d.releaseSec);
        }

        /// <summary>The number of samples <see cref="Render"/> returns.</summary>
        public static int Length(SoundDef d, int sampleRate) => Mathf.CeilToInt((DrySec(d) + EchoTailSec(d)) * sampleRate);

        /// <summary>The ADSR level <paramref name="t"/> seconds after a note started.</summary>
        public static float Envelope(SoundDef d, float t)
        {
            if (t < 0f) return 0f;
            float hold = Mathf.Max(0.001f, d.durationSec);
            if (t < hold) return Held(d, t);
            float r = Mathf.Max(0.001f, d.releaseSec);
            float x = (t - hold) / r;
            if (x >= 1f) return 0f;
            float from = Held(d, hold);
            return from * (1f - x) * (1f - x);
        }

        static float Held(SoundDef d, float t)
        {
            float a = Mathf.Max(0.0005f, d.attackSec);
            if (t < a) return t / a;
            float dec = Mathf.Max(0.001f, d.decaySec);
            float x = (t - a) / dec;
            return x >= 1f ? d.sustain : 1f - (1f - d.sustain) * x;
        }

        /// <summary>
        /// Renders <paramref name="d"/> at <paramref name="sampleRate"/>: mono, <see cref="Length"/> samples, the peak at 1
        /// and the last few milliseconds faded to 0 so it never ends with a click. <paramref name="seed"/> fixes the noise.
        /// </summary>
        public static float[] Render(SoundDef d, int sampleRate, uint seed = 0x9E3779B9u)
        {
            int len = Length(d, sampleRate);
            var buf = new float[Mathf.Max(1, len)];
            uint rng = seed == 0 ? 1u : seed;
            float[] semis = d.chordSemis != null && d.chordSemis.Length > 0 ? d.chordSemis : new[] { 0f };
            float[] ratios = d.partialRatios != null && d.partialRatios.Length > 0 ? d.partialRatios : new[] { 1f };
            float glideSec = d.glideSec > 0f ? d.glideSec : Mathf.Max(0.001f, d.durationSec + d.releaseSec);
            float noteLen = Mathf.Max(0.001f, d.durationSec) + Mathf.Max(0.001f, d.releaseSec);
            float detune = d.detuneCents != 0f ? Mathf.Pow(2f, d.detuneCents / 1200f) : 1f;
            float noise = Mathf.Clamp01(d.wave == Wave.Noise ? 1f : d.noiseMix);
            double dt = 1.0 / sampleRate;

            for (int n = 0; n < semis.Length; n++)
            {
                int start = Mathf.RoundToInt(Mathf.Max(0f, d.arpStepSec) * n * sampleRate);
                int count = Mathf.Min(len - start, Mathf.CeilToInt(noteLen * sampleRate));
                double f0 = d.freqHz * Math.Pow(2.0, semis[n] / 12.0);
                var phases = new double[ratios.Length * 2];
                // The slide and the partials' decay as per-sample factors (a pow and an exp per sample made the bake slow).
                var gains = new float[ratios.Length];
                var damp = new float[ratios.Length];
                for (int k = 0; k < ratios.Length; k++)
                {
                    gains[k] = d.partialGains != null && k < d.partialGains.Length ? d.partialGains[k] : 1f / (k + 1);
                    damp[k] = d.partialDamp > 0f && k > 0 ? (float)Math.Exp(-dt * d.partialDamp * k) : 1f;
                }
                int glideEnd = Mathf.CeilToInt(glideSec * sampleRate);
                double glideStep = Math.Pow(d.glideToRatio > 0f ? d.glideToRatio : 1f, 1.0 / Math.Max(1, glideEnd));
                double f = f0;
                for (int i = 0; i < count; i++)
                {
                    float t = (float)(i * dt);
                    float env = Envelope(d, t);
                    if (env <= 0f && t > d.durationSec) break;
                    if (i > 0 && i <= glideEnd) f *= glideStep;
                    float tone = 0f;
                    if (noise < 1f)
                    {
                        for (int k = 0; k < ratios.Length; k++)
                        {
                            float g = gains[k];
                            gains[k] *= damp[k];
                            double pf = f * ratios[k];
                            if (pf >= sampleRate * 0.45) continue;
                            phases[k * 2] += pf * dt;
                            float s = Osc(d.wave, phases[k * 2], ref rng);
                            if (detune != 1f)
                            {
                                phases[k * 2 + 1] += pf * detune * dt;
                                s = (s + Osc(d.wave, phases[k * 2 + 1], ref rng)) * 0.5f;
                            }
                            tone += s * g;
                        }
                    }
                    float x = tone * (1f - noise) + (noise > 0f ? Noise(ref rng) * noise : 0f);
                    buf[start + i] += x * env;
                }
            }

            Filter(d, buf, sampleRate);
            Echo(d, buf, sampleRate);
            Normalize(buf, sampleRate);
            return buf;
        }

        /// <summary>The 12 dB low-pass (sliding from lowpassHz to lowpassEndHz over the sound) and the 6 dB high-pass.</summary>
        static void Filter(SoundDef d, float[] buf, int sampleRate)
        {
            float nyquist = sampleRate * 0.5f;
            if (d.lowpassHz > 0f && d.lowpassHz < nyquist)
            {
                float from = d.lowpassHz, to = d.lowpassEndHz > 0f ? Mathf.Min(d.lowpassEndHz, nyquist * 0.95f) : d.lowpassHz;
                float y1 = 0f, y2 = 0f, a = OnePole(from, sampleRate);
                bool sweep = to != from;
                for (int i = 0; i < buf.Length; i++)
                {
                    // The sliding cutoff is recomputed every 32 samples; between, it holds.
                    if (sweep && (i & 31) == 0) a = OnePole(from * Mathf.Pow(to / from, buf.Length > 1 ? i / (float)(buf.Length - 1) : 0f), sampleRate);
                    y1 += a * (buf[i] - y1);
                    y2 += a * (y1 - y2);
                    buf[i] = y2;
                }
            }
            if (d.highpassHz > 0f && d.highpassHz < nyquist)
            {
                float a = OnePole(d.highpassHz, sampleRate), low = 0f;
                for (int i = 0; i < buf.Length; i++)
                {
                    low += a * (buf[i] - low);
                    buf[i] -= low;
                }
            }
        }

        static void Echo(SoundDef d, float[] buf, int sampleRate)
        {
            int delay = Mathf.RoundToInt(d.echoSec * sampleRate);
            if (delay <= 0 || d.echoMix <= 0f) return;
            var line = new float[delay];
            int w = 0;
            for (int i = 0; i < buf.Length; i++)
            {
                float delayed = line[w];
                float dry = buf[i];
                line[w] = dry + delayed * d.echoFeedback;
                buf[i] = dry + delayed * d.echoMix;
                if (++w >= delay) w = 0;
            }
        }

        /// <summary>Scales the peak to 1 and fades the last 5 ms out.</summary>
        static void Normalize(float[] buf, int sampleRate)
        {
            float peak = 0f;
            for (int i = 0; i < buf.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
            float scale = peak > 1e-6f ? 1f / peak : 0f;
            int fade = Mathf.Min(buf.Length, Mathf.Max(1, sampleRate / 200));
            for (int i = 0; i < buf.Length; i++)
            {
                float g = scale;
                int fromEnd = buf.Length - 1 - i;
                if (fromEnd < fade) g *= fromEnd / (float)fade;
                buf[i] = Mathf.Clamp(buf[i] * g, -1f, 1f);
            }
        }
    }

    /// <summary>
    /// 30 §1-3: a per-second cap. A sound asked for less than 1 / perSecond after the last one that played is dropped.
    /// The clock is passed in, so it is testable and follows real time rather than the game speed.
    /// </summary>
    public sealed class RateGate
    {
        double last = double.NegativeInfinity;

        public bool TryPass(double now, float perSecond)
        {
            if (perSecond <= 0f) return false;
            if (now - last < 1.0 / perSecond) return false;
            last = now;
            return true;
        }

        public void Reset() => last = double.NegativeInfinity;
    }
}
