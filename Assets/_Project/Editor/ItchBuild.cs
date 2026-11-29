using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SleepWell.EditorTools
{
    // Сборки для itch.io (gamedev:itch-publish): портативная папка, ровно то, что запускает игрок, — без установщика,
    // без архивов внутри (butler сам сжимает и шлёт только разницу), без отладочных символов.
    //   Sleep Well → Build → Windows (itch.io)  — Builds/itch/windows, канал «windows»
    //   Sleep Well → Build → Android (itch.io)  — Builds/itch/android, канал «android» (нужен модуль Android в Unity Hub)
    // Заливка — Tools/itch-push.ps1 (сначала --dry-run). WebGL не собираем: объёмный звук идёт через OnAudioFilterRead,
    // а в браузерной сборке Unity его нет.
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
            // отладочные данные Burst, исходники IL2CPP («…BackUpThisFolder_ButDontShipItWithYourGame») и символы игроку не нужны
            foreach (var d in Directory.GetDirectories(dir, "*DoNotShip*")) Directory.Delete(d, true);
            foreach (var d in Directory.GetDirectories(dir, "*DontShip*")) Directory.Delete(d, true);
            foreach (var f in Directory.GetFiles(dir, "*.pdb", SearchOption.AllDirectories)) File.Delete(f);
            // приложение itch запускает то, что указано в манифесте
            File.WriteAllText(Path.Combine(dir, ".itch.toml"),
                "[[actions]]\nname = \"play\"\npath = \"" + Exe + ".exe\"\n");
            Debug.Log($"Sleep Well: Windows build for itch.io ready in {dir} (version {PlayerSettings.bundleVersion})");
        }

        [MenuItem("Sleep Well/Build/Android (itch.io)")]
        public static void Android()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("Sleep Well: модуль Android Build Support не установлен — добавь его в Unity Hub (Installs → 6000.6.5f1 → Add modules).");
                return;
            }
            string dir = Path.Combine(Root, "android");
            if (Build(BuildTarget.Android, Path.Combine(dir, Exe + ".apk"), dir))
                Debug.Log($"Sleep Well: Android build for itch.io ready in {dir} (version {PlayerSettings.bundleVersion})");
        }

        static bool Build(BuildTarget target, string path, string dir)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);   // в папке — только эта сборка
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
