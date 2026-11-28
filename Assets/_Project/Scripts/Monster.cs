using UnityEngine;

namespace SleepWell
{
    // Монстр — слышимый пульс: чем выше пульс, тем ближе он к кровати.
    // Есть только пока глаза закрыты; открыл — звуки обрываются за 50 мс.
    // Точки — где стоят его ступни. У самого лица он наклоняется над кроватью (модель CreatureLean).
    public class Monster : MonoBehaviour
    {
        [SerializeField] NightController night;
        [Tooltip("Модели из Blender: стоит / навис над кроватью")]
        [SerializeField] GameObject standing, leaning;
        [SerializeField] Vector3 wardrobe, underBed, roomMid, bedSide, bedFoot, overFace;
        [Tooltip("Куда он смотрит, когда стоит на месте, — голова игрока на подушке")]
        [SerializeField] Vector3 headPoint = new(0, 0, -1.5f);
        [Tooltip("С какого пульса он наклоняется к лицу")]
        [SerializeField] float leanPulse = 165f;
        [Tooltip("Показывать монстра сквозь веки (клавиша X) — для плейтеста")]
        [SerializeField] bool xray;

        public bool Xray { get => xray; set => xray = value; }

        // Два источника: у ног (шаги, скрипы, царапание) и у головы (дыхание, шёпот). Голова у стоящего —
        // на 1.95 м, у наклонившегося над кроватью — над лицом игрока (как в модели CreatureLean).
        static readonly Vector3 HeadStanding = new(0.02f, 1.95f, 0.22f), HeadLeaning = new(0.02f, 0.93f, 0.97f);

        AudioSource feet, head;
        SoundEmitter feetEmitter, headEmitter;
        SoundPool steps, creaks, scratches, whispers;
        Vector3 hidden;
        float stepDistance, idleTimer, whisperTimer, fade;
        bool wasAtEdge;

        void Awake()
        {
            steps = new SoundPool(ProceduralAudio.Footstep, 4);
            creaks = new SoundPool(ProceduralAudio.Creak, 3);
            scratches = new SoundPool(ProceduralAudio.Scratch, 3);
            whispers = new SoundPool(ProceduralAudio.Whisper, 3);

            feet = SoundEmitter.Create(transform, "Feet", new Vector3(0, 0.05f, 0), Bus.Monster, spatial: true);
            head = SoundEmitter.Create(transform, "Head", HeadStanding, Bus.Monster, spatial: true, minDistance: 0.3f);
            feetEmitter = feet.GetComponent<SoundEmitter>();
            headEmitter = head.GetComponent<SoundEmitter>();
            head.clip = ProceduralAudio.Breath("monster_breath", 450, 0.35f);
            head.loop = true;
            head.volume = 0;

            hidden = wardrobe;
            transform.position = hidden;
        }

        void Start() => head.Play();

        void OnEnable() => night.EyesClosed += Appear;
        void OnDisable() => night.EyesClosed -= Appear;

        void Appear()
        {
            // С каждого захода он выходит то из шкафа, то из-под кровати.
            hidden = Random.value < 0.5f ? wardrobe : underBed;
            transform.position = TargetFor(night.Pulse - 15f);
            wasAtEdge = night.Pulse >= 130;
            idleTimer = Random.Range(0.5f, 1.5f);
        }

        Vector3 TargetFor(float p)
        {
            Vector3 edge = night.LegOut ? bedFoot : bedSide;
            if (p < 100) return hidden;
            if (p < 125) return Vector3.Lerp(hidden, roomMid, (p - 100) / 25f);
            if (p < 140) return Vector3.Lerp(roomMid, edge, (p - 125) / 15f);
            if (p < 160) return edge;
            return Vector3.Lerp(edge, overFace, Mathf.Clamp01((p - 160) / 12f));
        }

        void Update()
        {
            bool present = night.EyesShut;
            fade = Mathf.MoveTowards(fade, present ? 1 : 0, Time.deltaTime / 0.05f);
            feet.volume = fade;
            float p = night.Pulse;
            bool lean = p >= leanPulse;
            standing.SetActive(present && xray && !lean);
            leaning.SetActive(present && xray && lean);
            head.transform.localPosition = lean ? HeadLeaning : HeadStanding;
            head.volume = fade * (p < 130 ? 0f : p < 160 ? 0.35f : 0.9f);

            // В шкафу его почти не слышно, под кроватью — глухо; вышел — звук открывается.
            float shelter = (hidden == wardrobe ? 0.85f : 0.6f) * (1f - Mathf.Clamp01(Vector3.Distance(transform.position, hidden) / 0.5f));
            feetEmitter.Occlusion = shelter;
            headEmitter.Occlusion = shelter;
            if (!present) return;

            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, TargetFor(p), 1.4f * Time.deltaTime);
            Vector3 moved = transform.position - before;
            Vector3 face = moved.sqrMagnitude > 1e-6f ? moved : headPoint - transform.position;
            face.y = 0;
            if (face.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 360f * Time.deltaTime);
            stepDistance += moved.magnitude;
            if (stepDistance > 0.55f)
            {
                stepDistance = 0;
                steps.Play(feet, 0.8f);
            }

            if (p < 100)
            {
                idleTimer -= Time.deltaTime;
                if (idleTimer <= 0)
                {
                    idleTimer = Random.Range(2f, 4f);
                    (hidden == wardrobe ? creaks : scratches).Play(feet, 0.6f);
                }
            }

            bool atEdge = p >= 140;
            if (atEdge && !wasAtEdge) creaks.Play(feet, 1f); // сел на край — скрип пружин
            wasAtEdge = atEdge;

            if (p >= 160)
            {
                whisperTimer -= Time.deltaTime;
                if (whisperTimer <= 0)
                {
                    whisperTimer = Random.Range(2f, 3.5f);
                    whispers.Play(head, 0.6f);   // шёпот — от головы, у лица
                }
            }
        }
    }
}
