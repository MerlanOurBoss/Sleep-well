using UnityEngine;

namespace SleepWell
{
    /// <summary>Настройки игрока и рекорды — между запусками (PlayerPrefs). Громкость сразу уходит в шины AudioBus.</summary>
    public static class GameSettings
    {
        const string Prefix = "SleepWell.";

        public static float Master { get => Get("Master", 1f); set { Set("Master", value); Apply(); } }
        public static float PlayerVolume { get => Get("Player", 1f); set { Set("Player", value); Apply(); } }
        public static float MonsterVolume { get => Get("Monster", 1f); set { Set("Monster", value); Apply(); } }
        public static float RoomVolume { get => Get("Room", 1f); set { Set("Room", value); Apply(); } }

        /// <summary>Режим доступности из концепта: классические шкалы сна, пульса и дрёмы поверх кадра.</summary>
        public static bool Bars { get => GetBool("Bars", false); set => SetBool("Bars", value); }
        /// <summary>Подсказки управления внизу экрана, пока глаза открыты.</summary>
        public static bool Hints { get => GetBool("Hints", true); set => SetBool("Hints", value); }
        public static bool Vibration { get => GetBool("Vibration", true); set => SetBool("Vibration", value); }
        /// <summary>Размер текста: 0 — 100 %, 1 — 150 %, 2 — 200 % (gamedev:game-ui-ux: масштаб до 200 % без потерь).</summary>
        public static int TextScale { get => PlayerPrefs.GetInt(Prefix + "TextScale", 0); set => PlayerPrefs.SetInt(Prefix + "TextScale", Mathf.Clamp(value, 0, 2)); }

        public static int BestScore { get => PlayerPrefs.GetInt(Prefix + "BestScore", 0); set => PlayerPrefs.SetInt(Prefix + "BestScore", value); }
        public static int BestNights { get => PlayerPrefs.GetInt(Prefix + "BestNights", 0); set => PlayerPrefs.SetInt(Prefix + "BestNights", value); }

        public static void Apply()
        {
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
