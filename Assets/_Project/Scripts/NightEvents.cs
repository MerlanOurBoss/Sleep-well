using System.Collections;
using UnityEngine;

namespace SleepWell
{
    // Новое с номером ночи — чтобы после третьей ночи было чего бояться, кроме цифр:
    //   • с 2-й — шаги за дверью, и свет в коридоре гаснет. Пока темно, пульс с закрытыми глазами растёт быстрее;
    //   • с 4-й — стук изнутри шкафа. Если глаза закрыты, сердце ёкает;
    //   • с 6-й — зовёт шёпотом у самого уха. Откроешь глаза в ответ — он стоит у кровати, и сердце подскакивает.
    //     Учит: когда зовут — не открывай;
    //   • с 7-й — в коридоре звонит телефон: пока звонит, шагов монстра не слышно (шина глохнет), лежишь вслепую;
    //   • с 8-й — на тумбочке сама заводится шкатулка: пока играет, а глаза закрыты, сердце успокаивается.
    //     Она замедляется и смолкает — тогда снова тихо и страшно;
    //   • с 9-й — дверь в комнату медленно открывается сама (RoomTraces) и стоит открытой до утра.
    // Перед ночью, где появляется новое, утренний экран намекает (UiText teaser2/4/6/7/8/9 и teaserFinal).
    public class NightEvents : MonoBehaviour
    {
        public const int DarkFrom = 2, KnockFrom = 4, CallFrom = 6, PhoneFrom = 7, MusicBoxFrom = 8, DoorFrom = 9;
        /// <summary>Ночи, перед которыми утром есть намёк на новое.</summary>
        public static readonly int[] NewAt = { DarkFrom, KnockFrom, CallFrom, PhoneFrom, MusicBoxFrom, DoorFrom };

        [SerializeField] NightController night;
        [SerializeField] Hallucinations visions;
        [Tooltip("Свет из коридора под дверью — гаснет")]
        [SerializeField] Light hallLight;
        [Tooltip("Дверь в комнату (открывается с 9-й ночи)")]
        [SerializeField] RoomTraces room;
        [Tooltip("Где он стоит, если открыть глаза на зов (ступни)")]
        [SerializeField] Vector3 callSpot = new(-0.55f, 0f, 1.3f);

        static readonly Vector3 BehindDoor = new(-2.2f, 0.05f, 1.4f), Wardrobe = new(1.6f, 1.1f, 0.7f),
            EarLeft = new(-0.3f, 0.9f, -1.6f), EarRight = new(0.3f, 0.9f, -1.6f),
            Corridor = new(-2.8f, 1.0f, 1.6f), Nightstand = new(0.95f, 0.68f, -1.5f), DoorEdge = new(-1.95f, 1.0f, 1.6f);

        AudioSource source, phone, musicBox;
        SoundPool steps, knocks, whispers;
        AudioClip ring, lullaby, doorCreak;
        float hallIntensity, darkTimer, knockTimer, callTimer, callWindow, dark, phoneTimer, boxTimer, doorTimer;
        bool hallDark, boxPlaying;

        void Awake()
        {
            steps = new SoundPool(ProceduralAudio.Footstep, 4);
            knocks = new SoundPool(ProceduralAudio.Knock, 3);
            whispers = new SoundPool(ProceduralAudio.Whisper, 3);
            ring = ProceduralAudio.PhoneRing();
            lullaby = ProceduralAudio.MusicBox();
            doorCreak = ProceduralAudio.Creak(1);
            source = SoundEmitter.Create(null, "Audio_NightEvents", BehindDoor, Bus.Monster, spatial: true, minDistance: 0.4f);
            source.transform.SetParent(transform, true);
            // телефон и шкатулка — звуки комнаты, их маскировка не трогает
            phone = SoundEmitter.Create(null, "Audio_Phone", Corridor, Bus.Room, spatial: true, minDistance: 0.6f);
            phone.transform.SetParent(transform, true);
            musicBox = SoundEmitter.Create(null, "Audio_MusicBox", Nightstand, Bus.Room, spatial: true, minDistance: 0.3f);
            musicBox.transform.SetParent(transform, true);
            if (hallLight != null) hallIntensity = hallLight.intensity;
        }

        void OnEnable()
        {
            night.EyesOpened += OnEyesOpened;
            night.NightStarted += ResetNight;
        }

        void OnDisable()
        {
            night.EyesOpened -= OnEyesOpened;
            night.NightStarted -= ResetNight;
            AudioBus.SetMask(Bus.Monster, 1f);
        }

        bool Running => night.State != NightState.Idle && night.State != NightState.Morning && night.State != NightState.Dead;

        void ResetNight()
        {
            StopAllCoroutines();
            hallDark = boxPlaying = false;
            musicBox.Stop();
            AudioBus.SetMask(Bus.Monster, 1f);
            darkTimer = Random.Range(15f, 30f);
            knockTimer = Random.Range(20f, 35f);
            callTimer = Random.Range(25f, 40f);
            phoneTimer = Random.Range(20f, 40f);    // телефон и дверь — по разу за ночь
            boxTimer = Random.Range(12f, 30f);
            doorTimer = Random.Range(20f, 45f);
            callWindow = 0f;
        }

        void Update()
        {
            bool running = Running;
            int n = night.Tutorial ? 0 : night.Night;

            // Свет в коридоре гаснет и загорается плавно; пока темно — пульс растёт быстрее. Шкатулка — наоборот.
            dark = Mathf.MoveTowards(dark, running && hallDark ? 1f : 0f, Time.deltaTime * 2f);
            if (hallLight != null) hallLight.intensity = hallIntensity * (1f - dark);
            night.ExtraPulseRise = !running ? 0f
                : (hallDark ? night.Tuning.darkPulseRise : 0f) - (boxPlaying && night.EyesShut ? night.Tuning.musicBoxCalm : 0f);
            if (!running)
            {
                if (musicBox.isPlaying) musicBox.Stop();
                boxPlaying = false;
                AudioBus.SetMask(Bus.Monster, 1f);
                return;
            }

            float dt = Time.deltaTime;
            callWindow -= dt;
            if (n >= DarkFrom && !hallDark && (darkTimer -= dt) <= 0f) StartCoroutine(HallGoesDark());
            if (n >= KnockFrom && (knockTimer -= dt) <= 0f) StartCoroutine(Knock());
            if (n >= CallFrom && night.State == NightState.EyesClosed && (callTimer -= dt) <= 0f) Call();
            if (n >= PhoneFrom && phoneTimer > 0f && (phoneTimer -= dt) <= 0f) StartCoroutine(Phone());
            if (n >= MusicBoxFrom && !boxPlaying && (boxTimer -= dt) <= 0f) StartCoroutine(MusicBox());
            if (n >= DoorFrom && doorTimer > 0f && (doorTimer -= dt) <= 0f) OpenDoor();
        }

        // Звонит телефон: пять звонков, и пока звенит — его шагов не слышно.
        IEnumerator Phone()
        {
            AudioBus.SetMask(Bus.Monster, night.Tuning.phoneMask);
            for (int i = 0; i < 5; i++)
            {
                phone.PlayOneShot(ring, 0.8f);
                yield return new WaitForSeconds(3f);   // звонок 1 с, пауза 2 с
            }
            AudioBus.SetMask(Bus.Monster, 1f);
        }

        // Шкатулка: играет, замедляется (ниже и реже) и смолкает.
        IEnumerator MusicBox()
        {
            boxPlaying = true;
            boxTimer = Random.Range(30f, 45f);
            musicBox.clip = lullaby;
            musicBox.pitch = 1f;
            musicBox.volume = 0.5f;
            musicBox.Play();
            float t = 0f, length = lullaby.length / 0.86f;   // средняя высота ~0.86
            while (t < length)   // по времени, а не по isPlaying: на паузе звук «не играет», а шкатулка не должна кончаться
            {
                t += Time.deltaTime;
                musicBox.pitch = Mathf.Lerp(1f, 0.72f, t / length);
                yield return null;
            }
            musicBox.Stop();
            boxPlaying = false;
        }

        // Дверь медленно открывается со скрипом; если глаза закрыты — слышишь только скрип.
        void OpenDoor()
        {
            doorTimer = 0f;
            if (room != null) room.OpenDoor(70f);
            source.transform.position = DoorEdge;
            source.pitch = 0.55f;
            source.PlayOneShot(doorCreak, 0.9f);
            if (night.EyesShut) night.Scare(night.Tuning.doorScare);
        }

        void PlayAt(SoundPool pool, Vector3 pos, float volume)
        {
            source.transform.position = pos;
            pool.Play(source, volume);
        }

        IEnumerator HallGoesDark()
        {
            hallDark = true;
            darkTimer = Random.Range(30f, 45f);
            for (int i = 0; i < 3; i++)                       // кто-то подошёл к двери…
            {
                PlayAt(steps, BehindDoor + new Vector3(0f, 0f, 0.6f - 0.3f * i), 0.6f);
                yield return new WaitForSeconds(0.55f);
            }
            yield return new WaitForSeconds(Random.Range(12f, 18f));   // …и стоит в темноте
            hallDark = false;
            PlayAt(steps, BehindDoor + new Vector3(0f, 0f, -0.6f), 0.4f);
        }

        IEnumerator Knock()
        {
            knockTimer = Random.Range(25f, 40f);
            if (night.EyesShut) night.Scare(night.Tuning.knockScare);
            for (int i = 0; i < 3; i++)
            {
                PlayAt(knocks, Wardrobe, 0.9f);
                yield return new WaitForSeconds(i == 1 ? 0.5f : 0.3f);
            }
        }

        void Call()
        {
            callTimer = Random.Range(25f, 40f);
            PlayAt(whispers, Random.value < 0.5f ? EarLeft : EarRight, 0.8f);
            callWindow = 2.5f;
        }

        // Открыл глаза на зов — он стоит у кровати.
        void OnEyesOpened()
        {
            if (callWindow <= 0f) return;
            callWindow = 0f;
            night.Scare(night.Tuning.callScare);
            if (visions != null) visions.ShowPhantom(callSpot, 1.2f);
        }
    }
}
