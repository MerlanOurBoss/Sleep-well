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

        /// <summary>Обучение пройдено — «Лечь спать» сразу начинает ночь 1.</summary>
        public static bool TutorialDone { get => GetBool("TutorialDone", false); set => SetBool("TutorialDone", value); }
        /// <summary>Игра пройдена хоть раз (уснул в финальную ночь).</summary>
        public static bool Completed { get => GetBool("Completed", false); set => SetBool("Completed", value); }

        /// <summary>Язык интерфейса: «ru» или «en». По умолчанию — по языку системы.</summary>
        public static string Language
        {
            get => PlayerPrefs.GetString(Prefix + "Language", SystemLanguage());
            set { PlayerPrefs.SetString(Prefix + "Language", value); UiText.Language = value; }
        }

        static string SystemLanguage() => Application.systemLanguage is UnityEngine.SystemLanguage.Russian
            or UnityEngine.SystemLanguage.Ukrainian or UnityEngine.SystemLanguage.Belarusian ? "ru" : "en";

        // Сохранённый забег: продолжить можно с начала ночи, в которой остановился (свернул игру, вышел в меню).
        /// <summary>Ночь сохранённого забега; 0 — сохранения нет.</summary>
        public static int SavedNight => PlayerPrefs.GetInt(Prefix + "RunNight", 0);
        public static float SavedScore => PlayerPrefs.GetFloat(Prefix + "RunScore", 0f);
        public static bool SavedDeprived => GetBool("RunDeprived", false);

        public static void SaveRun(int night, float score, bool deprived)
        {
            PlayerPrefs.SetInt(Prefix + "RunNight", night);
            PlayerPrefs.SetFloat(Prefix + "RunScore", score);
            SetBool("RunDeprived", deprived);
            PlayerPrefs.Save();
        }

        public static void ClearRun()
        {
            PlayerPrefs.DeleteKey(Prefix + "RunNight");
            PlayerPrefs.DeleteKey(Prefix + "RunScore");
            PlayerPrefs.DeleteKey(Prefix + "RunDeprived");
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
