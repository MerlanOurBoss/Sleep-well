using UnityEngine;

namespace SleepWell
{
    /// <summary>Player settings and records, kept between launches (PlayerPrefs). Volume goes straight to the AudioBus buses.</summary>
    public static class GameSettings
    {
        const string Prefix = "SleepWell.";

        public static float Master { get => Get("Master", 1f); set { Set("Master", value); Apply(); } }
        public static float PlayerVolume { get => Get("Player", 1f); set { Set("Player", value); Apply(); } }
        public static float MonsterVolume { get => Get("Monster", 1f); set { Set("Monster", value); Apply(); } }
        public static float RoomVolume { get => Get("Room", 1f); set { Set("Room", value); Apply(); } }

        /// <summary>Accessibility mode from the concept: classic sleep, pulse and drowsiness bars over the frame.</summary>
        public static bool Bars { get => GetBool("Bars", false); set => SetBool("Bars", value); }
        /// <summary>Control hints at the bottom of the screen while the eyes are open.</summary>
        public static bool Hints { get => GetBool("Hints", true); set => SetBool("Hints", value); }
        public static bool Vibration { get => GetBool("Vibration", true); set => SetBool("Vibration", value); }
        /// <summary>Text size: 0 — 100 %, 1 — 150 %, 2 — 200 % (gamedev:game-ui-ux: scales up to 200 % without loss).</summary>
        public static int TextScale { get => PlayerPrefs.GetInt(Prefix + "TextScale", 0); set => PlayerPrefs.SetInt(Prefix + "TextScale", Mathf.Clamp(value, 0, 2)); }

        public static int BestScore { get => PlayerPrefs.GetInt(Prefix + "BestScore", 0); set => PlayerPrefs.SetInt(Prefix + "BestScore", value); }
        public static int BestNights { get => PlayerPrefs.GetInt(Prefix + "BestNights", 0); set => PlayerPrefs.SetInt(Prefix + "BestNights", value); }

        /// <summary>Tutorial done — "Go to bed" starts night 1 right away.</summary>
        public static bool TutorialDone { get => GetBool("TutorialDone", false); set => SetBool("TutorialDone", value); }
        /// <summary>The game was completed at least once (fell asleep on the final night).</summary>
        public static bool Completed { get => GetBool("Completed", false); set => SetBool("Completed", value); }

        /// <summary>Interface language: "ru" or "en". English by default.</summary>
        public static string Language
        {
            get => PlayerPrefs.GetString(Prefix + "Language", "en");
            set { PlayerPrefs.SetString(Prefix + "Language", value); UiText.Language = value; }
        }

        // Saved run: you can continue from the start of the night you stopped at (minimized the game, quit to the menu).
        /// <summary>Night of the saved run; 0 — no save.</summary>
        public static int SavedNight => PlayerPrefs.GetInt(Prefix + "RunNight", 0);
        public static float SavedScore => PlayerPrefs.GetFloat(Prefix + "RunScore", 0f);
        public static bool SavedDeprived => GetBool("RunDeprived", false);
        /// <summary>The saved night is already running (saved at its start). If the game closed in the middle of it, the night is interrupted.</summary>
        public static bool RunInProgress => GetBool("RunInProgress", false);

        /// <param name="inProgress">true — at the start of a night; false — in the morning, the next night hasn't started yet</param>
        public static void SaveRun(int night, float score, bool deprived, bool inProgress)
        {
            PlayerPrefs.SetInt(Prefix + "RunNight", night);
            PlayerPrefs.SetFloat(Prefix + "RunScore", score);
            SetBool("RunDeprived", deprived);
            SetBool("RunInProgress", inProgress);
            PlayerPrefs.Save();
        }

        public static void ClearRun()
        {
            PlayerPrefs.DeleteKey(Prefix + "RunNight");
            PlayerPrefs.DeleteKey(Prefix + "RunScore");
            PlayerPrefs.DeleteKey(Prefix + "RunDeprived");
            PlayerPrefs.DeleteKey(Prefix + "RunInProgress");
            PlayerPrefs.Save();
        }

        public static void Apply()
        {
            UiText.Language = Language;
            AudioBus.SetMaster(Master);
            AudioBus.SetSlider(Bus.Player, PlayerVolume);
            AudioBus.SetSlider(Bus.Monster, MonsterVolume);
            AudioBus.SetSlider(Bus.Room, RoomVolume);
            AudioBus.SetSlider(Bus.UI, 1f);
        }

        public static void Save() => PlayerPrefs.Save();

        static float Get(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);
        static void Set(string key, float value) => PlayerPrefs.SetFloat(Prefix + key, Mathf.Clamp01(value));
        static bool GetBool(string key, bool fallback) => PlayerPrefs.GetInt(Prefix + key, fallback ? 1 : 0) != 0;
        static void SetBool(string key, bool value) => PlayerPrefs.SetInt(Prefix + key, value ? 1 : 0);
    }
}
