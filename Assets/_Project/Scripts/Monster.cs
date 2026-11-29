using UnityEngine;

namespace SleepWell
{
    // Монстр — его слышно, пока глаза закрыты: чем выше пульс, тем ближе он к кровати.
    // Открыл глаза — звуки обрываются за 50 мс. Точки — где стоят его ступни; у самого лица он наклоняется
    // над кроватью (модель CreatureLean).
    // У него есть своя воля, чтобы звук не превращался в шкалу пульса:
    //   • подходит то справа, то слева от кровати;
    //   • иногда рвётся вперёд — быстрые шаги, и сердце ёкает (SleepTuning.monsterRushScare);
    //   • иногда замирает и затаивает дыхание — тишина, потом скрип: он снова двинулся.
    // Сонный паралич — его видно: стоит у изножья и подходит к лицу с ростом пульса, отступает, когда дышишь ровно.
    // Смерть (сердце, паралич) — веки распахиваются, а он навис над лицом и кричит.
    // В кровать он не заходит: путь к другому краю идёт вокруг изножья, а наклонившись над кроватью, он держится
    // над одеялом (поднимаем модель тем выше, чем ближе ступни к кровати).
    public class Monster : MonoBehaviour
    {
        [SerializeField] NightController night;
        [Tooltip("Модели из Blender: стоит / навис над кроватью")]
        [SerializeField] GameObject standing, leaning;
        [SerializeField] Vector3 wardrobe, underBed, roomMid, bedSide, bedFoot, overFace;
        [Tooltip("Те же точки с левой стороны кровати")]
        [SerializeField] Vector3 bedSideLeft = new(-1.0f, 0, -0.9f), overFaceLeft = new(-0.95f, 0, -1.2f);
        [Tooltip("Смерть: где стоит (правая сторона; слева — зеркально) и куда наклонился — в кадре с подушки " +
                 "высокий силуэт тянет руку к лицу")]
        [SerializeField] Vector3 deathFeet = new(0.75f, 0, -0.6f), deathFacing = new(-0.9f, 0, -0.45f);
        [Tooltip("Паралич: он виден. Начинает у изножья, при пульсе выше обходит кровать (угол) и наклоняется к лицу " +
                 "(поза смерти). Правая сторона; слева — зеркально")]
        [SerializeField] Vector3 paraFootFeet = new(0.3f, 0, 0.9f), paraFootFacing = new(0, 0, -1f);
        [SerializeField] Vector3 paraCornerFeet = new(0.9f, 0, 0.2f), paraCornerFacing = new(-0.85f, 0, -0.55f);
        [Tooltip("Кровать сверху: x, z (как в Bed.fbx) — сквозь неё он не ходит")]
        [SerializeField] Rect bedArea = new(-0.52f, -1.97f, 1.04f, 2.23f);
        [Tooltip("Наклонившись над кроватью вплотную, он поднимается на столько, чтобы руки и торс не уходили в одеяло")]
        [SerializeField] float leanLift = 0.25f;
        [Tooltip("Финальная ночь: открыл глаза — он не уходит, а стоит здесь, против окна, и смотрит")]
        [SerializeField] Vector3 finalShadowFeet = new(0.5f, 0, 1.95f);   // у правого края окна: левее его заслоняет сдвинутый стул с пальто
        [Tooltip("Куда он смотрит, когда стоит на месте, — голова игрока на подушке")]
        [SerializeField] Vector3 headPoint = new(0, 0, -1.5f);
        [Tooltip("С какого пульса он наклоняется к лицу")]
        [SerializeField] float leanPulse = 165f;
        [Tooltip("Показывать монстра сквозь веки (клавиша X) — для плейтеста")]
        [SerializeField] bool xray;

        public bool Xray { get => xray; set => xray = value; }

        enum Mood { Stalk, Rush, Freeze }

        // Два источника: у ног (шаги, скрипы, царапание) и у головы (дыхание, шёпот). Голова у стоящего —
        // на 1.95 м, у наклонившегося над кроватью — над лицом игрока (как в модели CreatureLean).
        static readonly Vector3 HeadStanding = new(0.02f, 1.95f, 0.22f), HeadLeaning = new(0.02f, 0.93f, 0.97f);

        AudioSource feet, head;
        SoundEmitter feetEmitter, headEmitter;
        SoundPool steps, creaks, scratches, whispers;
        AudioClip stinger;
        Vector3 hidden;
        float stepDistance, idleTimer, whisperTimer, fade, moodLeft, paraCloseness, pathPulse;
        bool wasAtEdge, leftSide, dying, inParalysis;
        Mood mood;

        void Awake()
        {
            steps = new SoundPool(ProceduralAudio.Footstep, 4);
            creaks = new SoundPool(ProceduralAudio.Creak, 3);
            scratches = new SoundPool(ProceduralAudio.Scratch, 3);
            whispers = new SoundPool(ProceduralAudio.Whisper, 3);
            stinger = ProceduralAudio.Stinger();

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

        void OnEnable()
        {
            night.EyesClosed += Appear;
            night.Died += OnDied;
            night.StateChanged += OnStateChanged;
        }

        void OnDisable()
        {
            night.EyesClosed -= Appear;
            night.Died -= OnDied;
            night.StateChanged -= OnStateChanged;
        }

        void Appear()
        {
            // С каждого захода он выходит то из шкафа, то из-под кровати и идёт то к правому, то к левому краю.
            hidden = Random.value < 0.5f ? wardrobe : underBed;
            leftSide = Random.value < 0.5f;
            pathPulse = night.Pulse - 15f;
            transform.position = TargetFor(pathPulse);
            wasAtEdge = night.Pulse >= 130;
            idleTimer = Random.Range(0.5f, 1.5f);
            mood = Mood.Stalk;
            moodLeft = Random.Range(2f, 4f);
        }

        Vector3 Edge => night.LegOut ? bedFoot : leftSide ? bedSideLeft : bedSide;
        Vector3 Face => leftSide ? overFaceLeft : overFace;

        // Угол у изножья со своей стороны — через него он обходит кровать.
        Vector3 FootCorner => new((leftSide ? bedArea.xMin : bedArea.xMax) + (leftSide ? -0.4f : 0.4f), 0f, bedArea.yMax + 0.4f);
        // Из-под кровати он выползает через изножье.
        Vector3 UnderBedExit => new(0f, 0f, bedArea.yMax + 0.4f);

        // Где он при таком пульсе: путь — ломаная в обход кровати, отрезки — по пульсу.
        Vector3 TargetFor(float p)
        {
            if (p < 100) return hidden;
            if (p < 125)
                return hidden == underBed ? PathLerp((p - 100) / 25f, hidden, UnderBedExit, roomMid)
                                          : Vector3.Lerp(hidden, roomMid, (p - 100) / 25f);
            if (p < 140) return PathLerp((p - 125) / 15f, roomMid, FootCorner, Edge);
            if (p < 160) return Edge;
            float t = Mathf.Clamp01((p - 160) / 12f);
            return night.LegOut ? PathLerp(t, Edge, FootCorner, Face) : Vector3.Lerp(Edge, Face, t);
        }

        // Точка на ломаной a–b–c по доле пути t (по длине).
        static Vector3 PathLerp(float t, Vector3 a, Vector3 b, Vector3 c)
        {
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), d = Mathf.Clamp01(t) * (ab + bc);
            return d <= ab ? Vector3.Lerp(a, b, ab > 0f ? d / ab : 1f) : Vector3.Lerp(b, c, bc > 0f ? (d - ab) / bc : 1f);
        }

        // Наклонённая модель над кроватью: чем ближе ступни к кровати, тем выше её поднимаем над одеялом.
        void LiftLean()
        {
            Vector2 f = new(transform.position.x, transform.position.z);
            float dx = Mathf.Max(bedArea.xMin - f.x, 0f, f.x - bedArea.xMax), dz = Mathf.Max(bedArea.yMin - f.y, 0f, f.y - bedArea.yMax);
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            leaning.transform.localPosition = Vector3.up * (leanLift * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.7f, dist))));
        }

        // Пока сидит в укрытии — только подкрадывается; вышел — иногда рвётся вперёд или замирает.
        void NextMood(float p)
        {
            if (mood == Mood.Freeze) creaks.Play(feet, 0.9f);   // замер и снова двинулся
            float r = Random.value;
            if (p < 100 || r < 0.55f) { mood = Mood.Stalk; moodLeft = Random.Range(3f, 6f); }
            else if (r < 0.8f)
            {
                mood = Mood.Rush;
                moodLeft = Random.Range(1.2f, 2f);
                steps.Play(feet, 1f);
                night.Scare(night.Tuning.monsterRushScare);
            }
            else { mood = Mood.Freeze; moodLeft = Random.Range(2f, 4f); }
        }

        void OnDied()
        {
            if (night.Death == DeathCause.NoSleep) return;   // рассвет — его уже нет
            dying = true;
            var mirror = new Vector3(leftSide ? -1f : 1f, 1f, 1f);
            transform.SetPositionAndRotation(Vector3.Scale(deathFeet, mirror), Quaternion.LookRotation(Vector3.Scale(deathFacing, mirror)));
            standing.SetActive(false);
            leaning.SetActive(true);
            LiftLean();
            head.transform.localPosition = HeadLeaning;
            headEmitter.Occlusion = 0f;
            head.Stop();
            head.volume = 1f;
            head.PlayOneShot(stinger, 1f);
        }

        void OnStateChanged(NightState s)
        {
            if (!dying || s == NightState.Dead) return;
            dying = false;
            leaning.SetActive(false);
            head.volume = 0f;
            head.Play();
        }

        // Сонный паралич: глаза открыты, а он здесь — стоит и смотрит. Чем выше пульс, тем он ближе:
        // от изножья через угол кровати к лицу. Дышишь ровно — пульс падает, и он отступает.
        void ParalysisPose()
        {
            if (!inParalysis)
            {
                inParalysis = true;
                leftSide = Random.value < 0.5f;
                paraCloseness = Mathf.InverseLerp(120f, night.Tuning.deathPulse, night.Pulse);
            }
            float target = Mathf.InverseLerp(120f, night.Tuning.deathPulse, night.Pulse);
            paraCloseness = Mathf.MoveTowards(paraCloseness, target, Time.deltaTime * 0.6f);

            Vector3 feetAt, facing;
            if (paraCloseness < 0.5f)
            {
                float k = Mathf.SmoothStep(0f, 1f, paraCloseness / 0.5f);
                feetAt = Vector3.Lerp(paraFootFeet, paraCornerFeet, k);
                facing = Vector3.Slerp(paraFootFacing.normalized, paraCornerFacing.normalized, k);
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (paraCloseness - 0.5f) / 0.5f);
                feetAt = Vector3.Lerp(paraCornerFeet, deathFeet, k);
                facing = Vector3.Slerp(paraCornerFacing.normalized, deathFacing.normalized, k);
            }
            var mirror = new Vector3(leftSide ? -1f : 1f, 1f, 1f);
            // живой: еле заметно покачивается и дышит
            float sway = Mathf.Sin(Time.time * 0.8f) * 3f;
            transform.SetPositionAndRotation(Vector3.Scale(feetAt, mirror) + Vector3.up * (0.012f * Mathf.Sin(Time.time * 1.7f)),
                                             Quaternion.LookRotation(Vector3.Scale(facing, mirror)) * Quaternion.Euler(0f, sway, 0f));
            standing.SetActive(false);
            leaning.SetActive(true);
            LiftLean();
            head.transform.localPosition = HeadLeaning;
            feetEmitter.Occlusion = headEmitter.Occlusion = 0f;
            head.volume = Mathf.Lerp(0.3f, 0.9f, paraCloseness);   // его дыхание над тобой
        }

        // Финал: глаза открыты, а он не исчез — отступил к окну и стоит, чёрный на лунном свете. Закроешь глаза —
        // снова идёт к тебе (Appear берёт путь заново).
        void WatchFromShadow()
        {
            Vector3 look = headPoint - finalShadowFeet;
            look.y = 0f;
            transform.SetPositionAndRotation(finalShadowFeet, Quaternion.LookRotation(look) * Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.5f) * 4f, 0f));
            standing.SetActive(true);
            leaning.SetActive(false);
            fade = 0f;
            feet.volume = 0f;
            head.transform.localPosition = HeadStanding;
            feetEmitter.Occlusion = headEmitter.Occlusion = 0f;
            head.volume = 0.25f;   // слышно, как он дышит там, у окна
        }

        void Update()
        {
            if (dying) return;   // навис над лицом до следующей ночи или выхода в меню
            if (night.State == NightState.Paralysis) { ParalysisPose(); return; }
            if (night.FinalNight && night.State == NightState.EyesOpen) { WatchFromShadow(); return; }
            if (inParalysis)
            {
                inParalysis = false;   // вырвался — он исчез
                leaning.SetActive(false);
            }

            bool present = night.EyesShut;
            float p = night.Pulse;
            if (present)
            {
                moodLeft -= Time.deltaTime;
                if (moodLeft <= 0) NextMood(p);
            }
            bool frozen = present && mood == Mood.Freeze;

            fade = Mathf.MoveTowards(fade, present ? 1 : 0, Time.deltaTime / 0.05f);
            feet.volume = fade;
            bool lean = p >= leanPulse;
            // Под кроватью (прячется или выползает к изножью) модель не показываем: стоящий, он торчал бы из одеяла.
            // (с запасом 0.3 м: на выходе из-под изножья модель ещё задевала бы спинку кровати)
            var nearBed = new Rect(bedArea.x - 0.3f, bedArea.y - 0.3f, bedArea.width + 0.6f, bedArea.height + 0.6f);
            Vector3 at = present ? TargetFor(pathPulse) : transform.position;   // куда он встанет в этом кадре
            bool underTheBed = nearBed.Contains(new Vector2(at.x, at.z));
            bool seen = present && xray && !underTheBed;
            standing.SetActive(seen && !lean);
            leaning.SetActive(seen && lean);
            if (lean) LiftLean();
            head.transform.localPosition = lean ? HeadLeaning : HeadStanding;
            // замер — затаил дыхание
            head.volume = frozen ? 0f : fade * (p < 130 ? 0f : p < 160 ? 0.35f : 0.9f);

            // В шкафу его почти не слышно, под кроватью — глухо; вышел — звук открывается.
            float shelter = (hidden == wardrobe ? 0.85f : 0.6f) * (1f - Mathf.Clamp01(Vector3.Distance(transform.position, hidden) / 0.5f));
            feetEmitter.Occlusion = shelter;
            headEmitter.Occlusion = shelter;
            if (!present || frozen) return;

            // Идёт по пути, а не напрямик: двигаем «пульс пути», точку берём с ломаной — так угол кровати не срезать.
            bool rush = mood == Mood.Rush;
            Vector3 before = transform.position;
            pathPulse = Mathf.MoveTowards(pathPulse, rush ? p + 25f : p, (rush ? 45f : 18f) * Time.deltaTime);
            transform.position = TargetFor(pathPulse);
            Vector3 moved = transform.position - before;
            Vector3 face = moved.sqrMagnitude > 1e-6f ? moved : headPoint - transform.position;
            face.y = 0;
            if (face.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 360f * Time.deltaTime);
            stepDistance += moved.magnitude;
            if (stepDistance > (rush ? 0.4f : 0.55f))
            {
                stepDistance = 0;
                steps.Play(feet, rush ? 1f : 0.8f);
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
