using System.Collections.Generic;

namespace SleepWell
{
    /// <summary>
    /// Все строки интерфейса в одном месте (gamedev:game-ui-ux: строки отдельно от вёрстки).
    /// Ключ — имя элемента в GameUI.uxml или формат. Для перевода — заменить таблицу на Unity Localization.
    /// </summary>
    public static class UiText
    {
        static readonly Dictionary<string, string> Ru = new()
        {
            ["gameTitle"] = "Спи спокойно",
            ["titleHint"] = "Играть лучше в наушниках",
            ["startButton"] = "Лечь спать",
            ["headphonesButton"] = "Проверить наушники",
            ["settingsButton"] = "Настройки",
            ["quitButton"] = "Выйти",
            ["recordLabel"] = "Рекорд: {0} ноч. · {1} очк.",
            ["headphonesLeft"] = "Слева…",
            ["headphonesRight"] = "…справа",

            ["pauseTitle"] = "Пауза",
            ["resumeButton"] = "Продолжить",
            ["pauseSettingsButton"] = "Настройки",
            ["pauseMenuButton"] = "В главное меню",

            ["settingsTitle"] = "Настройки",
            ["masterSlider"] = "Общая громкость",
            ["playerSlider"] = "Сердце и дыхание",
            ["monsterSlider"] = "Существо",
            ["roomSlider"] = "Комната",
            ["barsToggle"] = "Шкалы сна и пульса",
            ["hintsToggle"] = "Подсказки управления",
            ["vibrationToggle"] = "Вибрация",
            ["textSizeButton"] = "Размер текста: {0}",
            ["backButton"] = "Назад",

            ["morningTitle"] = "Дзынь! Утро.",
            ["morningStats"] = "Ночь {0} пройдена за {1} с\nЗа ночь: {2}\nВсего: {3}",
            ["deprivedBonus"] = "На пределе! Очки ×1.5 и бонус за сон после бессонной ночи",
            ["sleeplessTitle"] = "06:00. Ты так и не уснул.",
            ["sleeplessStats"] = "Следующая ночь будет тяжелее: веки тяжёлые, пульс выше,\nчасам и ушам верить нельзя.\nНе уснёшь и в неё — конец.\nВсего: {0}",
            ["nextNightButton"] = "Следующая ночь",
            ["morningMenuButton"] = "В главное меню",

            ["deathHeart"] = "Сердце не выдержало.",
            ["deathParalysis"] = "Ты так и не пошевелился.",
            ["deathNoSleep"] = "06:00\nТы не спал двое суток.",
            ["gameOverStats"] = "Ночей проспано: {0}\nОчки: {1}",
            ["newRecord"] = "Новый рекорд!",
            ["retryButton"] = "Ещё одна ночь",
            ["gameOverMenuButton"] = "В главное меню",

            ["paralysisPrompt"] = "Не можешь пошевелиться.\nЖми в ритм сердца  {0}/{1}",
            ["microsleepKeyboard"] = "Проваливаешься в сон…\nПробел — очнуться!",
            ["microsleepTouch"] = "Проваливаешься в сон…\nКоснись экрана — очнуться!",
            ["deprivedLabel"] = "Недосып",
            ["hintKeyboard"] = "Пробел (держать) — закрыть глаза · отпустить — резко · Shift+отпустить — плавно · S — одеяло · держать клик справа или C — часы · Esc — пауза",
            ["hintTouch"] = "Держи палец — глаза закрыты · сдвинь вверх и отпусти — плавно · второй палец вниз — одеяло · держи палец справа — часы",
            ["barSleep"] = "Сон",
            ["barPulse"] = "Пульс",
            ["barDrowsiness"] = "Дрёма",
        };

        public static string Get(string key) => Ru.TryGetValue(key, out var s) ? s : key;
        public static string Format(string key, params object[] args) => string.Format(Get(key), args);
    }
}
