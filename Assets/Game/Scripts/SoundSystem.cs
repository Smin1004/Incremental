using System.Collections.Generic;
using UnityEngine;

namespace Incremental
{
    /// <summary>
    /// 30: every sound of the game. The short sounds of SoundTable are baked into AudioClips once at start and played
    /// from a pool of AudioSources, each under its own voice count and per-second cap (30 §1-3). The live sounds (hold
    /// drone, dust rain, black hole drone, background music) are SoundStreams. The mixer is master × group × the
    /// settings.json volumes, and loud sounds dip the music (ducking). The effect intensity (F11) is not used here (30 §1-6).
    /// Watches the game state each frame for what it can see (hold, captures, black hole) and is told the rest
    /// (bodies, purchases, run end, abilities).
    /// </summary>
    public sealed class SoundSystem : MonoBehaviour
    {
        GameRoot root;
        SoundTable table;
        int sampleRate;
        AudioClip silence;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, RateGate> gates = new Dictionary<string, RateGate>();
        AudioSource[] pool;
        string[] poolId;
        float[] poolBaseVolume;
        SoundGroup[] poolGroup;
        float[] poolStarted;
        DroneStream holdDrone, blackHoleDrone;
        RainStream rain;
        BgmStream bgm;
        readonly System.Random rng = new System.Random(17);

        float duckLevel, duckTarget, duckHoldLeft;
        bool blackHoleOn;
        int lastCaptured;
        float capturedPerSec;
        bool wasHolding;
        int bgmDraft;
        int pendingDraft = -1;
        float switchLeft;

        // Sound board (debug, 30 §5).
        int boardIndex = -1;
        string previewStream;
        float previewLeft;
        float previewAge;

        public bool Ready => table != null && pool != null;
        public int BgmDraft => bgmDraft;
        public bool Muted => root != null && root.Settings.muted;

        public void Init(GameRoot gameRoot, SoundTable soundTable)
        {
            root = gameRoot;
            table = soundTable;
            if (table == null)
            {
                Debug.LogWarning("[Sound] no SoundTable on GameRoot: the game is silent (menu Incremental/Setup/1. Create Data Assets)");
                return;
            }
            if (Object.FindFirstObjectByType<AudioListener>() == null && root.Cam != null) root.Cam.gameObject.AddComponent<AudioListener>();
            sampleRate = AudioSettings.outputSampleRate;
            silence = AudioClip.Create("silence", sampleRate, 1, sampleRate, false);

            // The short sounds are rendered on a worker thread (a few hundred ms in the editor) and turned into clips on
            // the main thread once they are all done; a sound asked for before that is simply not heard.
            var defs = new List<SoundDef>();
            foreach (var d in table.sounds)
                if (d != null && !string.IsNullOrEmpty(d.id)) defs.Add(d);
            int rate = sampleRate;
            bakeWatch = System.Diagnostics.Stopwatch.StartNew();
            System.Func<List<KeyValuePair<SoundDef, float[]>>> render = () =>
            {
                var rendered = new List<KeyValuePair<SoundDef, float[]>>();
                foreach (var d in defs) rendered.Add(new KeyValuePair<SoundDef, float[]>(d, Synth.Render(d, rate)));
                return rendered;
            };
#if UNITY_WEBGL && !UNITY_EDITOR
            // The web build (temporary report builds) has no worker threads.
            bakeJob = System.Threading.Tasks.Task.FromResult(render());
#else
            bakeJob = System.Threading.Tasks.Task.Run(render);
#endif

            int n = Mathf.Max(4, table.poolSize);
            pool = new AudioSource[n];
            poolId = new string[n];
            poolBaseVolume = new float[n];
            poolGroup = new SoundGroup[n];
            poolStarted = new float[n];
            for (int i = 0; i < n; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                pool[i] = src;
            }
            holdDrone = MakeStream<DroneStream>("HoldDrone", 11u);
            holdDrone.SetParams(table.holdDrone);
            blackHoleDrone = MakeStream<DroneStream>("BlackHoleDrone", 23u);
            blackHoleDrone.SetParams(table.blackHoleDrone);
            rain = MakeStream<RainStream>("DustRain", 37u);
            rain.SetParams(table.rain);
            bgm = MakeStream<BgmStream>("Music", 53u);
            bgmDraft = table.Draft(table.bgmDraft) != null ? table.bgmDraft : 0;
            bgm.SetParams(table.Draft(bgmDraft), table.completeScale);
            ApplyMixer(0f);
            root.RunStarted += OnRunStarted;
        }

        System.Threading.Tasks.Task<List<KeyValuePair<SoundDef, float[]>>> bakeJob;
        System.Diagnostics.Stopwatch bakeWatch;

        /// <summary>Takes the worker's rendered sounds into clips once it has finished.</summary>
        void FinishBake()
        {
            if (bakeJob == null || !bakeJob.IsCompleted) return;
            var job = bakeJob;
            bakeJob = null;
            if (job.IsFaulted)
            {
                Debug.LogError("[Sound] baking failed: " + job.Exception);
                return;
            }
            long samples = 0;
            foreach (var kv in job.Result)
            {
                MakeClip(kv.Key.id, kv.Value);
                samples += kv.Value.Length;
            }
            Debug.Log($"[Sound] {clips.Count} sounds baked in {bakeWatch.Elapsed.TotalMilliseconds:F0} ms on a worker thread ({samples / (float)sampleRate:F1}s of audio at {sampleRate} Hz), " +
                      $"{pool.Length} voices, music {(bgmDraft > 0 ? table.Draft(bgmDraft).id : "off")}, muted {root.Settings.muted}");
        }

        T MakeStream<T>(string name, uint seed) where T : SoundStream
        {
            var go = new GameObject(name, typeof(AudioSource));
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<T>();
            s.Init(silence, seed);
            return s;
        }

        AudioClip Bake(SoundDef d) => MakeClip(d.id, Synth.Render(d, sampleRate));

        AudioClip MakeClip(string id, float[] data)
        {
            var clip = AudioClip.Create(id, data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            if (clips.TryGetValue(id, out var old) && old != null) Destroy(old);
            clips[id] = clip;
            return clip;
        }

        // ---------------- playing ----------------

        /// <summary>
        /// Plays a short sound <paramref name="semis"/> semitones off its own pitch, <paramref name="volMul"/> × its volume,
        /// after <paramref name="delaySec"/>. Dropped when the per-second cap says so. Returns true when it played.
        /// </summary>
        public bool Play(string id, float semis = 0f, float volMul = 1f, float delaySec = 0f, bool capped = true)
        {
            if (!Ready) return false;
            var d = table.Get(id);
            if (d == null || !clips.TryGetValue(id, out var clip)) return false;
            if (capped)
            {
                if (!gates.TryGetValue(id, out var gate)) gates[id] = gate = new RateGate();
                if (!gate.TryPass(Time.unscaledTimeAsDouble, d.perSecond)) return false;
            }
            int slot = PickSlot(id, Mathf.Max(1, d.voices));
            var src = pool[slot];
            src.Stop();
            src.clip = clip;
            float jitter = d.pitchJitterSemis > 0f ? (float)(rng.NextDouble() * 2.0 - 1.0) * d.pitchJitterSemis : 0f;
            src.pitch = Mathf.Pow(2f, (semis + jitter) / 12f);
            poolId[slot] = id;
            poolGroup[slot] = d.group;
            poolBaseVolume[slot] = d.volume * volMul;
            poolStarted[slot] = Time.unscaledTime + delaySec;
            src.volume = poolBaseVolume[slot] * GroupGain(d.group);
            if (delaySec > 0f) src.PlayDelayed(delaySec);
            else src.Play();
            if (d.duck > 0f) Duck(d.duck, d.duckHoldSec);
            if (table.logPlays) Debug.Log($"[Sound] {id} {semis:+0.#;-0.#;0} st x{volMul:0.##}");
            if (!string.IsNullOrEmpty(d.alsoPlay) && d.alsoPlay != id) Play(d.alsoPlay, 0f, volMul, delaySec, capped);
            return true;
        }

        /// <summary>A free source; else the oldest of this id once it has its voices; else the oldest of all.</summary>
        int PickSlot(string id, int voices)
        {
            int same = 0, oldestSame = -1, oldest = 0, free = -1;
            for (int i = 0; i < pool.Length; i++)
            {
                bool busy = pool[i].isPlaying || poolStarted[i] > Time.unscaledTime;
                if (!busy)
                {
                    if (free < 0) free = i;
                    continue;
                }
                if (poolId[i] == id)
                {
                    same++;
                    if (oldestSame < 0 || poolStarted[i] < poolStarted[oldestSame]) oldestSame = i;
                }
                if (poolStarted[i] < poolStarted[oldest]) oldest = i;
            }
            if (same >= voices && oldestSame >= 0) return oldestSame;
            return free >= 0 ? free : oldest;
        }

        /// <summary>Dips the music to (1 − <paramref name="depth"/>) for <paramref name="holdSec"/> (30 §1-5).</summary>
        public void Duck(float depth, float holdSec)
        {
            duckTarget = Mathf.Max(duckTarget, Mathf.Clamp01(depth));
            duckHoldLeft = Mathf.Max(duckHoldLeft, holdSec);
        }

        float GroupGain(SoundGroup g) => (g == SoundGroup.Ui ? table.uiGain : table.sfxGain) * root.Settings.sfxVolume;

        /// <summary>Short sounds and live sounds making sound right now (F1 overlay).</summary>
        public int PlayingCount
        {
            get
            {
                if (!Ready) return 0;
                int n = 0;
                foreach (var s in pool) if (s.isPlaying) n++;
                if (holdDrone.Audible) n++;
                if (blackHoleDrone.Audible) n++;
                if (rain.Audible && rain.grainsPerSec > 0.5f) n++;
                if (bgm.Audible && bgm.Params != null) n++;
                return n;
            }
        }

        // ---------------- game events ----------------

        /// <summary>
        /// 30 §2 천체 완성 and ×N 묶음: a bell on the completion scale, lower for higher tiers, with a chord note stacked
        /// on it for every bundle threshold the count has passed.
        /// </summary>
        public void OnBody(int tier, double count, bool bundle, bool firstEver = false)
        {
            if (!Ready) return;
            // 30 §2 새 티어 첫 완성: the chime over the bell, ten times a game.
            if (firstEver) Play(SoundIds.FirstTier);
            int degree = table.TierDegree(tier) + rng.Next(0, Mathf.Max(0, table.completeDegreeSpread) + 1);
            float semis = table.DegreeSemis(degree);
            float vol = 1f + table.completeVolumePerTier * Mathf.Max(0, tier - 1);
            if (!Play(SoundIds.Complete, semis, vol) || !bundle) return;
            int steps = 0;
            if (table.bundleThresholds != null)
                foreach (var th in table.bundleThresholds) if (count >= th) steps++;
            steps = Mathf.Max(1, steps);
            for (int i = 0; i < steps && table.bundleDegrees != null && i < table.bundleDegrees.Length; i++)
                Play(SoundIds.Bundle, table.DegreeSemis(degree + table.bundleDegrees[i]), 1f, table.bundleArpSec * (i + 1), false);
        }

        /// <summary>30 §2 노드 구매 / 관문 구매.</summary>
        public void OnBuy(NodeDef node, int level)
        {
            if (!Ready || node == null) return;
            if (node.IsGate) Play(SoundIds.Gate);
            else Play(SoundIds.NodeBuy, Mathf.Min(table.buyPitchMax, Mathf.Max(0, level - 1) * table.buyPitchPerLevel));
        }

        /// <summary>30 §2 판 끝: the clock ran out.</summary>
        public void OnRunEnd() => Play(SoundIds.RunEnd);

        /// <summary>30 §2 결과 화면 수입 굴림: ticks for <paramref name="seconds"/> (at least SoundTable.rollMinSec).</summary>
        public void StartRoll(float seconds)
        {
            if (!Ready) return;
            rollSec = Mathf.Max(table.rollMinSec, seconds);
            rollAge = 0f;
            rollNext = 0f;
        }

        float rollSec, rollAge = -1f, rollNext;
        int lastPulseSecond = -1;
        bool wasInflow;

        void OnRunStarted()
        {
            lastPulseSecond = -1;
            Play(SoundIds.RunStart);
        }

        /// <summary>30 §2 블랙홀: the drone between the inhale and the release, the music dipped under it.</summary>
        public void SetBlackHole(bool on) => blackHoleOn = on;

        // ---------------- frame ----------------

        void Update()
        {
            if (!Ready) return;
            FinishBake();
            float dt = Time.unscaledDeltaTime;
            bool run = root.Phase == GamePhase.Run && root.Run != null && !root.EndingActive && !root.Paused;

            // Hold: the "woong" on the first frame of a hold, the drone while it lasts.
            bool holding = run && root.Run.holding;
            if (holding && !wasHolding) Play(SoundIds.HoldStart);
            wasHolding = holding;
            float progress = 0f, tierSemis = 0f;
            if (holding) HoldProgress(out progress, out tierSemis);

            // Dust: captures per second, smoothed, into the rain's density.
            int captured = root.Dust.CapturedCount;
            int delta = captured - lastCaptured;
            lastCaptured = captured;
            if (delta < 0 || !run) delta = 0;
            float perSec = dt > 1e-4f ? delta / dt : 0f;
            capturedPerSec += (perSec - capturedPerSec) * Mathf.Clamp01(dt / Mathf.Max(0.01f, table.rain.smoothingSec));
            var rp = table.rain;
            float grains = capturedPerSec > 0.5f ? rp.maxGrainsPerSec * capturedPerSec / (capturedPerSec + Mathf.Max(1f, rp.capturedForHalf)) : 0f;

            bool bh = blackHoleOn && run;
            if (bh) Duck(table.blackHoleDuck, 0.2f);

            // 30 §2 막판: a beat on every whole second of the last lastPulseSec, climbing toward 0.
            if (run && root.Run.timeLeft > 0 && root.Run.timeLeft <= table.lastPulseSec)
            {
                int second = Mathf.CeilToInt((float)root.Run.timeLeft);
                if (second != lastPulseSecond)
                {
                    lastPulseSecond = second;
                    float k = table.lastPulseSec > 1f ? 1f - (second - 1) / (table.lastPulseSec - 1f) : 1f;
                    Play(SoundIds.LastPulse, Mathf.Clamp01(k) * table.lastPulseRise);
                }
            }
            // 30 §2 먼지 맥동: the moment a D5 pulse starts blowing dust in from the edge.
            bool inflow = run && root.Dust.Inflow;
            if (inflow && !wasInflow) Play(SoundIds.DustPulse);
            wasInflow = inflow;
            // 30 §2 수입 굴림.
            if (rollAge >= 0f)
            {
                rollAge += dt;
                if (rollAge >= rollNext)
                {
                    Play(SoundIds.RollTick, Mathf.Clamp01(rollAge / Mathf.Max(0.01f, rollSec)) * table.rollPitchRise);
                    rollNext += 1f / Mathf.Max(1f, table.rollTicksPerSec);
                }
                if (rollAge >= rollSec) rollAge = -1f;
            }

            // The sound board's previews of the live sounds.
            if (previewLeft > 0f)
            {
                previewLeft -= dt;
                previewAge += dt;
                float k = Mathf.Clamp01(previewAge / 2.5f);
                if (previewStream == "hold") { holding = true; progress = k; tierSemis = 0f; }
                else if (previewStream == "rain") grains = rp.maxGrainsPerSec * k;
                else if (previewStream == "blackhole") bh = true;
                if (previewLeft <= 0f) previewStream = null;
            }

            holdDrone.progress = progress;
            holdDrone.semis = tierSemis;
            holdDrone.targetGain = holding ? 1f : 0f;
            blackHoleDrone.targetGain = bh ? 1f : 0f;
            rain.grainsPerSec = grains;
            rain.targetGain = grains > 0f ? 1f : 0f;
            bgm.ring = Mathf.Max(1, root.Meta.unlockedMaxTier);
            bgm.titleMode = root.Title != null && root.Title.IsOpen && !root.Title.Entering;

            // Ducking: down fast, held, back up slowly.
            if (duckHoldLeft > 0f) duckHoldLeft -= dt;
            else duckTarget = 0f;
            float k2 = duckTarget > duckLevel ? dt / Mathf.Max(0.01f, table.duckAttackSec) : dt / Mathf.Max(0.01f, table.duckReleaseSec);
            duckLevel = Mathf.MoveTowards(duckLevel, duckTarget, k2);

            TickDraftSwitch(dt);
            ApplyMixer(dt);
        }

        /// <summary>
        /// How far the held mass is toward the next tier, 0..1, and the semitones for the tiers already reached. At the
        /// top tier it is the share toward the next body.
        /// </summary>
        void HoldProgress(out float progress, out float semis)
        {
            progress = 0f;
            semis = 0f;
            var c = root.celestialTable;
            double mass = root.Run.mass, below = 0;
            int top = root.Meta.unlockedMaxTier;
            for (int t = 1; t <= top; t++)
            {
                var def = c.Get(t);
                if (def == null) break;
                double th = root.Threshold(def);
                if (mass < th)
                {
                    progress = th > below ? (float)((mass - below) / (th - below)) : 0f;
                    semis = (t - 1) * table.holdDrone.semisPerTier;
                    return;
                }
                below = th;
                if (t == top)
                {
                    double share = th > 0 ? mass / th : 0;
                    progress = (float)(share - System.Math.Floor(share));
                    semis = (t - 1) * table.holdDrone.semisPerTier;
                }
            }
        }

        void ApplyMixer(float dt)
        {
            AudioListener.volume = root.Settings.muted ? 0f : Mathf.Clamp01(table.masterGain * root.Settings.masterVolume);
            float sfx = table.sfxGain * root.Settings.sfxVolume;
            holdDrone.targetGain *= sfx;
            blackHoleDrone.targetGain *= sfx;
            rain.targetGain *= sfx;
            float music = bgmDraft > 0 && switchLeft <= 0f ? table.bgmGain * root.Settings.bgmVolume * (1f - duckLevel) : 0f;
            bgm.targetGain = music;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i].isPlaying) pool[i].volume = poolBaseVolume[i] * GroupGain(poolGroup[i]);
        }

        void TickDraftSwitch(float dt)
        {
            if (pendingDraft < 0) return;
            switchLeft -= dt;
            if (switchLeft > 0f) return;
            bgmDraft = pendingDraft;
            pendingDraft = -1;
            switchLeft = 0f;
            bgm.SetParams(table.Draft(bgmDraft), table.completeScale);
        }

        // ---------------- debug (30 §5, A6) ----------------

        /// <summary>M: mute on or off, written to settings.json.</summary>
        public void ToggleMute()
        {
            root.Settings.muted = !root.Settings.muted;
            root.SaveSettings();
            string state = root.Settings.muted ? UIStrings.On : UIStrings.Off;
            root.Hud.ShowToast(string.Format(UIStrings.SoundMuteToast, state));
            Debug.Log("[Sound] mute: " + state + " (settings.json)");
        }

        /// <summary>I: the music draft 1 → 2 → off → 1. Runtime only (a launch starts with SoundTable.bgmDraft).</summary>
        public void CycleBgm()
        {
            if (!Ready) return;
            int count = table.bgm != null ? table.bgm.Length : 0;
            int cur = pendingDraft >= 0 ? pendingDraft : bgmDraft;
            int next = cur >= count ? 0 : cur + 1;
            pendingDraft = next;
            switchLeft = Mathf.Max(0.01f, table.bgmSwitchFadeSec);
            string name = next > 0 ? string.Format(UIStrings.SoundBgmDraft, next, table.Draft(next).note) : UIStrings.Off;
            root.Hud.ShowToast(string.Format(UIStrings.SoundBgmToast, name));
            Debug.Log("[Sound] music: " + (next > 0 ? table.Draft(next).id + " (" + table.Draft(next).note + ")" : "off") +
                      ", ring " + Mathf.Max(1, root.Meta.unlockedMaxTier));
        }

        /// <summary>The sound board's entries: every short sound, then the live ones.</summary>
        int BoardCount => table.sounds.Count + LiveNames.Length;
        static readonly string[] LiveNames = { "hold", "rain", "blackhole" };

        /// <summary>Comma / period: the previous / next entry of the sound board, played at once.</summary>
        public void BoardStep(int by)
        {
            if (!Ready) return;
            int n = BoardCount;
            boardIndex = ((boardIndex < 0 ? (by > 0 ? -1 : 0) : boardIndex) + by + n) % n;
            BoardPlay(false);
        }

        /// <summary>
        /// O: plays the board's entry again, baked afresh from the table first, so a value changed in the inspector is
        /// heard straight away.
        /// </summary>
        public void BoardPlay(bool rebake)
        {
            if (!Ready) return;
            if (boardIndex < 0) boardIndex = 0;
            int n = table.sounds.Count;
            string name, note;
            if (boardIndex < n)
            {
                var d = table.sounds[boardIndex];
                if (rebake) Bake(d);
                if (d.group == SoundGroup.Sfx || d.group == SoundGroup.Ui) Play(d.id, 0f, 1f, 0f, false);
                name = d.id;
                note = d.note;
            }
            else
            {
                if (rebake)
                {
                    holdDrone.SetParams(table.holdDrone);
                    blackHoleDrone.SetParams(table.blackHoleDrone);
                    rain.SetParams(table.rain);
                }
                previewStream = LiveNames[boardIndex - n];
                previewLeft = 3f;
                previewAge = 0f;
                name = previewStream;
                note = previewStream == "hold" ? UIStrings.SoundBoardHold : previewStream == "rain" ? UIStrings.SoundBoardRain : UIStrings.SoundBoardBlackHole;
            }
            root.Hud.ShowToast(string.Format(UIStrings.SoundBoardToast, boardIndex + 1, BoardCount, name, note));
            Debug.Log($"[Sound] board {boardIndex + 1}/{BoardCount}: {name}{(rebake ? " (baked again from the table)" : "")}: {note}");
        }
    }
}
