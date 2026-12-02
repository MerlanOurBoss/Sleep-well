using UnityEngine;

namespace SleepWell
{
    // Digital clock display: "H:MM" in seven-segment digits, the colon blinks.
    // Segments are quads with Retro PS1 materials: lit and unlit (the unlit ones are faintly visible, as on a real display).
    // The object sits on the display: local X points right for the viewer, −Z toward them.
    public class DigitalClock : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] Material on, off;
        [Tooltip("Digit height, m")]
        [SerializeField] float digitHeight = 0.05f;

        // Segments a b c d e f g for digits 0–9 (bits 0..6).
        static readonly byte[] Digits = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

        MeshRenderer[,] segments;
        MeshRenderer[] colon;
        int shown = -1;
        bool colonShown;
        const int AllOn = -2, AllOff = -3;   // "88:88" and a blank display instead of minutes
        float glitchWait = 4f, glitchLeft;
        int glitchMode, glitchShift;
        Mesh quad;

        void Awake()
        {
            quad = BuildQuad();
            float h = digitHeight, w = h * 0.55f, th = h * 0.12f, step = w * 1.45f;
            float[] xs = { -1.5f * step - 0.15f * w, -0.5f * step - 0.15f * w, 0.5f * step + 0.15f * w, 1.5f * step + 0.15f * w };
            segments = new MeshRenderer[4, 7];
            for (int d = 0; d < 4; d++)
            {
                float x = xs[d];
                // a, b, c, d, e, f, g
                var rects = new[]
                {
                    new Vector4(x, h / 2, w - th, th), new Vector4(x + w / 2, h / 4, th, h / 2 - th),
                    new Vector4(x + w / 2, -h / 4, th, h / 2 - th), new Vector4(x, -h / 2, w - th, th),
                    new Vector4(x - w / 2, -h / 4, th, h / 2 - th), new Vector4(x - w / 2, h / 4, th, h / 2 - th),
                    new Vector4(x, 0, w - th, th),
                };
                for (int s = 0; s < 7; s++) segments[d, s] = Segment(rects[s]);
            }
            colon = new[] { Segment(new Vector4(0, h / 5, th, th)), Segment(new Vector4(0, -h / 5, th, th)) };
        }

        void OnDestroy() => Destroy(quad);

        MeshRenderer Segment(Vector4 r)
        {
            var go = new GameObject("Segment");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(r.x, r.y, 0);
            go.transform.localScale = new Vector3(r.z, r.w, 1);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = off;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mr;
        }

        // A 1×1 quad facing −Z, with white vertex colors: Retro PS1 multiplies by them.
        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "ClockSegment" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return m;
        }

        // After a sleepless night the clock lies: a different time, then "88:88", then blinking. You can't trust your eyes anymore.
        void Update()
        {
            int minutes = Mathf.FloorToInt(night.ClockHours * 60f) % (24 * 60);
            bool blink = Mathf.Repeat(Time.time, 1f) < 0.5f;

            bool awake = night.State != NightState.Idle && night.State != NightState.Morning && night.State != NightState.Dead;
            if (!night.SleepDeprived || !awake) { glitchLeft = 0f; glitchWait = 4f; }
            else if (glitchLeft > 0f) glitchLeft -= Time.deltaTime;
            else if ((glitchWait -= Time.deltaTime) <= 0f)
            {
                var every = night.Tuning.clockGlitchEvery;
                glitchWait = Random.Range(every.x, every.y);
                glitchLeft = Random.Range(1.2f, 3f);
                glitchMode = Random.Range(0, 3);
                glitchShift = Random.Range(25, 200) * (Random.value < 0.5f ? -1 : 1);
            }
            if (glitchLeft > 0f)
            {
                switch (glitchMode)
                {
                    case 0: minutes = ((minutes + glitchShift) % 1440 + 1440) % 1440; break;   // a different time
                    case 1: minutes = AllOn; blink = true; break;                               // «88:88»
                    default:                                                                    // go dark and blink
                        if (Mathf.Repeat(Time.time, 0.23f) < 0.12f) { minutes = AllOff; blink = false; }
                        break;
                }
            }

            if (minutes != shown)
            {
                shown = minutes;
                if (minutes == AllOn || minutes == AllOff)
                    for (int d = 0; d < 4; d++) SetDigit(d, minutes == AllOn ? 8 : -1);
                else
                {
                    int hh = minutes / 60, mm = minutes % 60;
                    SetDigit(0, hh >= 10 ? hh / 10 : -1);          // no leading zero: " 3:47"
                    SetDigit(1, hh % 10);
                    SetDigit(2, mm / 10);
                    SetDigit(3, mm % 10);
                }
            }
            if (blink != colonShown)
            {
                colonShown = blink;
                foreach (var c in colon) c.sharedMaterial = blink ? on : off;
            }
        }

        void SetDigit(int d, int value)
        {
            byte bits = value < 0 ? (byte)0 : Digits[value];
            for (int s = 0; s < 7; s++) segments[d, s].sharedMaterial = (bits >> s & 1) != 0 ? on : off;
        }
    }
}
