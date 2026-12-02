using System.Collections.Generic;

namespace SleepWell
{
    /// <summary>
    /// All interface strings in one place (gamedev:game-ui-ux: strings separate from layout), English and Russian.
    /// Key — the element name in GameUI.uxml or a format. Language — GameSettings.Language ("en" / "ru"); a string missing in
    /// the chosen language falls back to English, and if that is missing too — to the key itself (so a gap is visible at once).
    /// </summary>
    public static class UiText
    {
        /// <summary>Current language: "en" or "ru".</summary>
        public static string Language = "en";

        static readonly Dictionary<string, string> Ru = new()
        {
            ["gameTitle"] = "Спи спокойно",
            ["titleHint"] = "Играть лучше в наушниках",
            ["continueButton"] = "Продолжить · ночь {0}",
            ["startButton"] = "Лечь спать",
            ["tutorialButton"] = "Обучение",
            ["headphonesButton"] = "Проверить наушники",
            ["settingsButton"] = "Настройки",
            ["quitButton"] = "Выйти",
            ["recordLabel"] = "Рекорд: {0} ноч. · {1} очк.",
            ["completedMark"] = " · пройдено",
            ["headphonesLeft"] = "Слева…",
            ["headphonesRight"] = "…справа",

            ["pauseTitle"] = "Пауза",
            ["resumeButton"] = "Продолжить",
            ["pauseSettingsButton"] = "Настройки",
            ["pauseMenuButton"] = "В главное меню",
            ["pauseWarning"] = "Выйдешь посреди ночи — она не в счёт:\nбудто ты так и не уснул.",
            ["forfeitHint"] = "Ночь прервана — ты так и не уснул. Следующая будет тяжелее.",
            ["forfeitLostHint"] = "Ночь прервана — вторая без сна. Забег окончен.",

            ["settingsTitle"] = "Настройки",
            ["masterSlider"] = "Общая громкость",
            ["playerSlider"] = "Сердце и дыхание",
            ["monsterSlider"] = "Существо",
            ["roomSlider"] = "Комната",
            ["barsToggle"] = "Шкалы сна и пульса",
            ["hintsToggle"] = "Подсказки управления",
            ["vibrationToggle"] = "Вибрация",
            ["languageButton"] = "Язык: Русский",
            ["textSizeButton"] = "Размер текста: {0}",
            ["backButton"] = "Назад",

            ["morningTitle"] = "Дзынь! Утро.",
            ["morningStats"] = "Ночь {0} пройдена за {1} с\nЗа ночь: {2}\nВсего: {3}",
            ["deprivedBonus"] = "На пределе! Очки ×1.5 и бонус за сон после бессонной ночи",
            ["sleeplessTitle"] = "06:00. Ты так и не уснул.",
            ["sleeplessStats"] = "Следующая ночь будет тяжелее: веки тяжёлые, пульс выше,\nчасам и ушам верить нельзя.\nНе уснёшь и в неё — конец.\nВсего: {0}",
            ["finalSleeplessStats"] = "Последнюю ночь надо проспать.\nОна повторится — уже без сил.\nНе уснёшь и в неё — конец.\nВсего: {0}",
            ["tutorialDoneTitle"] = "Обучение пройдено",
            ["tutorialDoneStats"] = "Дальше — по-настоящему:\nсердце может не выдержать,\nа до рассвета десять ночей.",
            // Teaser before a night that brings something new (NightEvents)
            ["teaser2"] = "Ночью кто-то ходит по коридору.",
            ["teaser4"] = "В шкафу что-то шевелится.",
            ["teaser6"] = "Он знает, как тебя зовут. Не отвечай.",
            ["teaser7"] = "В коридоре стоит старый телефон. Он ещё работает.",
            ["teaser8"] = "На тумбочке появилась шкатулка. Ты её не покупал.",
            ["teaser9"] = "Ты закрывал дверь. Точно закрывал.",
            ["teaserFinal"] = "Последняя ночь. Он больше не уйдёт, когда ты откроешь глаза.",
            ["nextNightButton"] = "Следующая ночь",
            ["morningMenuButton"] = "В главное меню",

            ["endingTitle"] = "Утро. Солнце.",
            ["endingText"] = "Ты выспался.\nДесять ночей он стоял у кровати и ждал,\nкогда ты откроешь глаза. А ты уснул.\nЭтой ночью он не пришёл.",
            ["endingStats"] = "Очки: {0}",
            ["endingRetryButton"] = "Начать заново",
            ["endingMenuButton"] = "В главное меню",
            ["endingCredits"] = "«Спи спокойно» · спасибо, что не открывал глаза",

            ["deathHeart"] = "Сердце не выдержало.",
            ["deathParalysis"] = "Ты так и не пошевелился.",
            ["deathNoSleep"] = "06:00\nТы не спал двое суток.",
            ["gameOverStats"] = "Ночей проспано: {0}\nОчки: {1}",
            ["newRecord"] = "Новый рекорд!",
            ["retryButton"] = "Ещё одна ночь",
            ["gameOverMenuButton"] = "В главное меню",

            ["paralysisPrompt"] = "Не можешь пошевелиться. Дыши ровно — {2}\nРовных вдохов: {0}/{1}",
            ["breathControlKeyboard"] = "держи пробел на вдохе, отпусти на выдохе",
            ["breathControlTouch"] = "держи палец на вдохе, отпусти на выдохе",
            ["breathReady"] = "Слушай…",
            ["breathIn"] = "Вдох",
            ["breathOut"] = "Выдох",
            ["microsleepKeyboard"] = "Проваливаешься в сон…\nПробел — очнуться!",
            ["microsleepTouch"] = "Проваливаешься в сон…\nКоснись экрана — очнуться!",
            ["deprivedLabel"] = "Недосып",
            ["hintKeyboard"] = "Пробел (держать) — закрыть глаза · отпустить — резко · Shift+отпустить — плавно · S — одеяло · держать клик справа или C — часы · Esc — пауза",
            ["hintTouch"] = "Держи палец — глаза закрыты · сдвинь вверх и отпусти — плавно · второй палец вниз — одеяло · держи палец справа — часы",
            ["hintClosed"] = "Тепло под веками растёт — ты засыпаешь · сердце громче — он ближе · загудело в ушах — открывай плавно",
            ["barSleep"] = "Сон",
            ["barPulse"] = "Пульс",
            ["barDrowsiness"] = "Дрёма",

            // Tutorial (night 0). Phone variants have the Touch suffix.
            ["tutClose"] = "Закрой глаза: держи пробел",
            ["tutCloseTouch"] = "Закрой глаза: держи палец на экране",
            ["tutHold"] = "Тепло под веками — это сон, он копится.\nСердце громче — он подходит ближе.",
            ["tutOpen"] = "Хватит. Открой глаза: отпусти пробел",
            ["tutOpenTouch"] = "Хватит. Открой глаза: отпусти палец",
            ["tutCloseAgain"] = "Снова закрой глаза",
            ["tutSmooth"] = "Если загудело в ушах, резко открывать опасно — паралич.\nОткрой плавно: держи Shift и отпусти пробел",
            ["tutSmoothTouch"] = "Если загудело в ушах, резко открывать опасно — паралич.\nОткрой плавно: сдвинь палец вверх и отпусти",
            ["tutBlanket"] = "Нога высунулась из-под одеяла — он может схватить.\nПоправь одеяло: S",
            ["tutBlanketTouch"] = "Нога высунулась из-под одеяла — он может схватить.\nПоправь одеяло: проведи вторым пальцем вниз",
            ["tutClock"] = "Сколько до рассвета? Держи C — посмотри на часы",
            ["tutClockTouch"] = "Сколько до рассвета? Держи палец справа — посмотри на часы",
            ["tutSleep"] = "Теперь усни: копи сон до конца.\nЗдесь он тебя не тронет.",
        };

        static readonly Dictionary<string, string> En = new()
        {
            ["gameTitle"] = "Sleep Tight",
            ["titleHint"] = "Best played with headphones",
            ["continueButton"] = "Continue · night {0}",
            ["startButton"] = "Go to bed",
            ["tutorialButton"] = "Tutorial",
            ["headphonesButton"] = "Test headphones",
            ["settingsButton"] = "Settings",
            ["quitButton"] = "Quit",
            ["recordLabel"] = "Best: {0} nights · {1} pts",
            ["completedMark"] = " · completed",
            ["headphonesLeft"] = "Left…",
            ["headphonesRight"] = "…right",

            ["pauseTitle"] = "Paused",
            ["resumeButton"] = "Resume",
            ["pauseSettingsButton"] = "Settings",
            ["pauseMenuButton"] = "Main menu",
            ["pauseWarning"] = "Leave in the middle of the night and it won't count:\nas if you never fell asleep.",
            ["forfeitHint"] = "Night interrupted — you never fell asleep. The next one will be harder.",
            ["forfeitLostHint"] = "Night interrupted — the second one without sleep. The run is over.",

            ["settingsTitle"] = "Settings",
            ["masterSlider"] = "Master volume",
            ["playerSlider"] = "Heart and breath",
            ["monsterSlider"] = "Creature",
            ["roomSlider"] = "Room",
            ["barsToggle"] = "Sleep and pulse bars",
            ["hintsToggle"] = "Control hints",
            ["vibrationToggle"] = "Vibration",
            ["languageButton"] = "Language: English",
            ["textSizeButton"] = "Text size: {0}",
            ["backButton"] = "Back",

            ["morningTitle"] = "Ring! Morning.",
            ["morningStats"] = "Night {0} survived in {1} s\nThis night: {2}\nTotal: {3}",
            ["deprivedBonus"] = "On the edge! ×1.5 points and a bonus for sleeping after a sleepless night",
            ["sleeplessTitle"] = "6:00. You never fell asleep.",
            ["sleeplessStats"] = "The next night will be harder: heavy eyelids, a faster heart,\nand you can't trust the clock or your ears.\nStay awake again and it's over.\nTotal: {0}",
            ["finalSleeplessStats"] = "You have to sleep through the last night.\nIt will repeat — and you're exhausted.\nStay awake again and it's over.\nTotal: {0}",
            ["tutorialDoneTitle"] = "Tutorial complete",
            ["tutorialDoneStats"] = "Now it's real:\nyour heart can give out,\nand there are ten nights until dawn.",
            ["teaser2"] = "Someone walks the hallway at night.",
            ["teaser4"] = "Something moves inside the wardrobe.",
            ["teaser6"] = "He knows your name. Don't answer.",
            ["teaser7"] = "There's an old phone in the hallway. It still works.",
            ["teaser8"] = "A music box appeared on the nightstand. You never bought one.",
            ["teaser9"] = "You closed the door. You're sure you did.",
            ["teaserFinal"] = "The last night. He won't leave when you open your eyes anymore.",
            ["nextNightButton"] = "Next night",
            ["morningMenuButton"] = "Main menu",

            ["endingTitle"] = "Morning. Sunlight.",
            ["endingText"] = "You slept.\nFor ten nights he stood by the bed, waiting\nfor you to open your eyes. You fell asleep instead.\nTonight he didn't come.",
            ["endingStats"] = "Score: {0}",
            ["endingRetryButton"] = "Start over",
            ["endingMenuButton"] = "Main menu",
            ["endingCredits"] = "Sleep Tight · thank you for keeping your eyes shut",

            ["deathHeart"] = "Your heart gave out.",
            ["deathParalysis"] = "You never moved again.",
            ["deathNoSleep"] = "6:00\nTwo days without sleep.",
            ["gameOverStats"] = "Nights slept: {0}\nScore: {1}",
            ["newRecord"] = "New record!",
            ["retryButton"] = "One more night",
            ["gameOverMenuButton"] = "Main menu",

            ["paralysisPrompt"] = "You can't move. Breathe evenly — {2}\nEven breaths: {0}/{1}",
            ["breathControlKeyboard"] = "hold Space to breathe in, release to breathe out",
            ["breathControlTouch"] = "hold your finger to breathe in, release to breathe out",
            ["breathReady"] = "Listen…",
            ["breathIn"] = "In",
            ["breathOut"] = "Out",
            ["microsleepKeyboard"] = "You're drifting off…\nSpace — wake up!",
            ["microsleepTouch"] = "You're drifting off…\nTap the screen — wake up!",
            ["deprivedLabel"] = "Sleep-deprived",
            ["hintKeyboard"] = "Space (hold) — close eyes · release — snap open · Shift+release — open slowly · S — blanket · hold right click or C — clock · Esc — pause",
            ["hintTouch"] = "Hold a finger — eyes closed · slide up and release — open slowly · second finger down — blanket · hold on the right — clock",
            ["hintClosed"] = "Warmth under your eyelids grows — you're falling asleep · louder heart — he's closer · ringing in your ears — open slowly",
            ["barSleep"] = "Sleep",
            ["barPulse"] = "Pulse",
            ["barDrowsiness"] = "Drowsiness",

            ["tutClose"] = "Close your eyes: hold Space",
            ["tutCloseTouch"] = "Close your eyes: hold a finger on the screen",
            ["tutHold"] = "The warmth under your eyelids is sleep building up.\nA louder heart means he's getting closer.",
            ["tutOpen"] = "That's enough. Open your eyes: release Space",
            ["tutOpenTouch"] = "That's enough. Open your eyes: lift your finger",
            ["tutCloseAgain"] = "Close your eyes again",
            ["tutSmooth"] = "When your ears ring, snapping your eyes open is dangerous — paralysis.\nOpen slowly: hold Shift and release Space",
            ["tutSmoothTouch"] = "When your ears ring, snapping your eyes open is dangerous — paralysis.\nOpen slowly: slide your finger up and release",
            ["tutBlanket"] = "Your leg slipped out from under the blanket — he can grab it.\nFix the blanket: S",
            ["tutBlanketTouch"] = "Your leg slipped out from under the blanket — he can grab it.\nFix the blanket: swipe down with a second finger",
            ["tutClock"] = "How long until dawn? Hold C to look at the clock",
            ["tutClockTouch"] = "How long until dawn? Hold on the right side to look at the clock",
            ["tutSleep"] = "Now fall asleep: fill up your sleep.\nHe won't touch you here.",
        };

        static Dictionary<string, string> Current => Language == "ru" ? Ru : En;

        public static bool Has(string key) => Current.ContainsKey(key) || En.ContainsKey(key);

        public static string Get(string key) =>
            Current.TryGetValue(key, out var s) ? s : En.TryGetValue(key, out var en) ? en : key;

        public static string Format(string key, params object[] args) => string.Format(Get(key), args);
    }
}
