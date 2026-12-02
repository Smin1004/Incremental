using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace Incremental.EditorTools
{
    /// <summary>
    /// Incremental/Demo menu: enters play mode, adds <see cref="DemoReel"/> to the game and records it with the Unity
    /// Recorder (1920×1080, 60 fps constant, H.264 MP4 with the game's audio) into Captures/DemoReel/. The recording
    /// stops and play mode ends by itself when the reel finishes. The save is overwritten during the reel: copy the
    /// developer's save away before and put it back after.
    /// </summary>
    [InitializeOnLoad]
    static class DemoReelRecorder
    {
        const string PendingKey = "Incremental.DemoReel.Pending";
        const string ScaleKey = "Incremental.DemoReel.LengthScale";
        const string NameKey = "Incremental.DemoReel.FileName";

        static RecorderController controller;

        static DemoReelRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Tick;
        }

        [MenuItem("Incremental/Demo/Record Demo Reel (3 min)")]
        static void RecordFull() => Request(1f, "Incremental_play");

        [MenuItem("Incremental/Demo/Record Demo Reel Preview (x0.25)")]
        static void RecordPreview() => Request(0.25f, "Incremental_play_preview");

        static void Request(float scale, string fileName)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[DemoReel] stop play mode first");
                return;
            }
            SessionState.SetBool(PendingKey, true);
            SessionState.SetFloat(ScaleKey, scale);
            SessionState.SetString(NameKey, fileName);
            Debug.Log($"[DemoReel] recording requested: x{scale}, {fileName}.mp4");
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                var root = Object.FindFirstObjectByType<GameRoot>();
                if (root == null)
                {
                    Debug.LogError("[DemoReel] no GameRoot in the scene");
                    return;
                }
                var reel = root.gameObject.AddComponent<DemoReel>();
                reel.lengthScale = SessionState.GetFloat(ScaleKey, 1f);
                StartRecorder(SessionState.GetString(NameKey, "Incremental_play"));
                reel.Begin(root);
            }
            else if (change == PlayModeStateChange.ExitingPlayMode && controller != null)
            {
                Stop();
            }
        }

        static void StartRecorder(string fileName)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Captures", "DemoReel"));
            Directory.CreateDirectory(dir);

            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "DemoReel";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
            };
            movie.CaptureAudio = true;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.OutputFile = Path.Combine(dir, fileName);
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.FrameRate = 60f;
            settings.CapFrameRate = true;

            controller = new RecorderController(settings);
            controller.PrepareRecording();
            bool ok = controller.StartRecording();
            Debug.Log($"[DemoReel] recorder {(ok ? "started" : "FAILED to start")}: {movie.OutputFile}.mp4");
        }

        static void Tick()
        {
            if (controller == null || !EditorApplication.isPlaying) return;
            if (!DemoReel.Finished) return;
            Debug.Log("[DemoReel] reel finished; stopping the recorder and play mode");
            Stop();
            EditorApplication.isPlaying = false;
        }

        static void Stop()
        {
            if (controller == null) return;
            if (controller.IsRecording()) controller.StopRecording();
            controller = null;
        }
    }
}
