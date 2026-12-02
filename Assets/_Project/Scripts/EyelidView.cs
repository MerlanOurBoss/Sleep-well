using UnityEngine;

namespace SleepWell
{
    /// <summary>
    /// Real eyelids over the frame: state, textures and edge positions; drawn by ScreenEffects (UI Toolkit).
    ///   • the upper lid comes down from the top, the lower rises a little from the bottom; the edges are curved, soft, with lashes;
    ///   • they close in ~0.16 s; a sharp opening takes 0.07 s; a slow one (Shift) — a slit right away that slowly widens
    ///     while the pulse is still rising, then the lids open calmly (~0.5 s);
    ///   • with open eyes you blink now and then; at dangerous drowsiness (a sharp opening means paralysis) the lids droop noticeably;
    ///   • after a sleepless night the lids are heavy all night and you blink more often; a microsleep — the lids slowly sink by themselves;
    ///   • under closed lids — darkness (drawn by ScreenEffects while <see cref="ClosedView"/> > 0).
    /// Blinks and heavy lids are only visual: for the game the eyes are open.
    /// </summary>
    public sealed class EyelidView
    {
        /// <summary>Where the lid edge is in its texture (at the center, share of the height from the bottom).</summary>
        public const float UpperEdge = 0.42f, LowerEdge = 0.6f;
        /// <summary>Lid height relative to the screen.</summary>
        public const float LidHeight = 0.9f;

        readonly Texture2D upper, lower;
        float closure, blinkTimer = 4f, blinkT = -1f, blink, openTime = 0.3f;
        NightState lastState;

        /// <summary>How closed the lids are, including blinks: 0 — open, 1 — shut.</summary>
        public float Closure => Mathf.Max(closure, blink);
        /// <summary>How much full-screen "under the eyelids" darkness to draw: only when the lids are almost shut.</summary>
        public float ClosedView => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, Closure));
        public Texture2D UpperTexture => upper;
        public Texture2D LowerTexture => lower;

        public EyelidView()
        {
            upper = Lid(true);
            lower = Lid(false);
        }

        public void Destroy()
        {
            Object.Destroy(upper);
            Object.Destroy(lower);
        }

        public void Tick(NightController night, float dt)
        {
            var st = night.State;
            if (st != lastState)
            {
                // sharply from closed — the lids fly open; after a slow opening — they finish opening calmly
                // woke from a microsleep — the lids twitch and fly open
                openTime = lastState == NightState.Opening ? 0.9f : lastState == NightState.EyesClosed ? 0.07f
                         : lastState == NightState.Microsleep ? 0.1f : 0.3f;
                if (st == NightState.EyesOpen) blinkTimer = BlinkPause(night);
                lastState = st;
            }

            float target = st switch
            {
                NightState.EyesClosed => 1f,
                NightState.Microsleep => 1f,
                NightState.Opening => Slit(night.StateTime / night.Tuning.smoothOpenDelay),
                NightState.EyesOpen => Droop(night),
                _ => 0f,                                         // paralysis — the eyes are wide open; morning, the end
            };
            // in a microsleep the lids don't close, they sink — slowly, against your will
            float time = target > closure ? (st == NightState.Microsleep ? 0.7f : 0.16f) : st == NightState.Opening ? 0.2f : openTime;
            closure = Mathf.MoveTowards(closure, target, dt / time);

            // Blink: quickly down, a bit slower up.
            if (st == NightState.EyesOpen && closure < 0.6f && blinkT < 0f)
            {
                blinkTimer -= dt;
                if (blinkTimer <= 0f) { blinkT = 0f; blinkTimer = BlinkPause(night); }
            }
            if (blinkT >= 0f)
            {
                blinkT += dt / 0.28f;
                blink = blinkT < 0.4f ? Mathf.SmoothStep(0f, 1f, blinkT / 0.4f) : 1f - Mathf.SmoothStep(0f, 1f, (blinkT - 0.4f) / 0.6f);
                if (blinkT >= 1f || st != NightState.EyesOpen) { blinkT = -1f; blink = 0f; }
            }
        }

        // Slow opening (p — share of smoothOpenDelay): the lids part into a slit at once (there's a gap from 0.77),
        // then slowly, with a slight tremble, open a little — peeking. After that EyesOpen opens them fully.
        static float Slit(float p)
        {
            p = Mathf.Clamp01(p);
            float part = 1f - Mathf.Pow(1f - Mathf.Clamp01(p / 0.2f), 2f);            // 1 → 0.74 over the first fifth
            float widen = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, p));   // 0.74 → 0.62
            float tremble = 0.018f * Mathf.Sin(Time.time * 13f) * Mathf.Sin(Time.time * 3.1f);
            return Mathf.Lerp(1f, 0.74f, part) - 0.12f * widen + tremble * part;
        }

        // After a sleepless night you blink twice as often.
        static float BlinkPause(NightController night) =>
            Random.Range(2.5f, 6.5f) * (night.SleepDeprived ? 0.5f : 1f);

        // Eyes open but drowsiness is high — the lids are heavy, sliding down and lifting again. It's a warning:
        // 15 % before dangerous drowsiness the lashes creep into the frame; at dangerous drowsiness (a sharp opening means paralysis) the lids cover
        // up to a third of the screen. Values are closure: at 0.42 the lid edge is at the top of the frame, 0.62 — a third of the screen.
        // After a sleepless night the lids are heavy all night, but lighter than before paralysis — they can't be confused.
        static float Droop(NightController night)
        {
            float d = night.Drowsiness, danger = night.Tuning.dangerDrowsiness;
            float sway = Mathf.Sin(Time.time * 0.9f);
            float droop = d >= danger
                ? Mathf.Lerp(0.5f, 0.6f, Mathf.InverseLerp(danger, 100f, d)) + 0.03f * sway
                : 0.4f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(danger - 15f, danger, d));
            if (night.SleepDeprived) droop = Mathf.Max(droop, 0.43f + 0.03f * Mathf.Sin(Time.time * 0.6f));
            return droop;
        }

        /// <summary>
        /// Where the center of each lid edge is on a screen of height h (counted from the top down). Open lids with lashes are entirely
        /// off-frame, shut ones overlap each other.
        /// </summary>
        public void Edges(float h, out float upperY, out float lowerY)
        {
            float c = Closure;
            c = c * c * (3f - 2f * c);
            upperY = Mathf.Lerp(-0.42f * h, 0.7f * h, c);
            lowerY = Mathf.Lerp(1.25f * h, 0.42f * h, c);
        }

        // Eyelid: opaque toward its screen edge, a soft curved edge, lashes. Low resolution + bilinear
        // filtering give the "blur right at the eye".
        static Texture2D Lid(bool isUpper)
        {
            const int W = 192, H = 96;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            float lashLen = isUpper ? 0.16f : 0.07f, soft = 0.06f;
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f) * 2f - 1f;
                // the eye shape is almond: the gap is widest in the middle, the lids meet at the temples
                float edge = isUpper ? UpperEdge - 0.24f * u * u : LowerEdge + 0.12f * u * u;
                for (int y = 0; y < H; y++)
                {
                    float v = y / (H - 1f);
                    float a = isUpper ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft, edge + soft * 0.6f, v))
                                      : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft * 0.6f, edge + soft, v));
                    // lashes: thin strands beyond the edge, spreading toward the temples
                    float out_ = isUpper ? edge - v : v - edge;       // how far outward from the edge
                    if (out_ > 0f && out_ < lashLen)
                    {
                        float xs = x - out_ * u * 60f;
                        float phase = Mathf.Repeat(xs * (isUpper ? 0.36f : 0.22f) + Mathf.Sin(xs * 1.7f) * 0.25f, 1f);
                        float strand = phase < 0.22f ? 1f - phase / 0.22f : 0f;
                        a = Mathf.Max(a, strand * (1f - out_ / lashLen) * 0.9f);
                    }
                    px[y * W + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}
