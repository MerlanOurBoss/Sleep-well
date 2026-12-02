using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SleepWell.EditorTools
{
    // Builds for itch.io (gamedev:itch-publish): a portable folder with exactly what the player runs — no installer,
    // no archives inside (butler compresses and sends only the difference itself), no debug symbols.
    //   Sleep Well → Build → Windows (itch.io)  — Builds/itch/windows, channel "windows"
    //   Sleep Well → Build → Android (itch.io)  — Builds/itch/android, channel "android" (needs the Android module in Unity Hub)
    // Upload — Tools/itch-push.ps1 (--dry-run first). No WebGL build: the spatial sound goes through OnAudioFilterRead,
    // and Unity's browser build doesn't have it.
    public static class ItchBuild
    {
        const string Root = "Builds/itch";
        const string Exe = "SleepTight";
        static readonly string[] Scenes = { "Assets/_Project/Scenes/Prototype.unity" };

        [MenuItem("Sleep Well/Build/Windows (itch.io)")]
        public static void Windows()
        {
            string dir = Path.Combine(Root, "windows");
            if (!Build(BuildTarget.StandaloneWindows64, Path.Combine(dir, Exe + ".exe"), dir)) return;
            // Burst debug data, IL2CPP sources ("…BackUpThisFolder_ButDontShipItWithYourGame") and symbols aren't needed by the player
            foreach (var d in Directory.GetDirectories(dir, "*DoNotShip*")) Directory.Delete(d, true);
            foreach (var d in Directory.GetDirectories(dir, "*DontShip*")) Directory.Delete(d, true);
            foreach (var f in Directory.GetFiles(dir, "*.pdb", SearchOption.AllDirectories)) File.Delete(f);
            // the itch app launches what the manifest points to
            File.WriteAllText(Path.Combine(dir, ".itch.toml"),
                "[[actions]]\nname = \"play\"\npath = \"" + Exe + ".exe\"\n");
            Debug.Log($"Sleep Well: Windows build for itch.io ready in {dir} (version {PlayerSettings.bundleVersion})");
        }

        [MenuItem("Sleep Well/Build/Android (itch.io)")]
        public static void Android()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("Sleep Well: the Android Build Support module is not installed — add it in Unity Hub (Installs → 6000.6.5f1 → Add modules).");
                return;
            }
            string dir = Path.Combine(Root, "android");
            if (Build(BuildTarget.Android, Path.Combine(dir, Exe + ".apk"), dir))
                Debug.Log($"Sleep Well: Android build for itch.io ready in {dir} (version {PlayerSettings.bundleVersion})");
        }

        static bool Build(BuildTarget target, string path, string dir)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);   // only this build in the folder
            Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            });
            var s = report.summary;
            if (s.result != BuildResult.Succeeded)
            {
                Debug.LogError($"Sleep Well: build {target} failed — {s.result}, errors: {s.totalErrors}");
                return false;
            }
            Debug.Log($"Sleep Well: build {target} — {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0} s");
            return true;
        }
    }
}
