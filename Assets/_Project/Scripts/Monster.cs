using UnityEngine;

namespace SleepWell
{
    // The monster — you hear him while your eyes are closed: the higher the pulse, the closer he is to the bed.
    // Open your eyes — the sounds cut off within 50 ms. Points are where his feet stand; right at your face he leans
    // over the bed (the CreatureLean model).
    // He has a will of his own, so the sound doesn't turn into a pulse meter:
    //   • approaches from the right, then from the left side of the bed;
    //   • sometimes lunges forward — quick footsteps, and the heart skips (SleepTuning.monsterRushScare);
    //   • sometimes freezes and holds his breath — silence, then a creak: he's moving again.
    // Sleep paralysis — you see him: he stands at the foot of the bed and comes to your face as the pulse rises, backs off when you breathe evenly.
    // Death (heart, paralysis) — the eyelids fly open, and he looms over your face, screaming.
    // He doesn't walk into the bed: the way to the other side goes around the foot, and when he leans over the bed he stays
    // above the blanket (the model is lifted the higher, the closer the feet are to the bed).
    public class Monster : MonoBehaviour
    {
        [SerializeField] NightController night;
        [Tooltip("Models from Blender: standing / leaning over the bed")]
        [SerializeField] GameObject standing, leaning;
        [SerializeField] Vector3 wardrobe, underBed, roomMid, bedSide, bedFoot, overFace;
        [Tooltip("The same points on the left side of the bed")]
        [SerializeField] Vector3 bedSideLeft = new(-1.0f, 0, -0.9f), overFaceLeft = new(-0.95f, 0, -1.2f);
        [Tooltip("Death: where he stands (right side; mirrored on the left) and where he leans — from the pillow " +
                 "a tall silhouette reaches for your face")]
        [SerializeField] Vector3 deathFeet = new(0.75f, 0, -0.6f), deathFacing = new(-0.9f, 0, -0.45f);
        [Tooltip("Paralysis: he is visible. Starts at the foot of the bed; as the pulse rises he walks around the bed (corner) and leans to the face " +
                 "(the death pose). Right side; mirrored on the left")]
        [SerializeField] Vector3 paraFootFeet = new(0.3f, 0, 0.9f), paraFootFacing = new(0, 0, -1f);
        [SerializeField] Vector3 paraCornerFeet = new(0.9f, 0, 0.2f), paraCornerFacing = new(-0.85f, 0, -0.55f);
        [Tooltip("The bed from above: x, z (as in Bed.fbx) — he doesn't walk through it")]
        [SerializeField] Rect bedArea = new(-0.52f, -1.97f, 1.04f, 2.23f);
        [Tooltip("Leaning right over the bed, he rises by this much so his arms and torso don't sink into the blanket")]
        [SerializeField] float leanLift = 0.25f;
        [Tooltip("Final night: open your eyes — he doesn't leave, he stands here, against the window, watching")]
        [SerializeField] Vector3 finalShadowFeet = new(0.5f, 0, 1.95f);   // at the right edge of the window: further left the moved chair with the coat hides him
        [Tooltip("Where he looks when standing still — the player's head on the pillow")]
        [SerializeField] Vector3 headPoint = new(0, 0, -1.5f);
        [Tooltip("From which pulse he leans to the face")]
        [SerializeField] float leanPulse = 165f;
        [Tooltip("Show the monster through the eyelids (X key) — for playtesting")]
        [SerializeField] bool xray;

        public bool Xray { get => xray; set => xray = value; }

        enum Mood { Stalk, Rush, Freeze }

        // Two sources: at the feet (steps, creaks, scratching) and at the head (breathing, whispers). The head of the standing one is
        // at 1.95 m, of the leaning one — above the player's face (as in the CreatureLean model).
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
            // Each closure he comes out of the wardrobe or from under the bed and heads to the right or the left side.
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

        // The corner at the foot on his side — he walks around the bed through it.
        Vector3 FootCorner => new((leftSide ? bedArea.xMin : bedArea.xMax) + (leftSide ? -0.4f : 0.4f), 0f, bedArea.yMax + 0.4f);
        // From under the bed he crawls out past the foot.
        Vector3 UnderBedExit => new(0f, 0f, bedArea.yMax + 0.4f);

        // Where he is at this pulse: the path is a polyline around the bed, segments by pulse.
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

        // A point on the a–b–c polyline at share t of its length.
        static Vector3 PathLerp(float t, Vector3 a, Vector3 b, Vector3 c)
        {
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), d = Mathf.Clamp01(t) * (ab + bc);
            return d <= ab ? Vector3.Lerp(a, b, ab > 0f ? d / ab : 1f) : Vector3.Lerp(b, c, bc > 0f ? (d - ab) / bc : 1f);
        }

        // The leaning model over the bed: the closer the feet are to the bed, the higher it is lifted above the blanket.
        void LiftLean()
        {
            Vector2 f = new(transform.position.x, transform.position.z);
            float dx = Mathf.Max(bedArea.xMin - f.x, 0f, f.x - bedArea.xMax), dz = Mathf.Max(bedArea.yMin - f.y, 0f, f.y - bedArea.yMax);
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            leaning.transform.localPosition = Vector3.up * (leanLift * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.7f, dist))));
        }

        // While hiding he only creeps; once out he sometimes lunges or freezes.
        void NextMood(float p)
        {
            if (mood == Mood.Freeze) creaks.Play(feet, 0.9f);   // froze and moved again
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
            if (night.Death == DeathCause.NoSleep) return;   // dawn — he's gone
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

        // Sleep paralysis: the eyes are open, and he's here — standing and watching. The higher the pulse, the closer he is:
        // from the foot through the corner of the bed to the face. Breathe evenly — the pulse falls and he backs off.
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
            // alive: sways and breathes barely noticeably
            float sway = Mathf.Sin(Time.time * 0.8f) * 3f;
            transform.SetPositionAndRotation(Vector3.Scale(feetAt, mirror) + Vector3.up * (0.012f * Mathf.Sin(Time.time * 1.7f)),
                                             Quaternion.LookRotation(Vector3.Scale(facing, mirror)) * Quaternion.Euler(0f, sway, 0f));
            standing.SetActive(false);
            leaning.SetActive(true);
            LiftLean();
            head.transform.localPosition = HeadLeaning;
            feetEmitter.Occlusion = headEmitter.Occlusion = 0f;
            head.volume = Mathf.Lerp(0.3f, 0.9f, paraCloseness);   // his breathing above you
        }

        // Finale: the eyes are open, and he hasn't vanished — he stepped back to the window and stands black against the moonlight. Close your eyes —
        // and he comes for you again (Appear picks the path anew).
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
            head.volume = 0.25f;   // you can hear him breathing there, by the window
        }

        void Update()
        {
            if (dying) return;   // looms over the face until the next night or quitting to the menu
            if (night.State == NightState.Paralysis) { ParalysisPose(); return; }
            if (night.FinalNight && night.State == NightState.EyesOpen) { WatchFromShadow(); return; }
            if (inParalysis)
            {
                inParalysis = false;   // broke free — he's gone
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
            // Under the bed (hiding or crawling out to the foot) the model isn't shown: standing, he would stick out of the blanket.
            // (with a 0.3 m margin: coming out past the foot the model would still clip the footboard)
            var nearBed = new Rect(bedArea.x - 0.3f, bedArea.y - 0.3f, bedArea.width + 0.6f, bedArea.height + 0.6f);
            Vector3 at = present ? TargetFor(pathPulse) : transform.position;   // where he will stand this frame
            bool underTheBed = nearBed.Contains(new Vector2(at.x, at.z));
            bool seen = present && xray && !underTheBed;
            standing.SetActive(seen && !lean);
            leaning.SetActive(seen && lean);
            if (lean) LiftLean();
            head.transform.localPosition = lean ? HeadLeaning : HeadStanding;
            // froze — holding his breath
            head.volume = frozen ? 0f : fade * (p < 130 ? 0f : p < 160 ? 0.35f : 0.9f);

            // In the wardrobe he's barely audible, under the bed — muffled; once out, the sound opens up.
            float shelter = (hidden == wardrobe ? 0.85f : 0.6f) * (1f - Mathf.Clamp01(Vector3.Distance(transform.position, hidden) / 0.5f));
            feetEmitter.Occlusion = shelter;
            headEmitter.Occlusion = shelter;
            if (!present || frozen) return;

            // Walks along the path, not straight: we move the "path pulse" and take the point from the polyline — so the bed corner isn't cut.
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
            if (atEdge && !wasAtEdge) creaks.Play(feet, 1f); // sat on the edge — the springs creak
            wasAtEdge = atEdge;

            if (p >= 160)
            {
                whisperTimer -= Time.deltaTime;
                if (whisperTimer <= 0)
                {
                    whisperTimer = Random.Range(2f, 3.5f);
                    whispers.Play(head, 0.6f);   // the whisper comes from the head, at your face
                }
            }
        }
    }
}
