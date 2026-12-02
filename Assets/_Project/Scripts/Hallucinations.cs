using System.Collections;
using UnityEngine;

namespace SleepWell
{
    // Sleep deprivation (the night after a sleepless night): you start seeing and hearing things.
    //   • Sounds — footsteps across the room, a wardrobe creak, scratching under the bed, a whisper behind the ear. They play even with open
    //     eyes, though the real monster only exists while they're closed — and through the same bus as him.
    //   • A silhouette — you open your eyes and he's standing in the room. A moment — and he's gone: vanishes by himself, or if you blink,
    //     close your eyes or look at the clock.
    public class Hallucinations : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] HeadTurn head;
        [Tooltip("The silhouette model (the same as the monster's), disabled")]
        [SerializeField] GameObject phantom;
        [Tooltip("Where the silhouette can stand — feet points; all in view from the pillow and not lost in dark corners")]
        [SerializeField] Vector3[] phantomSpots =
        {
            new(0.15f, 0f, 1.85f),   // against the window — black on moonlight
            new(-0.55f, 0f, 1.3f),   // on the left, at the foot of the bed
            new(0.75f, 0f, 1.55f),   // by the wardrobe, at the edge of the window
        };
        [Tooltip("Where the silhouette looks — the player's head on the pillow")]
        [SerializeField] Vector3 headPoint = new(0f, 0f, -1.4f);

        // Where phantom sounds come from: door to window, under the bed, by the wardrobe, behind the ear.
        static readonly Vector3 Door = new(-1.6f, 0.05f, 1.4f), Window = new(0.3f, 0.05f, 2.1f), RoomMid = new(0.9f, 0.05f, 1.5f),
            WardrobePos = new(1.6f, 1.0f, 0.7f), UnderBed = new(0.2f, 0.05f, -0.5f), BehindEar = new(-0.35f, 0.95f, -1.75f);

        AudioSource source;
        SoundPool steps, creaks, scratches, whispers;
        float soundTimer = 5f, phantomLeft, phantomCooldown;

        void Awake()
        {
            steps = new SoundPool(ProceduralAudio.Footstep, 4);
            creaks = new SoundPool(ProceduralAudio.Creak, 3);
            scratches = new SoundPool(ProceduralAudio.Scratch, 3);
            whispers = new SoundPool(ProceduralAudio.Whisper, 3);
            source = SoundEmitter.Create(null, "Audio_Phantom", RoomMid, Bus.Monster, spatial: true, minDistance: 0.4f);
            source.transform.SetParent(transform, true);
            if (phantom != null) phantom.SetActive(false);
        }

        void OnEnable() => night.EyesOpened += OnEyesOpened;
        void OnDisable() => night.EyesOpened -= OnEyesOpened;

        bool NightRunning => night.State != NightState.Idle && night.State != NightState.Morning && night.State != NightState.Dead;

        void OnEyesOpened()
        {
            if (!night.SleepDeprived || phantom == null || phantomCooldown > 0f || phantomSpots.Length == 0) return;
            if (Random.value >= night.Tuning.phantomChance) return;
            ShowPhantom(phantomSpots[Random.Range(0, phantomSpots.Length)], Random.Range(0.7f, 1.5f));
            phantomCooldown = 15f;
        }

        /// <summary>Show the silhouette at a point (feet), facing the pillow. It disappears by itself, or if you blink or look at the clock.</summary>
        public void ShowPhantom(Vector3 at, float seconds)
        {
            if (phantom == null) return;
            Vector3 look = headPoint - at;
            look.y = 0f;
            phantom.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look));
            phantom.SetActive(true);
            phantomLeft = seconds;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            phantomCooldown -= dt;

            if (phantom != null && phantom.activeSelf)
            {
                phantomLeft -= dt;
                bool gone = phantomLeft <= 0f || night.State != NightState.EyesOpen || (head != null && head.LookingAtClock);
                if (gone) phantom.SetActive(false);
            }

            if (!night.SleepDeprived || !NightRunning)
            {
                soundTimer = 5f;
                return;
            }
            if ((soundTimer -= dt) > 0f) return;
            var every = night.Tuning.phantomSoundEvery;
            soundTimer = Random.Range(every.x, every.y);
            switch (Random.Range(0, 4))
            {
                case 0: StartCoroutine(Walk(Random.value < 0.5f ? Door : Window, RoomMid)); break;
                case 1: PlayAt(creaks, WardrobePos, 0.7f); break;
                case 2: PlayAt(scratches, UnderBed, 0.6f); break;
                default: PlayAt(whispers, BehindEar, 0.35f); break;
            }
        }

        void PlayAt(SoundPool pool, Vector3 pos, float volume)
        {
            source.transform.position = pos;
            pool.Play(source, volume);
        }

        // A few steps across the room — and silence.
        IEnumerator Walk(Vector3 from, Vector3 to)
        {
            const int count = 4;
            for (int i = 0; i < count; i++)
            {
                PlayAt(steps, Vector3.Lerp(from, to, i / (count - 1f)), 0.7f);
                yield return new WaitForSeconds(Random.Range(0.45f, 0.6f));
            }
        }
    }
}
