using UnityEngine;

namespace SleepWell
{
    // Звуки игрока и комнаты: сердце (темп = пульс), своё дыхание (медленнее по мере сна), часы, одеяло, гул паралича.
    // Сердце, дыхание и гул — в шине Player («в голове», без объёма); часы и одеяло — в шине Room, объёмные.
    // Паралич — снимок микса шин (AudioBus.SetParalysis): мир глохнет, как в вате.
    public class SleepAudio : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] Vector3 clockPos, feetPos;

        AudioSource heart, breath, hum, clock, feet;
        AudioClip heartClip, breathClip, tickClip, rustleClip, scratchClip;
        float breathTimer, tickTimer, paralysisMix;

        void Awake()
        {
            heartClip = ProceduralAudio.Heartbeat();
            breathClip = ProceduralAudio.Breath("player_breath", 700, 0);
            tickClip = ProceduralAudio.Tick();
            rustleClip = ProceduralAudio.Rustle();
            scratchClip = ProceduralAudio.Scratch();

            heart = SoundEmitter.Create(transform, "Audio_Heart", Vector3.zero, Bus.Player, spatial: false);
            breath = SoundEmitter.Create(transform, "Audio_Breath", Vector3.zero, Bus.Player, spatial: false);
            hum = SoundEmitter.Create(transform, "Audio_Hum", Vector3.zero, Bus.Player, spatial: false);
            hum.clip = ProceduralAudio.Hum();
            hum.loop = true;
            hum.volume = 0;
            clock = SoundEmitter.Create(null, "Audio_Clock", clockPos, Bus.Room, spatial: true, minDistance: 0.5f);
            feet = SoundEmitter.Create(null, "Audio_Feet", feetPos, Bus.Room, spatial: true, minDistance: 0.5f);
            clock.transform.SetParent(transform, true);
            feet.transform.SetParent(transform, true);
        }

        void OnDestroy() => AudioBus.SetParalysis(0f);

        void Start() => hum.Play();

        void OnEnable()
        {
            night.Beat += OnBeat;
            night.LegWentOut += OnLegOut;
            night.BlanketFixed += OnBlanketFixed;
            night.LegTouched += OnLegTouched;
            night.BreathStarted += OnBreathCue;
        }

        void OnDisable()
        {
            night.Beat -= OnBeat;
            night.LegWentOut -= OnLegOut;
            night.BlanketFixed -= OnBlanketFixed;
            night.LegTouched -= OnLegTouched;
            night.BreathStarted -= OnBreathCue;
        }

        float Fear => Mathf.InverseLerp(night.Tuning.restPulse, night.Tuning.deathPulse, night.Pulse);
        bool Paralysis => night.State == NightState.Paralysis;

        void OnBeat()
        {
            float vol = Paralysis ? 1f : night.EyesShut ? Mathf.Lerp(0.3f, 1f, Fear) : Mathf.Lerp(0.15f, 0.6f, Fear);
            heart.PlayOneShot(heartClip, vol);
        }

        // Паралич: своё дыхание звучит в такт подсказке — по нему и дышишь. Клип: вдох 0–1.1 с, выдох 1.4–2.8 с;
        // на высоте 0.72 вдох кончается к 1.53 с, выдох — 1.94–3.89 с (подсказка: вдох 1.6, выдох 2.2).
        void OnBreathCue()
        {
            breath.pitch = 0.72f;
            breath.PlayOneShot(breathClip, 0.7f);
        }

        void OnLegOut() => feet.PlayOneShot(rustleClip, 0.8f);
        void OnBlanketFixed() => feet.PlayOneShot(rustleClip, 1f);

        void OnLegTouched()
        {
            feet.PlayOneShot(scratchClip, 1f);
#if UNITY_ANDROID || UNITY_IOS
            if (GameSettings.Vibration) Handheld.Vibrate();
#endif
        }

        void Update()
        {
            bool active = night.State != NightState.Dead && night.State != NightState.Morning && night.State != NightState.Idle;

            // Паралич: мир глохнет, как в вате (снимок микса шин), остаются сердце и гул.
            paralysisMix = Mathf.MoveTowards(paralysisMix, Paralysis ? 1f : 0f, Time.deltaTime * 3f);
            AudioBus.SetParalysis(paralysisMix);
            // Гул — и предупреждение: глаза закрыты, а дрёма уже опасная (открыть резко — паралич).
            bool drowsy = night.EyesShut && night.Drowsiness >= night.Tuning.dangerDrowsiness;
            hum.volume = Mathf.MoveTowards(hum.volume, Paralysis ? 0.25f : drowsy ? 0.08f : 0f, Time.deltaTime * (drowsy ? 0.3f : 2f));

            tickTimer -= Time.deltaTime;
            if (tickTimer <= 0 && active)
            {
                tickTimer = 1f;
                clock.PlayOneShot(tickClip, 0.1f);   // раньше 0.3 при громкости источника 0.35
            }

            breathTimer -= Time.deltaTime;
            if (breathTimer <= 0 && active && !Paralysis)
            {
                float sleep = night.Sleep / 100f;
                breathTimer = Mathf.Lerp(3.2f, 6.5f, sleep) / Mathf.Lerp(1f, 1.8f, Fear);
                breath.pitch = Mathf.Lerp(1.05f, 0.85f, sleep);
                breath.PlayOneShot(breathClip, Mathf.Lerp(0.35f, 0.2f, sleep));
            }
        }
    }
}
