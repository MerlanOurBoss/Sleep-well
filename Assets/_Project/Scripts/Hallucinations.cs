using System.Collections;
using UnityEngine;

namespace SleepWell
{
    // Недосып (ночь после ночи без сна): мерещится.
    //   • Звуки — шаги через комнату, скрип шкафа, царапание под кроватью, шёпот за ухом. Звучат и с открытыми
    //     глазами, хотя настоящий монстр есть только пока они закрыты, — и через ту же шину, что и он.
    //   • Силуэт — открыл глаза, а в комнате стоит он. Миг — и пропал: исчезает сам, если моргнуть,
    //     закрыть глаза или посмотреть на часы.
    public class Hallucinations : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] HeadTurn head;
        [Tooltip("Модель силуэта (та же, что у монстра), выключена")]
        [SerializeField] GameObject phantom;
        [Tooltip("Где может стоять силуэт — точки ступней; все в кадре с подушки и не сливаются с тёмными углами")]
        [SerializeField] Vector3[] phantomSpots =
        {
            new(0.15f, 0f, 1.85f),   // против окна — чёрный на лунном свете
            new(-0.55f, 0f, 1.3f),   // слева, у изножья
            new(0.75f, 0f, 1.55f),   // у шкафа, на краю окна
        };
        [Tooltip("Куда смотрит силуэт — голова игрока на подушке")]
        [SerializeField] Vector3 headPoint = new(0f, 0f, -1.4f);

        // Откуда мерещатся звуки: от двери до окна, под кроватью, у шкафа, за ухом.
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

        /// <summary>Показать силуэт в точке (ступни), лицом к подушке. Пропадёт сам, если моргнуть или посмотреть на часы.</summary>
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

        // Несколько шагов через комнату — и тишина.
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
