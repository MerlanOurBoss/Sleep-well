using System;
using UnityEngine;

namespace SleepWell
{
    public enum NightState { Idle, EyesOpen, EyesClosed, Opening, Paralysis, Microsleep, Morning, Dead }
    public enum DeathCause { None, HeartAttack, Paralysis, NoSleep }

    // The core of a single night: sleep, pulse, drowsiness, multiplier, blanket, sleep paralysis, score.
    // The night runs on the clock until dawn. Not asleep by 06:00 — a sleepless morning, and the next night is sleep-deprived:
    // drowsiness and pulse are higher from the start, the eyelids are heavy, microsleeps happen (the eyes close by themselves, the monster approaches),
    // the clock lies, footsteps and silhouettes appear (Hallucinations, DigitalClock). In return sleep builds faster, points ×1.5
    // and the "On the edge" bonus. A second sleepless night in a row — "You haven't slept for two days".
    // The finale is night SleepTuning.finalNight (10): he doesn't leave when you open your eyes, he stands in the shadow and watches,
    // and the pulse falls more slowly with open eyes. Fall asleep — the game is over ("Morning. Sunlight."). Don't — the finale repeats.
    // Tutorial — night 0 (BeginTutorial): no death and no paralysis, dawn never comes, steps are driven by TutorialGuide.
    // The run is driven by the interface (GameUI): BeginRun / BeginTutorial / ResumeRun / NextNight / StopRun; Idle before the start.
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
        /// <summary>This night comes after a night without sleep.</summary>
        public bool SleepDeprived { get; private set; }
        /// <summary>Morning came and the player never fell asleep (the next night will be sleep-deprived).</summary>
        public bool Sleepless { get; private set; }
        /// <summary>Tutorial night (night 0): no death and no paralysis, dawn never comes.</summary>
        public bool Tutorial { get; private set; }
        /// <summary>The last night of the run: fall asleep and the game is over.</summary>
        public bool FinalNight => !Tutorial && Night >= tuning.finalNight;
        /// <summary>Fell asleep on the final night — the game is completed (a special morning).</summary>
        public bool Completed => FinalNight && State == NightState.Morning && !Sleepless;

        /// <summary>Eyes shut — the monster is near: closed them yourself, opening slowly, or fell into a microsleep.</summary>
        public bool EyesShut => State == NightState.EyesClosed || State == NightState.Opening || State == NightState.Microsleep;
        /// <summary>Resting pulse: after a sleepless night the heart races even with open eyes.</summary>
        public float RestPulse => tuning.restPulse + (SleepDeprived ? tuning.deprivedRestPulse : 0f);
        float DrowsinessFloor => SleepDeprived ? tuning.deprivedDrowsiness : 0f;

        /// <summary>0 — start of the night, 1 — dawn.</summary>
        public float NightProgress => Mathf.Clamp01(NightTime / tuning.nightLength);
        /// <summary>Time on the clock, in hours: from nightStartHour to dawnHour.</summary>
        public float ClockHours => Mathf.Lerp(tuning.nightStartHour, tuning.dawnHour, NightProgress);

        public event Action Beat, EyesClosed, EyesOpened, LegWentOut, LegTouched, BlanketFixed;
        public event Action ParalysisStarted, ParalysisEscaped, Woke, Died;
        /// <summary>A night started (new, next, resumed or tutorial) — the scene prepares the room.</summary>
        public event Action NightStarted;
        // For the HUD — no polling every frame (gamedev:game-ui-ux, "Drive the HUD from events").
        public event Action<NightState> StateChanged;
        public event Action<float> MultiplierChanged;
        public event Action<int> ParalysisHitsChanged;

        float legTimer, legOutTime, openingTimer, beatPhase, microsleepTimer;
        bool legTouched, waitRelease, hadParalysis, fixedBlanket, closedOnEdge, edgeTaken;

        /// <summary>The tutorial reached the "fall asleep" step: before it, sleep in the tutorial stops short of 100 % so steps can't be skipped.</summary>
        public bool TutorialSleepAllowed { get; set; }
        const float TutorialSleepCap = 90f;

        void Start()
        {
            Pulse = RestPulse;
            SetState(NightState.Idle);
        }

        /// <summary>A new run from the first night.</summary>
        public void BeginRun()
        {
            Night = 1;
            Score = 0;
            SleepDeprived = Sleepless = Tutorial = false;
            StartNight();
        }

        /// <summary>Tutorial night 0; after it — night 1 with a zero score.</summary>
        public void BeginTutorial()
        {
            Night = 0;
            Score = 0;
            SleepDeprived = Sleepless = false;
            Tutorial = true;
            StartNight();
            legTimer = float.MaxValue;   // the leg comes out when the tutorial gets to it (ForceLegOut)
        }

        /// <summary>Continue a saved run from the start of night n.</summary>
        public void ResumeRun(int n, float score, bool deprived)
        {
            Night = Mathf.Max(1, n);
            Score = score;
            SleepDeprived = deprived;
            Sleepless = Tutorial = false;
            StartNight();
        }

        /// <summary>Tutorial: the leg slips out now.</summary>
        public void ForceLegOut()
        {
            if (LegOut) return;
            legTimer = 0f;
            TickLeg(0f);
        }

        /// <summary>The next night after the morning.</summary>
        public void NextNight()
        {
            PeekNextNight(out int n, out bool deprived);
            if (Tutorial) { Tutorial = false; Score = 0; }
            Night = n;
            SleepDeprived = deprived;
            Sleepless = false;
            StartNight();
        }

        /// <summary>What the next night after this morning will be (for NextNight and the morning save).</summary>
        public void PeekNextNight(out int night, out bool deprived)
        {
            if (Tutorial) { night = 1; deprived = false; }
            else if (FinalNight && Sleepless) { night = Night; deprived = true; }   // the finale must be slept through: the same night, now sleep-deprived
            else { night = Night + 1; deprived = Sleepless; }
        }

        /// <summary>Quit to the menu: everything freezes until the next BeginRun.</summary>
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
            hadParalysis = fixedBlanket = closedOnEdge = edgeTaken = false;
            TutorialSleepAllowed = false;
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
                    // in the finale he stands in the shadow and watches — the heart calms down slowly even with open eyes
                    Pulse = Mathf.Max(RestPulse, Pulse - tuning.pulseFallOpen * (FinalNight ? tuning.finalPulseFall : 1f) * dt);
                    Sleep = Mathf.Max(0, Sleep - SleepLossOpen * dt);
                    Drowsiness = Mathf.Max(DrowsinessFloor, Drowsiness - tuning.drowsLoss * dt);
                    TickLeg(dt);
                    if (input.Blanket && LegOut) FixBlanket(false);
                    if (input.Held && !waitRelease) CloseEyes();
                    else if (SleepDeprived && (microsleepTimer -= dt) <= 0) StartMicrosleep();
                    break;

                case NightState.Microsleep:
                    // Fell asleep without meaning to: no rest, and the monster approaches. Wake up — Space or a tap.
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
                        float cap = Tutorial && !TutorialSleepAllowed ? TutorialSleepCap : 100f;
                        float gain = Mathf.Clamp(cap - Sleep, 0f, rate * warm * dt);
                        Sleep += gain;
                        AddScore(gain * tuning.pointsPerSleepPercent * Multiplier);
                    }
                    TickLeg(dt);
                    if (input.Blanket && LegOut) FixBlanket(true);

                    if (Sleep >= 100) FallAsleep();
                    else if (Pulse >= tuning.deathPulse) Die(DeathCause.HeartAttack);
                    // Not "released this frame" but "not held": a release during pause or while minimized gets lost,
                    // and the eyes would stay closed with nothing pressed. A lost release counts as a slow opening (no paralysis).
                    else if (!input.Held)
                    {
                        if (!input.Released || input.ReleasedSmooth) { openingTimer = tuning.smoothOpenDelay; SetState(NightState.Opening); }
                        else SharpOpen();
                    }
                    break;

                case NightState.Opening:
                    // Slow opening: safe, but the pulse keeps rising for another second.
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

            // Dawn waits during paralysis: otherwise morning pulls you out of it for free. Break free — and it's morning right away.
            bool awake = State != NightState.Morning && State != NightState.Dead && State != NightState.Paralysis;
            if (awake && !Tutorial && NightTime >= tuning.nightLength)
            {
                if (SleepDeprived) Die(DeathCause.NoSleep);   // a second night without sleep in a row
                else SleeplessMorning();
            }
        }

        /// <summary>Extra pulse rise with closed eyes from night events (e.g. the hallway light went out).</summary>
        public float ExtraPulseRise { get; set; }

        /// <summary>A scare: the heart skips (the monster lunged, knocking in the wardrobe, your name is called).</summary>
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

        // The pulse drives the heart clock: the heartbeat sounds from it.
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
            // The touch is the monster's doing, and he only exists while the eyes are closed.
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
            // "Close call" — once per night and only if you held on: otherwise it gets farmed with quick taps around 160.
            if (closedOnEdge && !edgeTaken && ClosedTime >= tuning.edgeMinClosed) { AddScore(tuning.edgeBonus); edgeTaken = true; }
            closedOnEdge = false;
            SetState(NightState.EyesOpen);
            EyesOpened?.Invoke();
        }

        void ScheduleMicrosleep() => microsleepTimer = UnityEngine.Random.Range(tuning.microsleepEvery.x, tuning.microsleepEvery.y);

        void StartMicrosleep()
        {
            ClosedTime = 0;
            SetState(NightState.Microsleep);
            EyesClosed?.Invoke();   // the monster comes out as if you closed your eyes yourself
        }

        void EndMicrosleep()
        {
            waitRelease = true;     // the Space press that woke you must not close the eyes right away
            ScheduleMicrosleep();
            SetState(NightState.EyesOpen);
            EyesOpened?.Invoke();
        }

        void SharpOpen()
        {
            float d = Drowsiness, danger = tuning.dangerDrowsiness;
            if (d >= danger && !Tutorial)   // no paralysis in the tutorial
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

        // ------------------------------------------------------------------ breathing in paralysis
        // To break free, breathe evenly, as advised for real sleep paralysis: hold (Space, finger) — inhale,
        // release — exhale, in time with the cue (the ring in GameUI, your own breath sound in SleepAudio). Each breath
        // is graded as a whole: matched by breathSyncNeeded — even (pulse down, closer to escape), otherwise — off-beat
        // (pulse jumps). Mashing the button or holding it all the time matches about half — it won't count.

        /// <summary>Pause before the first inhale: time to understand what's happening.</summary>
        public const float BreathLeadIn = 1f;
        /// <summary>Time within the current breath; below zero — still the pause before the first inhale.</summary>
        public float BreathTime { get; private set; }
        /// <summary>The cue says inhale now (hold), otherwise exhale (release).</summary>
        public bool BreathInhale => BreathTime >= 0f && BreathTime < tuning.breathIn;
        /// <summary>The player is breathing in time right now.</summary>
        public bool BreathInSync { get; private set; }
        /// <summary>An inhale started — a signal for the breath sound.</summary>
        public event Action BreathStarted;
        /// <summary>A breath was graded: true — even.</summary>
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
            if (SleepDeprived) AddScore(tuning.deprivedBonus);   // "On the edge"
            SetState(NightState.Morning);
            Woke?.Invoke();
        }

        // Dawn, and no sleep: alive, but the next night is sleep-deprived.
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
            if (Tutorial) { Pulse = tuning.deathPulse - 25f; return; }   // in the tutorial the heart holds out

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
