using UnityEngine;

namespace SleepWell
{
    // Player and room sounds: heart (tempo = pulse), your own breathing (slower as you fall asleep), the clock, the blanket, the paralysis hum.
    // Heart, breathing and hum go to the Player bus ("in the head", not spatial); the clock and blanket — to the Room bus, spatial.
    // Paralysis is a bus mix snapshot (AudioBus.SetParalysis): the world goes muffled, as if through cotton wool.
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

        // Paralysis: your own breathing plays in time with the cue — you breathe along with it. Clip: inhale 0–1.1 s, exhale 1.4–2.8 s;
        // at pitch 0.72 the inhale ends by 1.53 s, the exhale is 1.94–3.89 s (cue: inhale 1.6, exhale 2.2).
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

            // Paralysis: the world goes muffled, as if through cotton wool (bus mix snapshot); the heart and the hum remain.
            paralysisMix = Mathf.MoveTowards(paralysisMix, Paralysis ? 1f : 0f, Time.deltaTime * 3f);
            AudioBus.SetParalysis(paralysisMix);
            // The hum is also a warning: the eyes are closed, and drowsiness is already dangerous (a sharp opening means paralysis).
            bool drowsy = night.EyesShut && night.Drowsiness >= night.Tuning.dangerDrowsiness;
            hum.volume = Mathf.MoveTowards(hum.volume, Paralysis ? 0.25f : drowsy ? 0.08f : 0f, Time.deltaTime * (drowsy ? 0.3f : 2f));

            tickTimer -= Time.deltaTime;
            if (tickTimer <= 0 && active)
            {
                tickTimer = 1f;
                clock.PlayOneShot(tickClip, 0.1f);   // was 0.3 at source volume 0.35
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
