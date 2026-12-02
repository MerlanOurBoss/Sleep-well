using UnityEngine;

namespace SleepWell
{
    // A car passes along the street below the window. Like in a real room at night:
    //   • its headlights shine up through the glass, and the window patch with the mullion cross crawls across the ceiling
    //     and down the wall — against the car's motion (Retro PS1, the _RetroCar* parameters; the panes come from WindowLight);
    //   • headlights point forward: the patch is brightest while the car is approaching and fades once it has passed;
    //   • the facade across the street lights up near the car in the window view (Window View, _RetroCarGlow);
    //   • the engine and the tires are heard through the glass, moving from one side to the other, with a Doppler drop.
    // Every 12–25 s; sometimes a second car right behind, sometimes one crawling slowly. Toward dawn the headlights fade.
    // The object itself is the sound source: it moves with the car.
    public class CarLights : MonoBehaviour
    {
        [SerializeField] DawnLight dawn;
        [Tooltip("The street below the window: depth (z) and headlight height (y, below the floor of our room), m")]
        [SerializeField] float streetZ = 11f, headlightY = -3.2f;
        [Tooltip("The car drives along x from one end of this stretch to the other, m")]
        [SerializeField] float halfLength = 18f;
        [Tooltip("Headlight color and brightness of the patch on the ceiling at the peak")]
        [SerializeField, ColorUsage(false, true)] Color color = new(0.4f, 0.35f, 0.25f);
        [Tooltip("Seconds between cars (from–to)")]
        [SerializeField] Vector2 every = new(12f, 25f);
        [Tooltip("Chance that another car follows right behind")]
        [SerializeField, Range(0f, 1f)] float pairChance = 0.25f;
        [Tooltip("Chance that a car crawls slowly")]
        [SerializeField, Range(0f, 1f)] float slowChance = 0.12f;

        static readonly int PosId = Shader.PropertyToID("_RetroCarPos");
        static readonly int ColorId = Shader.PropertyToID("_RetroCarColor");
        static readonly int GlowId = Shader.PropertyToID("_RetroCarGlow");

        AudioSource engine;
        float wait, x, dir, speed, pitch;
        bool driving, followNext;

        void Awake()
        {
            if (TryGetComponent<Light>(out var old)) old.enabled = false;   // the old version was a point light under the ceiling
            engine = SoundEmitter.Create(transform, "Audio_Car", Vector3.zero, Bus.Room, spatial: true, minDistance: 4f);
            engine.clip = ProceduralAudio.CarEngine();
            engine.loop = true;
            engine.volume = 0f;
            engine.GetComponent<SoundEmitter>().Occlusion = 0.4f;   // heard through the glass: quieter and duller
            wait = Random.Range(4f, 10f);
            Hide();
        }

        void OnDisable()
        {
            Hide();
            if (engine != null) engine.Stop();
        }

        static void Hide()
        {
            Shader.SetGlobalVector(PosId, Vector4.zero);
            Shader.SetGlobalColor(ColorId, Color.black);
            Shader.SetGlobalVector(GlowId, Vector4.zero);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!driving)
            {
                if ((wait -= dt) > 0f) return;
                Drive();
            }

            x += dir * speed * dt;
            if (Mathf.Abs(x) > halfLength)
            {
                driving = false;
                engine.Stop();
                Hide();
                followNext = !followNext && Random.value < pairChance;   // never a third one in a row
                wait = followNext ? Random.Range(1.2f, 2.5f) : Random.Range(every.x, every.y);
                return;
            }

            var pos = new Vector3(x, headlightY, streetZ);
            transform.position = pos;

            // Headlights point along the motion: the window gets the most light a few meters before the car is opposite it,
            // and none once it has passed.
            float ahead = -x * dir;                                        // > 0 while the car is still approaching
            float beam = Mathf.Exp(-Mathf.Pow((ahead - 5f) / 6f, 2f));
            float night = dawn != null ? 1f - dawn.Dawn : 1f;
            float edge = Mathf.Clamp01((halfLength - Mathf.Abs(x)) / 4f);   // fade in and out at the ends of the street

            Shader.SetGlobalVector(PosId, new Vector4(pos.x, pos.y, pos.z, 1f));
            Shader.SetGlobalColor(ColorId, color * (beam * night * edge));
            // where the car is in the window view: from the pillow the street is seen through the glass at about a third of its width
            float u = (0.31f * x + 0.4f) / 1.2f;
            Shader.SetGlobalVector(GlowId, new Vector4(u, Mathf.Max(beam, 0.35f) * night * edge, 0f, 0f));

            // Sound: louder when opposite the window, the pitch drops after passing (Doppler).
            float near = Mathf.Exp(-x * x / 80f);
            engine.volume = Mathf.Lerp(0.3f, 1f, near) * edge;
            engine.pitch = pitch * (1f + 0.07f * Mathf.Clamp(ahead / 5f, -1f, 1f));
        }

        void Drive()
        {
            driving = true;
            if (!followNext) dir = Random.value < 0.5f ? 1f : -1f;   // the one behind goes the same way
            bool slow = Random.value < slowChance;
            speed = slow ? Random.Range(2f, 3f) : Random.Range(6f, 10f);
            pitch = (slow ? 0.75f : 1f) * Random.Range(0.85f, 1.15f);
            x = -dir * halfLength;
            engine.pitch = pitch;
            engine.volume = 0f;
            engine.time = Random.Range(0f, engine.clip.length);   // each car starts at a different point of the loop
            engine.Play();
        }
    }
}
