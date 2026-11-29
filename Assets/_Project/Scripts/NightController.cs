using System;
using UnityEngine;

namespace SleepWell
{
    public enum NightState { Idle, EyesOpen, EyesClosed, Opening, Paralysis, Microsleep, Morning, Dead }
    public enum DeathCause { None, HeartAttack, Paralysis, NoSleep }

    // Ядро одной ночи: сон, пульс, дрёма, множитель, одеяло, сонный паралич, очки.
    // Ночь идёт по часам до рассвета. Не уснул к 06:00 — утро без сна, и следующая ночь с недосыпом:
    // дрёма и пульс с самого начала выше, веки тяжёлые, бывают микросны (глаза закрываются сами, монстр подходит),
    // часы врут, мерещатся шаги и силуэты (Hallucinations, DigitalClock). Зато сон набирается быстрее, очки ×1.5
    // и бонус «На пределе». Вторая бессонная ночь подряд — «Ты не спал двое суток».
    // Финал — ночь SleepTuning.finalNight (10): он не уходит, когда открываешь глаза, а стоит в тени и смотрит,
    // пульс с открытыми глазами падает вдвое медленнее. Уснул — конец игры («Ты выспался»). Не уснул — финал повторится.
    // Обучение — ночь 0 (BeginTutorial): смерти и паралича нет, рассвет не наступает, шаги ведёт Tutorial.
    // Забегом управляет интерфейс (GameUI): BeginRun / BeginTutorial / ResumeRun / NextNight / StopRun; до старта — Idle.
    public class NightController : MonoBehaviour
    {
        [SerializeField] SleepTuning tuning;
        [SerializeField] SleepInput input;

        public SleepTuning Tuning => tuning;

        public NightState State { get; private set; }
        public DeathCause Death { get; private set; }
        public float Sleep { get; private set; }
        public float Pulse { get; private set; }
        public float Drowsiness { get; private set; }
        public float Multiplier { get; private set; } = 1f;
        public bool LegOut { get; private set; }
        public int Night { get; private set; } = 1;
        public float Score { get; private set; }
        public float NightScore { get; private set; }
        public float NightTime { get; private set; }
        public float ClosedTime { get; private set; }
        public int ParalysisHits { get; private set; }
        public float ParalysisTimeLeft { get; private set; }
        public float StateTime { get; private set; }
        /// <summary>Эта ночь — после ночи без сна.</summary>
        public bool SleepDeprived { get; private set; }
        /// <summary>Утро пришло, а игрок так и не уснул (следующая ночь будет с недосыпом).</summary>
        public bool Sleepless { get; private set; }
        /// <summary>Обучающая ночь (ночь 0): смерти и паралича нет, рассвет не наступает.</summary>
        public bool Tutorial { get; private set; }
        /// <summary>Последняя ночь забега: уснёшь — конец игры.</summary>
        public bool FinalNight => !Tutorial && Night >= tuning.finalNight;
        /// <summary>Уснул в финальную ночь — игра пройдена (утро особое).</summary>
        public bool Completed => FinalNight && State == NightState.Morning && !Sleepless;

        /// <summary>Глаза сомкнуты — монстр рядом: закрыл сам, плавно открываешь или провалился в микросон.</summary>
        public bool EyesShut => State == NightState.EyesClosed || State == NightState.Opening || State == NightState.Microsleep;
        /// <summary>Пульс в покое: после бессонной ночи сердце частит и с открытыми глазами.</summary>
        public float RestPulse => tuning.restPulse + (SleepDeprived ? tuning.deprivedRestPulse : 0f);
        float DrowsinessFloor => SleepDeprived ? tuning.deprivedDrowsiness : 0f;

        /// <summary>0 — начало ночи, 1 — рассвет.</summary>
        public float NightProgress => Mathf.Clamp01(NightTime / tuning.nightLength);
        /// <summary>Время на часах, в часах: от nightStartHour до dawnHour.</summary>
        public float ClockHours => Mathf.Lerp(tuning.nightStartHour, tuning.dawnHour, NightProgress);

        public event Action Beat, EyesClosed, EyesOpened, LegWentOut, LegTouched, BlanketFixed;
        public event Action ParalysisStarted, ParalysisEscaped, Woke, Died;
        /// <summary>Началась ночь (новая, следующая, продолженная или обучение) — сцена готовит комнату.</summary>
        public event Action NightStarted;
        // Для HUD — без опроса каждый кадр (gamedev:game-ui-ux, «Drive the HUD from events»).
        public event Action<NightState> StateChanged;
        public event Action<float> MultiplierChanged;
        public event Action<int> ParalysisHitsChanged;

        float legTimer, legOutTime, openingTimer, beatPhase, microsleepTimer;
        bool legTouched, waitRelease, hadParalysis, fixedBlanket, closedOnEdge;

        void Start()
        {
            Pulse = RestPulse;
            SetState(NightState.Idle);
        }

        /// <summary>Новый забег с первой ночи.</summary>
        public void BeginRun()
        {
            Night = 1;
            Score = 0;
            SleepDeprived = Sleepless = Tutorial = false;
            StartNight();
        }

        /// <summary>Обучающая ночь 0; после неё — ночь 1 с нулевым счётом.</summary>
        public void BeginTutorial()
        {
            Night = 0;
            Score = 0;
            SleepDeprived = Sleepless = false;
            Tutorial = true;
            StartNight();
            legTimer = float.MaxValue;   // нога вылезет, когда до неё дойдёт обучение (ForceLegOut)
        }

        /// <summary>Продолжить сохранённый забег с начала ночи n.</summary>
        public void ResumeRun(int n, float score, bool deprived)
        {
            Night = Mathf.Max(1, n);
            Score = score;
            SleepDeprived = deprived;
            Sleepless = Tutorial = false;
            StartNight();
        }

        /// <summary>Обучение: нога высовывается сейчас.</summary>
        public void ForceLegOut()
        {
            if (LegOut) return;
            legTimer = 0f;
            TickLeg(0f);
        }

        /// <summary>Следующая ночь после утра.</summary>
        public void NextNight()
        {
            if (Tutorial) { Tutorial = false; Night = 1; Score = 0; SleepDeprived = false; }
            else if (FinalNight && Sleepless) SleepDeprived = true;   // финал надо проспать: та же ночь, но уже с недосыпом
            else { Night++; SleepDeprived = Sleepless; }
            Sleepless = false;
            StartNight();
        }

        /// <summary>Выйти в меню: всё замирает до следующего BeginRun.</summary>
        public void StopRun()
        {
            SleepDeprived = Sleepless = Tutorial = false;
            Pulse = RestPulse;
            SetMultiplier(1f);
            LegOut = false;
            SetState(NightState.Idle);
        }

        void StartNight()
        {
            SetState(NightState.EyesOpen);
            Death = DeathCause.None;
            Sleep = NightTime = ClosedTime = NightScore = 0;
            Drowsiness = DrowsinessFloor;
            Pulse = RestPulse;
            ExtraPulseRise = 0;
            ScheduleMicrosleep();
            SetMultiplier(1f);
            LegOut = false;
            hadParalysis = fixedBlanket = closedOnEdge = false;
            waitRelease = true;
            ScheduleLeg();
            NightStarted?.Invoke();
        }

        void Update()
        {
            if (State == NightState.Idle) return;
            float dt = Time.deltaTime;
            StateTime += dt;
            if (waitRelease && !input.Held) waitRelease = false;
            if (State != NightState.Dead) TickHeart(dt);

            switch (State)
            {
                case NightState.EyesOpen:
                    if (!Tutorial) NightTime += dt;
                    // в финал он стоит в тени и смотрит — сердце и с открытыми глазами успокаивается медленно
                    Pulse = Mathf.Max(RestPulse, Pulse - tuning.pulseFallOpen * (FinalNight ? tuning.finalPulseFall : 1f) * dt);
                    Sleep = Mathf.Max(0, Sleep - SleepLossOpen * dt);
                    Drowsiness = Mathf.Max(DrowsinessFloor, Drowsiness - tuning.drowsLoss * dt);
                    TickLeg(dt);
                    if (input.Blanket && LegOut) FixBlanket(false);
                    if (input.Held && !waitRelease) CloseEyes();
                    else if (SleepDeprived && (microsleepTimer -= dt) <= 0) StartMicrosleep();
                    break;

                case NightState.Microsleep:
                    // Провалился в сон, сам того не желая: не отдыхаешь, а монстр подходит. Очнуться — пробел или касание.
                    NightTime += dt;
                    ClosedTime += dt;
                    Pulse += PulseRise * dt;
                    Drowsiness = Mathf.Min(100, Drowsiness + tuning.drowsGain * dt);
                    TickLeg(dt);
                    if (Pulse >= tuning.deathPulse) Die(DeathCause.HeartAttack);
                    else if ((input.Tap && StateTime > 0.25f) || StateTime >= tuning.microsleepMax) EndMicrosleep();
                    break;

                case NightState.EyesClosed:
                    NightTime += dt;
                    ClosedTime += dt;
                    Pulse += PulseRise * dt;
                    Drowsiness = Mathf.Min(100, Drowsiness + tuning.drowsGain * dt);
                    SetMultiplier(Mathf.Min(tuning.multMax, 1 + tuning.multStep * Mathf.Floor(ClosedTime / tuning.multStepInterval)));
                    if (!input.Moving)
                    {
                        float warm = tuning.sleepWarmup > 0 ? Mathf.Clamp01(ClosedTime / tuning.sleepWarmup) : 1f;
                        float rate = tuning.sleepGainClosed * (SleepDeprived ? tuning.deprivedSleepGain : 1f);
                        float gain = Mathf.Min(100 - Sleep, rate * warm * dt);
                        Sleep += gain;
                        AddScore(gain * tuning.pointsPerSleepPercent * Multiplier);
                    }
                    TickLeg(dt);
                    if (input.Blanket && LegOut) FixBlanket(true);

                    if (Sleep >= 100) FallAsleep();
                    else if (Pulse >= tuning.deathPulse) Die(DeathCause.HeartAttack);
                    else if (input.Released)
                    {
                        if (input.ReleasedSmooth) { openingTimer = tuning.smoothOpenDelay; SetState(NightState.Opening); }
                        else SharpOpen();
                    }
                    break;

                case NightState.Opening:
                    // Плавное открытие: безопасно, но пульс ещё секунду растёт.
                    NightTime += dt;
                    ClosedTime += dt;
                    Pulse += PulseRise * dt;
                    TickLeg(dt);
                    openingTimer -= dt;
                    if (Pulse >= tuning.deathPulse) Die(DeathCause.HeartAttack);
                    else if (openingTimer <= 0) OpenEyes();
                    break;

                case NightState.Paralysis:
                    NightTime += dt;
                    Pulse += tuning.paralysisRise * dt;
                    ParalysisTimeLeft -= dt;
                    TickBreath(dt);
                    if (ParalysisHits >= tuning.paralysisBreaths) EscapeParalysis();
                    else if (Pulse >= tuning.deathPulse) Die(DeathCause.HeartAttack);
                    else if (ParalysisTimeLeft <= 0) Die(DeathCause.Paralysis);
                    break;

            }

            bool awake = State != NightState.Morning && State != NightState.Dead;
            if (awake && !Tutorial && NightTime >= tuning.nightLength)
            {
                if (SleepDeprived) Die(DeathCause.NoSleep);   // вторая ночь без сна подряд
                else SleeplessMorning();
            }
        }

        /// <summary>Прибавка к росту пульса с закрытыми глазами от событий ночи (например, погас свет в коридоре).</summary>
        public float ExtraPulseRise { get; set; }

        /// <summary>Испуг: сердце ёкает (монстр рванулся, стук в шкафу, зовут по имени).</summary>
        public void Scare(float bpm)
        {
            if (State == NightState.Idle || State == NightState.Morning || State == NightState.Dead) return;
            Pulse += bpm;
        }

        float PulseRise =>
            ExtraPulseRise
            + tuning.pulseRise
            + tuning.pulseRisePerNight * (Night - 1)
            + tuning.pulseRiseAccel * ClosedTime
            + (LegOut ? tuning.legOutPulseBonus : 0);

        float SleepLossOpen =>
            Mathf.Lerp(tuning.sleepLossOpen, tuning.sleepLossOpenNight10, (Night - 1) / 9f);

        // Пульс задаёт часы сердца: от них звучит сердцебиение.
        void TickHeart(float dt)
        {
            beatPhase += Pulse / 60f * dt;
            if (beatPhase < 1f) return;
            beatPhase -= 1f;
            Beat?.Invoke();
        }

        void TickLeg(float dt)
        {
            if (!LegOut)
            {
                legTimer -= dt;
                if (legTimer > 0) return;
                LegOut = true;
                legOutTime = 0;
                legTouched = false;
                LegWentOut?.Invoke();
                return;
            }
            // Касание — дело монстра, а он есть только пока глаза закрыты.
            if (!EyesShut) return;
            legOutTime += dt;
            if (legTouched || legOutTime < tuning.legTouchDelay) return;
            legTouched = true;
            Pulse += tuning.legTouchPulse;
            LegTouched?.Invoke();
        }

        void ScheduleLeg() => legTimer = UnityEngine.Random.Range(tuning.legOutMin, tuning.legOutMax);

        void FixBlanket(bool eyesClosed)
        {
            LegOut = false;
            fixedBlanket = true;
            if (eyesClosed) Sleep = Mathf.Max(0, Sleep - tuning.blanketFixSleepCost);
            ScheduleLeg();
            BlanketFixed?.Invoke();
        }

        void CloseEyes()
        {
            ClosedTime = 0;
            closedOnEdge = Pulse > tuning.edgePulse;
            SetState(NightState.EyesClosed);
            EyesClosed?.Invoke();
        }

        void OpenEyes()
        {
            SetMultiplier(1f);
            if (closedOnEdge) { AddScore(tuning.edgeBonus); closedOnEdge = false; }
            SetState(NightState.EyesOpen);
            EyesOpened?.Invoke();
        }

        void ScheduleMicrosleep() => microsleepTimer = UnityEngine.Random.Range(tuning.microsleepEvery.x, tuning.microsleepEvery.y);

        void StartMicrosleep()
        {
            ClosedTime = 0;
            SetState(NightState.Microsleep);
            EyesClosed?.Invoke();   // монстр выходит, как будто глаза закрыл сам
        }

        void EndMicrosleep()
        {
            waitRelease = true;     // пробел, которым очнулся, не должен тут же закрыть глаза
            ScheduleMicrosleep();
            SetState(NightState.EyesOpen);
            EyesOpened?.Invoke();
        }

        void SharpOpen()
        {
            float d = Drowsiness, danger = tuning.dangerDrowsiness;
            if (d >= danger && !Tutorial)   // в обучении паралича нет
            {
                float chance = d >= 100 ? 1f : tuning.paralysisChanceAtDanger + tuning.paralysisChancePer10 * (d - danger) / 10f;
                if (UnityEngine.Random.value < chance) { StartParalysis(); return; }
            }
            OpenEyes();
        }

        void StartParalysis()
        {
            SetMultiplier(1f);
            ParalysisHits = 0;
            ParalysisHitsChanged?.Invoke(0);
            ParalysisTimeLeft = tuning.paralysisTimeLimit;
            BreathTime = -BreathLeadIn;
            breathSync = breathCounted = 0f;
            BreathInSync = true;
            hadParalysis = true;
            SetState(NightState.Paralysis);
            ParalysisStarted?.Invoke();
        }

        // ------------------------------------------------------------------ дыхание в параличе
        // Вырваться — дышать ровно, как советуют при настоящем сонном параличе: держать (пробел, палец) — вдох,
        // отпустить — выдох, в такт подсказке (кольцо в GameUI, звук своего дыхания в SleepAudio). Каждый вдох-выдох
        // оценивается целиком: совпал на breathSyncNeeded — ровный (минус пульс, плюс к выходу), иначе — сбился
        // (пульс подскакивает). Долбить кнопку или держать её всё время — совпадение около половины, не засчитается.

        /// <summary>Пауза перед первым вдохом: успеть понять, что происходит.</summary>
        public const float BreathLeadIn = 1f;
        /// <summary>Время в текущем вдохе-выдохе; меньше нуля — ещё пауза перед первым вдохом.</summary>
        public float BreathTime { get; private set; }
        /// <summary>Сейчас по подсказке вдох (держать), иначе выдох (отпустить).</summary>
        public bool BreathInhale => BreathTime >= 0f && BreathTime < tuning.breathIn;
        /// <summary>Игрок сейчас дышит в такт.</summary>
        public bool BreathInSync { get; private set; }
        /// <summary>Начался вдох — сигнал звуку дыхания.</summary>
        public event Action BreathStarted;
        /// <summary>Вдох-выдох оценён: true — ровный.</summary>
        public event Action<bool> BreathGraded;

        float breathSync, breathCounted;

        void TickBreath(float dt)
        {
            float before = BreathTime;
            BreathTime += dt;
            if (BreathTime < 0f) return;
            if (before < 0f) BreathStarted?.Invoke();

            bool inhale = BreathInhale;
            float sinceSwitch = inhale ? BreathTime : BreathTime - tuning.breathIn;
            BreathInSync = input.BreathHeld == inhale;
            if (sinceSwitch > tuning.breathGrace)
            {
                breathCounted += dt;
                if (BreathInSync) breathSync += dt;
            }

            float period = tuning.breathIn + tuning.breathOut;
            if (BreathTime < period) return;
            bool good = breathCounted > 0f && breathSync >= tuning.breathSyncNeeded * breathCounted;
            if (good)
            {
                ParalysisHits++;
                Pulse = Mathf.Max(RestPulse, Pulse - tuning.breathGoodPulse);
            }
            else Pulse += tuning.breathBadPulse;
            ParalysisHitsChanged?.Invoke(ParalysisHits);
            BreathGraded?.Invoke(good);
            BreathTime -= period;
            breathSync = breathCounted = 0f;
            if (ParalysisHits < tuning.paralysisBreaths) BreathStarted?.Invoke();
        }

        void EscapeParalysis()
        {
            Drowsiness = DrowsinessFloor;
            Sleep = Mathf.Max(0, Sleep - tuning.paralysisSleepCost);
            waitRelease = true;
            ParalysisEscaped?.Invoke();
            OpenEyes();
        }

        void FallAsleep()
        {
            float speed = Mathf.Clamp01(Mathf.InverseLerp(tuning.speedBonusWindow.y, tuning.speedBonusWindow.x, NightTime));
            AddScore(tuning.asleepPoints + tuning.speedBonusMax * speed);
            if (!hadParalysis) AddScore(tuning.noParalysisBonus);
            if (!fixedBlanket) AddScore(tuning.braveBonus);
            if (SleepDeprived) AddScore(tuning.deprivedBonus);   // «На пределе»
            SetState(NightState.Morning);
            Woke?.Invoke();
        }

        // Рассвет, а сна не было: жив, но следующая ночь — с недосыпом.
        void SleeplessMorning()
        {
            Sleepless = true;
            SetMultiplier(1f);
            LegOut = false;
            SetState(NightState.Morning);
            Woke?.Invoke();
        }

        void Die(DeathCause cause)
        {
            if (Tutorial) { Pulse = tuning.deathPulse - 25f; return; }   // в обучении сердце выдерживает

            Death = cause;
            SetState(NightState.Dead);
            Died?.Invoke();
        }

        void SetState(NightState s)
        {
            State = s;
            StateTime = 0;
            StateChanged?.Invoke(s);
        }

        void SetMultiplier(float value)
        {
            if (Mathf.Approximately(value, Multiplier)) return;
            Multiplier = value;
            MultiplierChanged?.Invoke(value);
        }

        void AddScore(float points)
        {
            if (SleepDeprived) points *= tuning.deprivedScoreMult;
            Score += points;
            NightScore += points;
        }
    }
}
