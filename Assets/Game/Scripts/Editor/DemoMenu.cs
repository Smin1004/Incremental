using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Incremental.EditorTools
{
    /// <summary>
    /// 31 (19th pass): the booth demo in the editor. A switch that plays the demo in the editor (the editor has no
    /// command line), the DemoProfile asset hooked to GameRoot, and the demo build: a release (not development) Windows
    /// build made with DEMO_BUILD, so it always starts as the demo, plus Demo.bat next to it.
    /// </summary>
    public static class DemoMenu
    {
        const string ProfilePath = "Assets/Game/Data/DemoProfile.asset";
        const string PrefabPath = "Assets/Game/GameRoot.prefab";
        const string SwitchMenu = "Incremental/Demo/Demo Mode In Editor";
        public const string BuildDir = "Builds/Demo";

        [MenuItem(SwitchMenu)]
        static void Toggle()
        {
            bool on = !EditorPrefs.GetBool(Demo.EditorPrefKey, false);
            EditorPrefs.SetBool(Demo.EditorPrefKey, on);
            Debug.Log("[Demo] demo mode in the editor: " + (on ? "on (next play)" : "off"));
        }

        [MenuItem(SwitchMenu, true)]
        static bool ToggleCheck()
        {
            Menu.SetChecked(SwitchMenu, EditorPrefs.GetBool(Demo.EditorPrefKey, false));
            return true;
        }

        /// <summary>Creates DemoProfile.asset if missing and puts it on the GameRoot prefab. Returns the profile.</summary>
        [MenuItem("Incremental/Demo/Create And Hook Demo Profile")]
        public static DemoProfile EnsureProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<DemoProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<DemoProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[Demo] created " + ProfilePath);
            }
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var root = prefab.GetComponent<GameRoot>();
                if (root != null && root.demoProfile != profile)
                {
                    root.demoProfile = profile;
                    PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
                    Debug.Log("[Demo] GameRoot.prefab: demoProfile set");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
            return profile;
        }

        /// <summary>The demo build: release Windows 64, DEMO_BUILD, into Builds/Demo, with Demo.bat. Returns the result.</summary>
        [MenuItem("Incremental/Demo/Build Demo (Windows)")]
        public static BuildResult BuildDemo()
        {
            EnsureProfile();
            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = BuildDir + "/Incremental.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "DEMO_BUILD" },
            };
            var report = BuildPipeline.BuildPlayer(options);
            var r = report.summary.result;
            if (r == BuildResult.Succeeded)
            {
                // Runs the demo windowed full screen (borderless) at the monitor's size; -demo is redundant in this
                // build but keeps the file meaningful if it is copied next to the main build.
                File.WriteAllText(Path.Combine(BuildDir, "Demo.bat"),
                    "@echo off\r\ncd /d \"%~dp0\"\r\nstart \"\" \"Incremental.exe\" -demo -screen-fullscreen 1 -window-mode borderless\r\n");
            }
            Debug.Log($"[Demo] demo build {r}: {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime.TotalSeconds:0} s -> {BuildDir}");
            return r;
        }
    }
}
