using System.Collections;
using UnityEngine;

namespace SleepWell
{
    // Something new with each night number — so after night three there's more to fear than numbers:
    //   • from night 2 — footsteps behind the door, and the hallway light goes out. While it's dark the pulse rises faster with closed eyes;
    //   • from night 4 — knocking inside the wardrobe. If the eyes are closed, the heart skips;
    //   • from night 6 — a whisper calls right at your ear. Open your eyes in response — he stands by the bed, and the heart jumps.
    //     Teaches: when you're called, don't open;
    //   • from night 7 — a phone rings in the hallway: while it rings, the monster's footsteps can't be heard (the bus is muted), you lie blind;
    //   • from night 8 — a music box on the nightstand starts by itself: while it plays and the eyes are closed, the heart calms down.
    //     It slows down and falls silent — then it's quiet and scary again;
    //   • from night 9 — the bedroom door slowly opens by itself (RoomTraces) and stays open until morning.
    // Before a night that brings something new, the morning screen drops a hint (UiText teaser2/4/6/7/8/9 and teaserFinal).
    public class NightEvents : MonoBehaviour
    {
        public const int DarkFrom = 2, KnockFrom = 4, CallFrom = 6, PhoneFrom = 7, MusicBoxFrom = 8, DoorFrom = 9;
        /// <summary>Nights that get a morning hint about something new.</summary>
        public static readonly int[] NewAt = { DarkFrom, KnockFrom, CallFrom, PhoneFrom, MusicBoxFrom, DoorFrom };

        [SerializeField] NightController night;
        [SerializeField] Hallucinations visions;
        [Tooltip("Hallway light under the door — goes out")]
        [SerializeField] Light hallLight;
        [Tooltip("The bedroom door (opens from night 9)")]
        [SerializeField] RoomTraces room;
        [Tooltip("Where he stands if you open your eyes when called (feet)")]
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
            // the phone and the music box are room sounds, the masking doesn't touch them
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
            night.StateChanged += OnStateChanged;
        }

        void OnDisable()
        {
            night.EyesOpened -= OnEyesOpened;
            night.NightStarted -= ResetNight;
            night.StateChanged -= OnStateChanged;
            AudioBus.SetMask(Bus.Monster, 1f);
        }

        // Morning, death or quitting to the menu — the night is over: the phone doesn't ring on the morning screen, footsteps don't play out.
        void OnStateChanged(NightState s)
        {
            if (s != NightState.Morning && s != NightState.Dead && s != NightState.Idle) return;
            StopAllCoroutines();
            hallDark = boxPlaying = false;
            phone.Stop();
            source.Stop();
            musicBox.Stop();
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
            phoneTimer = Random.Range(20f, 40f);    // the phone and the door — once per night
            boxTimer = Random.Range(12f, 30f);
            doorTimer = Random.Range(20f, 45f);
            callWindow = 0f;
        }

        void Update()
        {
            bool running = Running;
            int n = night.Tutorial ? 0 : night.Night;

            // The hallway light goes out and comes back smoothly; while it's dark the pulse rises faster. The music box does the opposite.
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

        // The phone rings: five rings, and while it rings his footsteps can't be heard.
        IEnumerator Phone()
        {
            AudioBus.SetMask(Bus.Monster, night.Tuning.phoneMask);
            for (int i = 0; i < 5; i++)
            {
                phone.PlayOneShot(ring, 0.8f);
                yield return new WaitForSeconds(3f);   // ring 1 s, pause 2 s
            }
            AudioBus.SetMask(Bus.Monster, 1f);
        }

        // Music box: plays, slows down (lower and sparser) and falls silent.
        IEnumerator MusicBox()
        {
            boxPlaying = true;
            boxTimer = Random.Range(30f, 45f);
            musicBox.clip = lullaby;
            musicBox.pitch = 1f;
            musicBox.volume = 0.5f;
            musicBox.Play();
            float t = 0f, length = lullaby.length / 0.86f;   // average pitch ~0.86
            while (t < length)   // by time, not by isPlaying: on pause the sound "isn't playing", but the music box must not end
            {
                t += Time.deltaTime;
                musicBox.pitch = Mathf.Lerp(1f, 0.72f, t / length);
                yield return null;
            }
            musicBox.Stop();
            boxPlaying = false;
        }

        // The door slowly opens with a creak; if the eyes are closed you only hear the creak.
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
            for (int i = 0; i < 3; i++)                       // someone came up to the door…
            {
                PlayAt(steps, BehindDoor + new Vector3(0f, 0f, 0.6f - 0.3f * i), 0.6f);
                yield return new WaitForSeconds(0.55f);
            }
            yield return new WaitForSeconds(Random.Range(12f, 18f));   // …and stands in the dark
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

        // Opened the eyes when called — he stands by the bed.
        void OnEyesOpened()
        {
            if (callWindow <= 0f) return;
            callWindow = 0f;
            night.Scare(night.Tuning.callScare);
            if (visions != null) visions.ShowPhantom(callSpot, 1.2f);
        }
    }
}
