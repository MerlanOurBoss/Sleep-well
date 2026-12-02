using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SleepWell
{
    /// <summary>
    /// The whole game interface (UI Toolkit, GameUI.uxml/uss) per gamedev:game-ui-ux:
    ///   • one scale — GamePanelSettings (1920×1080, match width and height 0.5);
    ///   • what matters is inside the safe area (notch, rounded corners), recomputed on resize;
    ///   • screens are a stack: title, game, pause, settings, morning, game over; only the top one takes input,
    ///     the one below is disabled (focus doesn't leave a modal), focus returns on close;
    ///   • when a screen opens, focus goes to the first button — menus work with a gamepad and a keyboard;
    ///   • the HUD updates on NightController events, not by polling.
    /// Also here: the tutorial night (TutorialGuide), the finale (the "Morning. Sunlight." screen), continuing a run from the start of a night
    /// (GameSettings.SaveRun — at the start of every night; minimizing on a phone pauses), language (UiText).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameUI : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] Monster monster;
        [SerializeField] DawnLight dawn;
        [SerializeField] HeadTurn head;

        VisualElement root, effectsLayer, safeArea, hud, titleScreen, pauseScreen, settingsScreen, morningScreen, gameOverScreen, endingScreen;
        Label multiplierLabel, paralysisPrompt, hintLabel, recordLabel, titleHint, barsInfo;
        Label morningTitle, morningStats, morningRecord, gameOverTitle, gameOverStats, gameOverRecord, deprivedLabel;
        VisualElement barsPanel, sleepFill, pulseFill, drowsinessFill, breathGuide, breathRing;
        Label breathLabel, tutorialLabel, endingStats;
        Button textSizeButton, languageButton, continueButton;
        TutorialGuide tutorial;
        Toggle barsToggle;
        ScreenEffects fx;
        IVisualElementScheduledItem barsJob;
        readonly List<VisualElement> stack = new();
        readonly Dictionary<VisualElement, Focusable> lastFocus = new();
        Rect appliedSafe;
        Vector2Int appliedSize;
        bool paused;
        InputAction cancel;

        // ------------------------------------------------------------------ wiring
        void OnEnable()
        {
            night.Beat += OnBeat;
            night.StateChanged += OnStateChanged;
            night.MultiplierChanged += OnMultiplierChanged;
            night.ParalysisStarted += OnParalysisStarted;
            night.ParalysisHitsChanged += OnParalysisHits;
            night.Woke += OnMorning;
            night.Died += OnDied;
            night.NightStarted += OnNightStarted;
            SleepInput.PointerOverUi = PointerOverUi;
        }

        void OnDisable()
        {
            night.Beat -= OnBeat;
            night.StateChanged -= OnStateChanged;
            night.MultiplierChanged -= OnMultiplierChanged;
            night.ParalysisStarted -= OnParalysisStarted;
            night.ParalysisHitsChanged -= OnParalysisHits;
            night.Woke -= OnMorning;
            night.Died -= OnDied;
            night.NightStarted -= OnNightStarted;
            if (SleepInput.PointerOverUi == PointerOverUi) SleepInput.PointerOverUi = null;
            SetPaused(false);
            GameSettings.Save();
        }

        void OnDestroy() => fx?.Destroy();

        void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement.Q("root");
            effectsLayer = root.Q("effects");
            safeArea = root.Q("safeArea");
            hud = root.Q("hud");
            titleScreen = root.Q("titleScreen");
            pauseScreen = root.Q("pauseScreen");
            settingsScreen = root.Q("settingsScreen");
            morningScreen = root.Q("morningScreen");
            gameOverScreen = root.Q("gameOverScreen");
            endingScreen = root.Q("endingScreen");

            multiplierLabel = root.Q<Label>("multiplierLabel");
            paralysisPrompt = root.Q<Label>("paralysisPrompt");
            hintLabel = root.Q<Label>("hintLabel");
            recordLabel = root.Q<Label>("recordLabel");
            titleHint = root.Q<Label>("titleHint");
            barsPanel = root.Q("barsPanel");
            barsInfo = root.Q<Label>("barsInfo");
            sleepFill = root.Q("sleepFill");
            pulseFill = root.Q("pulseFill");
            drowsinessFill = root.Q("drowsinessFill");
            morningTitle = root.Q<Label>("morningTitle");
            morningStats = root.Q<Label>("morningStats");
            deprivedLabel = root.Q<Label>("deprivedLabel");
            breathGuide = root.Q("breathGuide");
            breathRing = root.Q("breathRing");
            breathLabel = root.Q<Label>("breathLabel");
            morningRecord = root.Q<Label>("morningRecord");
            gameOverTitle = root.Q<Label>("gameOverTitle");
            gameOverStats = root.Q<Label>("gameOverStats");
            gameOverRecord = root.Q<Label>("gameOverRecord");
            textSizeButton = root.Q<Button>("textSizeButton");
            languageButton = root.Q<Button>("languageButton");
            continueButton = root.Q<Button>("continueButton");
            barsToggle = root.Q<Toggle>("barsToggle");
            tutorialLabel = root.Q<Label>("tutorialLabel");
            endingStats = root.Q<Label>("endingStats");
            tutorial = new TutorialGuide(night, head, tutorialLabel);

            Bind("continueButton", ContinueRun);
            Bind("startButton", StartRun);
            Bind("tutorialButton", StartTutorial);
            Bind("languageButton", CycleLanguage);
            Bind("endingRetryButton", () => { GameSettings.ClearRun(); ResetTo(hud); night.BeginRun(); });
            Bind("endingMenuButton", ToTitle);
            Bind("headphonesButton", TestHeadphones);
            Bind("settingsButton", () => Push(settingsScreen));
            Bind("quitButton", Application.Quit);
            Bind("pauseButton", () => SetPaused(true));
            Bind("resumeButton", () => SetPaused(false));
            Bind("pauseSettingsButton", () => Push(settingsScreen));
            Bind("pauseMenuButton", ToTitle);
            Bind("backButton", Pop);
            Bind("nextNightButton", () => { Pop(); night.NextNight(); });
            Bind("morningMenuButton", ToTitle);
            Bind("retryButton", () => { Pop(); night.BeginRun(); });
            Bind("gameOverMenuButton", ToTitle);
            Bind("textSizeButton", CycleTextSize);
            root.Q("quitButton").EnableInClassList("hidden", Application.isMobilePlatform);   // on a phone you quit with the system button
            BindSettings();
            // The scrollbar is hidden: the list is scrolled with a finger or the wheel, and with a gamepad — by focus, which the scroll follows.
            var settingsList = root.Q<ScrollView>("settingsList");
            // ScrollTo without the default theme falls ~36 px short — we compute the offset ourselves from the row layout.
            settingsList.RegisterCallback<FocusInEvent>(e =>
            {
                // v.parent of ScrollView items is the ScrollView itself; the row's real parent is contentContainer, layout is already in its coordinates.
                var v = e.target as VisualElement;
                while (v != null && v.hierarchy.parent != settingsList.contentContainer) v = v.hierarchy.parent;   // focus may land in a nested part of the field
                if (v == null) return;
                float top = v.layout.yMin - v.resolvedStyle.marginTop, bottom = v.layout.yMax + v.resolvedStyle.marginBottom;
                float view = settingsList.contentViewport.layout.height;
                var o = settingsList.scrollOffset;
                if (bottom > o.y + view) o.y = bottom - view;
                else if (top < o.y) o.y = top;
                settingsList.scrollOffset = o;
            });

            fx = new ScreenEffects(effectsLayer);
            barsJob = root.schedule.Execute(UpdateBars).Every(100);   // continuous bars — 10 times a second, not every frame
            cancel = InputSystem.actions?.FindAction("UI/Cancel");

            // Frame rate: on PC — by the monitor (without VSync the GPU would spin hundreds of frames), on a phone — 60
            // (Android keeps 30 by default).
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
            else QualitySettings.vSyncCount = 1;

            GameSettings.Apply();
            ApplyTexts();
            ApplyTextScale();
            ApplyBars();
            OnMultiplierChanged(night.Multiplier);   // events don't repeat the initial value
            ResetTo(titleScreen);
            ForfeitNight();   // the previous launch closed in the middle of a night
            UpdateRecord();
        }

        void Bind(string name, System.Action action) => root.Q<Button>(name).clicked += action;

        // All static labels come from the string table by element name; again on language change.
        static readonly string[] LabelKeys = { "gameTitle", "titleHint", "pauseTitle", "pauseWarning", "settingsTitle", "deprivedLabel", "barSleep", "barPulse",
                                               "barDrowsiness", "endingTitle", "endingText", "endingCredits" };
        static readonly string[] ButtonKeys = { "startButton", "tutorialButton", "headphonesButton", "settingsButton", "quitButton", "resumeButton",
                                                "pauseSettingsButton", "pauseMenuButton", "backButton", "nextNightButton", "morningMenuButton",
                                                "retryButton", "gameOverMenuButton", "endingRetryButton", "endingMenuButton", "languageButton" };
        static readonly string[] FieldKeys = { "masterSlider", "playerSlider", "monsterSlider", "roomSlider", "barsToggle", "hintsToggle", "vibrationToggle" };

        void ApplyTexts()
        {
            foreach (var key in LabelKeys) root.Q<Label>(key).text = UiText.Get(key);
            foreach (var key in ButtonKeys) root.Q<Button>(key).text = UiText.Get(key);
            foreach (var key in FieldKeys)
            {
                var field = root.Q(key);
                if (field is Slider sl) sl.label = UiText.Get(key);
                else if (field is Toggle tg) tg.label = UiText.Get(key);
            }
            if (textSizeButton != null) ApplyTextScale();
            UpdateRecord();
            if (night != null) OnStateChanged(night.State);
        }

        void CycleLanguage()
        {
            GameSettings.Language = GameSettings.Language == "ru" ? "en" : "ru";
            ApplyTexts();
        }

        // ------------------------------------------------------------------ screen stack
        void Push(VisualElement screen)
        {
            if (stack.Count > 0)
            {
                var below = stack[^1];
                if (below.focusController?.focusedElement is Focusable f) lastFocus[below] = f;
                below.SetEnabled(false);                 // focus and clicks don't go below the modal
                Hide(below);                             // the screen below doesn't show through; the scene and effects aren't in the stack, they stay visible
            }
            stack.Add(screen);
            Show(screen);
            FocusFirst(screen);
        }

        void Pop()
        {
            if (stack.Count <= 1) return;
            Hide(stack[^1]);
            stack.RemoveAt(stack.Count - 1);
            var top = stack[^1];
            top.SetEnabled(true);
            Show(top);
            if (top == pauseScreen || top == titleScreen || top == morningScreen || top == gameOverScreen || top == endingScreen)
            {
                if (lastFocus.TryGetValue(top, out var f)) f.Focus(); else FocusFirst(top);
            }
        }

        void ResetTo(VisualElement screen)
        {
            foreach (var s in stack) { Hide(s); s.SetEnabled(true); }
            stack.Clear();
            lastFocus.Clear();
            Push(screen);
        }

        static void Show(VisualElement s)
        {
            s.RemoveFromClassList("screen--hidden");
            s.schedule.Execute(() => s.AddToClassList("screen--shown"));   // a frame later — so the opacity transition runs
        }

        static void Hide(VisualElement s)
        {
            s.RemoveFromClassList("screen--shown");
            s.AddToClassList("screen--hidden");
        }

        static void FocusFirst(VisualElement screen)
        {
            var first = screen.Query<VisualElement>().Where(e => e.focusable && e.canGrabFocus && (e is Button || e is Slider || e is Toggle)).First();
            first?.Focus();
        }

        VisualElement Top => stack.Count > 0 ? stack[^1] : null;

        // ------------------------------------------------------------------ game flow
        // The first "Go to bed" starts with the tutorial.
        void StartRun()
        {
            if (!GameSettings.TutorialDone) { StartTutorial(); return; }
            GameSettings.ClearRun();
            ResetTo(hud);
            night.BeginRun();
        }

        void StartTutorial()
        {
            ResetTo(hud);
            night.BeginTutorial();
            tutorial.Begin();
        }

        void ContinueRun()
        {
            int n = GameSettings.SavedNight;
            if (n <= 0) { StartRun(); return; }
            ResetTo(hud);
            night.ResumeRun(n, GameSettings.SavedScore, GameSettings.SavedDeprived);
        }

        // Every real night is saved at its start marked "in progress"; in the morning — the next night without the mark.
        void OnNightStarted()
        {
            if (!night.Tutorial) GameSettings.SaveRun(night.Night, night.Score, night.SleepDeprived, inProgress: true);
        }

        // The night was interrupted (quit to the menu or the game closed mid-night) — it doesn't count, like a sleepless one: the next
        // is sleep-deprived, and if this one already was — the run is over. Otherwise quitting to the menu would save you from dying.
        // Minimizing the game on a phone and coming back isn't an interruption: it's just a pause.
        void ForfeitNight()
        {
            if (!GameSettings.RunInProgress) return;
            int n = GameSettings.SavedNight;
            float score = GameSettings.SavedScore;
            bool lost = GameSettings.SavedDeprived;
            if (lost)
            {
                RecordBest(n - 1, Mathf.RoundToInt(score), out _);
                GameSettings.ClearRun();
            }
            else GameSettings.SaveRun(n >= night.Tuning.finalNight ? n : n + 1, score, true, inProgress: false);
            titleHint.text = UiText.Get(lost ? "forfeitLostHint" : "forfeitHint");
        }

        // The phone was minimized mid-night — pause (and the save from the start of the night is already there).
        void OnApplicationPause(bool pausedByOs)
        {
            if (!pausedByOs) return;
            var s = night.State;
            if (Top == hud && s != NightState.Idle && s != NightState.Morning && s != NightState.Dead) SetPaused(true);
            GameSettings.Save();
        }

        // PC: switched to another window (Alt+Tab) — pause too. Not in the editor: it would get in the way of debugging.
        void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isEditor) OnApplicationPause(true);
        }

        void ToTitle()
        {
            SetPaused(false);
            ForfeitNight();
            night.StopRun();
            ResetTo(titleScreen);
            UpdateRecord();
            FocusFirst(titleScreen);   // "Continue" may have just appeared — focus the first visible button
        }

        void SetPaused(bool value)
        {
            if (paused == value) return;
            if (value && night.State == NightState.Dead) return;   // while he's over your face and the game over screen is still ahead
            paused = value;
            Time.timeScale = value ? 0f : 1f;
            AudioListener.pause = value;
            if (night != null) night.enabled = !value;   // neither Space nor a tap closes the eyes under the pause menu
            if (value)
            {
                root.Q("pauseWarning").EnableInClassList("hidden", night.Tutorial);   // the tutorial may be interrupted
                Push(pauseScreen);
            }
            else if (Top == pauseScreen) Pop();
        }

        void OnMorning()
        {
            // Tutorial done — next comes night 1 for real.
            if (night.Tutorial)
            {
                GameSettings.TutorialDone = true;
                GameSettings.Save();
                morningScreen.EnableInClassList("menu--morning", true);
                morningScreen.EnableInClassList("menu--dawn", false);
                morningTitle.text = UiText.Get("tutorialDoneTitle");
                morningStats.text = UiText.Get("tutorialDoneStats");
                morningRecord.text = "";
                Push(morningScreen);
                return;
            }

            RecordBest(night.Night, Mathf.RoundToInt(night.Score), out bool record);
            // Fell asleep on the last night — the end of the game.
            if (night.Completed)
            {
                GameSettings.Completed = true;
                GameSettings.ClearRun();
                endingStats.text = UiText.Format("endingStats", Mathf.RoundToInt(night.Score)) + (record ? "\n" + UiText.Get("newRecord") : "");
                Push(endingScreen);
                return;
            }

            // A sleepless morning — a grey dawn and a warning; fell asleep after a sleepless night — "On the edge".
            bool sleepless = night.Sleepless;
            morningScreen.EnableInClassList("menu--morning", !sleepless);
            morningScreen.EnableInClassList("menu--dawn", sleepless);
            morningTitle.text = UiText.Get(sleepless ? "sleeplessTitle" : "morningTitle");
            if (sleepless)
                morningStats.text = UiText.Format(night.FinalNight ? "finalSleeplessStats" : "sleeplessStats", Mathf.RoundToInt(night.Score));
            else
            {
                morningStats.text = UiText.Format("morningStats", night.Night, Mathf.RoundToInt(night.NightTime),
                                                  Mathf.RoundToInt(night.NightScore), Mathf.RoundToInt(night.Score));
                if (night.SleepDeprived) morningStats.text += "\n" + UiText.Get("deprivedBonus");
            }
            // Morning came — "Continue" from the menu will start the next night, with the points for this one.
            night.PeekNextNight(out int saveNight, out bool saveDeprived);
            GameSettings.SaveRun(saveNight, night.Score, saveDeprived, inProgress: false);
            // A hint about what will appear next night.
            int next = night.Night + 1;
            if (!night.FinalNight)
            {
                if (next >= night.Tuning.finalNight) morningStats.text += "\n\n" + UiText.Get("teaserFinal");
                else if (System.Array.IndexOf(NightEvents.NewAt, next) >= 0) morningStats.text += "\n\n" + UiText.Get("teaser" + next);
            }
            morningRecord.text = record ? UiText.Get("newRecord") : RecordText();
            Push(morningScreen);
        }

        void OnDied()
        {
            GameSettings.ClearRun();   // died — nothing to continue
            int slept = night.Night - 1;
            RecordBest(slept, Mathf.RoundToInt(night.Score), out bool record);
            bool dawnDeath = night.Death == DeathCause.NoSleep;
            gameOverScreen.EnableInClassList("menu--dawn", dawnDeath);
            gameOverScreen.EnableInClassList("menu--dark", !dawnDeath);
            gameOverTitle.text = UiText.Get(night.Death switch
            {
                DeathCause.HeartAttack => "deathHeart",
                DeathCause.NoSleep => "deathNoSleep",
                _ => "deathParalysis",
            });
            gameOverStats.text = UiText.Format("gameOverStats", slept, Mathf.RoundToInt(night.Score));
            gameOverRecord.text = record ? UiText.Get("newRecord") : RecordText();
            // Heart or paralysis — first a second and a half of him over your face (Monster), then the game over screen.
            // The HUD (pause, bars, hints) is hidden at this moment: nothing should stand between you and him.
            Hide(hud);
            if (dawnDeath) Push(gameOverScreen);
            else root.schedule.Execute(() => { if (night.State == NightState.Dead && Top == hud) Push(gameOverScreen); }).ExecuteLater(1600);
        }

        static void RecordBest(int nights, int score, out bool record)
        {
            record = false;
            if (score > GameSettings.BestScore) { GameSettings.BestScore = score; record = true; }
            if (nights > GameSettings.BestNights) { GameSettings.BestNights = nights; record = true; }
            if (record) GameSettings.Save();
        }

        static string RecordText() => UiText.Format("recordLabel", GameSettings.BestNights, GameSettings.BestScore)
                                      + (GameSettings.Completed ? UiText.Get("completedMark") : "");

        // The record and "Continue · night N" on the title screen.
        void UpdateRecord()
        {
            recordLabel.text = RecordText();
            recordLabel.EnableInClassList("hidden", GameSettings.BestScore == 0);
            int saved = GameSettings.SavedNight;
            continueButton.EnableInClassList("hidden", saved <= 0);
            if (saved > 0) continueButton.text = UiText.Format("continueButton", saved);
        }

        // ------------------------------------------------------------------ HUD from events
        void OnBeat() => fx?.OnBeat();

        void OnStateChanged(NightState s)
        {
            if (hintLabel == null) return;
            // On the first night: with open eyes — the controls, with closed eyes — how to read what's under the eyelids.
            bool hints = GameSettings.Hints && (s == NightState.EyesOpen || s == NightState.EyesClosed) && night.Night == 1;
            bool touchOnly = Touchscreen.current != null && Keyboard.current == null;
            hintLabel.EnableInClassList("hidden", !hints);
            if (hints) hintLabel.text = UiText.Get(s == NightState.EyesClosed ? "hintClosed" : touchOnly ? "hintTouch" : "hintKeyboard");
            deprivedLabel.EnableInClassList("hidden", !night.SleepDeprived || s == NightState.Idle);
            // Microsleep — the same banner as paralysis: what to press to wake up.
            if (s == NightState.Microsleep)
            {
                paralysisPrompt.text = UiText.Get(touchOnly ? "microsleepTouch" : "microsleepKeyboard");
                paralysisPrompt.RemoveFromClassList("hidden");
            }
            else if (s != NightState.Paralysis) paralysisPrompt.AddToClassList("hidden");
            breathGuide.EnableInClassList("hidden", s != NightState.Paralysis);
        }

        void OnMultiplierChanged(float m)
        {
            if (multiplierLabel == null) return;
            multiplierLabel.text = $"×{m:0.0}";
            multiplierLabel.EnableInClassList("multiplier--off", m <= 1.001f);
            multiplierLabel.EnableInClassList("multiplier--hot", m >= 3f);
        }

        void OnParalysisStarted()
        {
            paralysisPrompt.RemoveFromClassList("hidden");
            OnParalysisHits(night.ParalysisHits);
        }

        void OnParalysisHits(int hits)
        {
            bool touchOnly = Touchscreen.current != null && Keyboard.current == null;
            paralysisPrompt.text = UiText.Format("paralysisPrompt", hits, night.Tuning.paralysisBreaths,
                                                 UiText.Get(touchOnly ? "breathControlTouch" : "breathControlKeyboard"));
        }

        // The breathing ring in paralysis is a continuous animation, hence every frame (only during paralysis).
        void UpdateBreathGuide()
        {
            if (night.State != NightState.Paralysis) return;
            var t = night.Tuning;
            float bt = night.BreathTime, scale;
            string key;
            if (bt < 0f) { scale = 0.55f; key = "breathReady"; }
            else if (night.BreathInhale) { scale = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, bt / t.breathIn)); key = "breathIn"; }
            else { scale = Mathf.Lerp(1f, 0.55f, Mathf.SmoothStep(0f, 1f, (bt - t.breathIn) / t.breathOut)); key = "breathOut"; }
            breathRing.style.scale = new Scale(new Vector3(scale, scale, 1f));
            breathRing.EnableInClassList("breath-ring--off", bt >= 0f && !night.BreathInSync);
            string text = UiText.Get(key);
            if (breathLabel.text != text) breathLabel.text = text;
        }

        void ApplyBars()
        {
            barsPanel.EnableInClassList("hidden", !GameSettings.Bars);
            var t = night.Tuning;
            root.Q("pulseMark").style.left = Length.Percent(Mathf.InverseLerp(t.restPulse, t.deathPulse, t.edgePulse) * 100f);
            root.Q("drowsinessMark").style.left = Length.Percent(t.dangerDrowsiness);
        }

        void UpdateBars()
        {
            barsPanel.EnableInClassList("hidden", !GameSettings.Bars);   // H in debug toggles it even without the settings screen
            barsToggle.SetValueWithoutNotify(GameSettings.Bars);
            if (!GameSettings.Bars || night == null) return;
            var t = night.Tuning;
            sleepFill.style.width = Length.Percent(night.Sleep);
            pulseFill.style.width = Length.Percent(Mathf.InverseLerp(t.restPulse, t.deathPulse, night.Pulse) * 100f);
            drowsinessFill.style.width = Length.Percent(night.Drowsiness);
            int minutes = Mathf.FloorToInt(night.ClockHours * 60f);
            barsInfo.text = $"{minutes / 60:00}:{minutes % 60:00} · {UiText.Get("barPulse")} {night.Pulse:0} · ×{night.Multiplier:0.0}";
        }

        // ------------------------------------------------------------------ settings
        void BindSettings()
        {
            BindSlider("masterSlider", GameSettings.Master, v => GameSettings.Master = v);
            BindSlider("playerSlider", GameSettings.PlayerVolume, v => GameSettings.PlayerVolume = v);
            BindSlider("monsterSlider", GameSettings.MonsterVolume, v => GameSettings.MonsterVolume = v);
            BindSlider("roomSlider", GameSettings.RoomVolume, v => GameSettings.RoomVolume = v);
            BindToggle("barsToggle", GameSettings.Bars, v => { GameSettings.Bars = v; ApplyBars(); });
            BindToggle("hintsToggle", GameSettings.Hints, v => { GameSettings.Hints = v; OnStateChanged(night.State); });
            BindToggle("vibrationToggle", GameSettings.Vibration, v => GameSettings.Vibration = v);
        }

        void BindSlider(string name, float value, System.Action<float> set)
        {
            var s = root.Q<Slider>(name);
            s.SetValueWithoutNotify(value);
            s.RegisterValueChangedCallback(e => set(e.newValue));
        }

        void BindToggle(string name, bool value, System.Action<bool> set)
        {
            var t = root.Q<Toggle>(name);
            t.SetValueWithoutNotify(value);
            t.RegisterValueChangedCallback(e => set(e.newValue));
        }

        void CycleTextSize()
        {
            GameSettings.TextScale = (GameSettings.TextScale + 1) % 3;
            ApplyTextScale();
        }

        void ApplyTextScale()
        {
            int k = GameSettings.TextScale;
            root.EnableInClassList("text-x15", k == 1);
            root.EnableInClassList("text-x2", k == 2);
            textSizeButton.text = UiText.Format("textSizeButton", k == 0 ? "100 %" : k == 1 ? "150 %" : "200 %");
        }

        // Headphone check: a knock on the left, then on the right (with the same 3D sound as in the game).
        AudioSource testSound;
        AudioClip testClip;

        void TestHeadphones()
        {
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener == null) return;
            if (testSound == null)
            {
                testSound = SoundEmitter.Create(listener.transform, "HeadphonesTest", Vector3.zero, Bus.UI, spatial: true, minDistance: 0.5f);
                testClip = ProceduralAudio.Footstep(0);
            }
            testSound.transform.localPosition = new Vector3(-1f, 0f, 0.2f);
            testSound.PlayOneShot(testClip, 1f);
            titleHint.text = UiText.Get("headphonesLeft");
            root.schedule.Execute(() =>
            {
                testSound.transform.localPosition = new Vector3(1f, 0f, 0.2f);
                testSound.PlayOneShot(testClip, 1f);
                titleHint.text = UiText.Get("headphonesLeft") + " " + UiText.Get("headphonesRight");
            }).StartingIn(800);
            root.schedule.Execute(() => titleHint.text = UiText.Get("titleHint")).StartingIn(2400);
        }

        // ------------------------------------------------------------------ every frame: effects, safe area, pause
        void Update()
        {
            if (root == null) return;
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
            if (!float.IsNaN(w) && !float.IsNaN(h) && h > 0f)
                fx.Tick(night, monster.Xray, dawn != null ? dawn.Dawn : 0f, Time.unscaledDeltaTime * (paused ? 0f : 1f), w, h);
            UpdateBreathGuide();
            tutorial?.Tick(paused ? 0f : Time.deltaTime);

            ApplySafeArea(w, h);

            bool pauseKey = (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) || (Gamepad.current?.startButton.wasPressedThisFrame ?? false);
            bool back = cancel != null && cancel.WasPressedThisFrame();
            if (!pauseKey && !back) return;
            var top = Top;
            if (top == hud && pauseKey && night.State != NightState.Idle) SetPaused(true);
            else if (top == pauseScreen) SetPaused(false);
            else if (top == settingsScreen) Pop();
        }

        // Safe area: only when the size or the notch changes, not every frame.
        void ApplySafeArea(float w, float h)
        {
            var safe = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (safe == appliedSafe && size == appliedSize) return;
            if (float.IsNaN(w) || float.IsNaN(h) || size.x == 0 || size.y == 0) return;
            appliedSafe = safe;
            appliedSize = size;
            var st = safeArea.style;
            st.paddingLeft = safe.xMin / size.x * w;
            st.paddingRight = (size.x - safe.xMax) / size.x * w;
            st.paddingTop = (size.y - safe.yMax) / size.y * h;
            st.paddingBottom = safe.yMin / size.y * h;
        }

        // A press on a button, slider or toggle goes to the interface, not the game. While a menu is open, everything goes to it.
        bool PointerOverUi(Vector2 screenPos)
        {
            if (root?.panel == null) return false;
            if (Top != null && Top != hud) return true;
            var picked = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y)));
            for (var e = picked; e != null; e = e.parent)
                if (e is Button || e is Slider || e is Toggle) return true;
            return false;
        }
    }
}
