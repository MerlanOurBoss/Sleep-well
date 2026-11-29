using UnityEngine;

namespace SleepWell
{
    /// <summary>
    /// Настоящие веки поверх кадра: состояние, текстуры и положение краёв; рисует ScreenEffects (UI Toolkit).
    ///   • верхнее опускается сверху, нижнее чуть поднимается снизу; края изогнуты, мягкие, с ресницами;
    ///   • закрываются за ~0.16 с; резко открыть — 0.07 с; плавно (Shift) — сразу щёлочка, она медленно растёт,
    ///     пока ещё растёт пульс, потом веки спокойно раскрываются (~0.5 с);
    ///   • с открытыми глазами иногда моргаешь; при опасной дрёме (резко открыть — паралич) веки заметно опускаются;
    ///   • после бессонной ночи веки тяжёлые всю ночь, моргаешь чаще; микросон — веки медленно оседают сами;
    ///   • под закрытыми веками — темнота (её рисует ScreenEffects, пока <see cref="ClosedView"/> > 0).
    /// Моргания и тяжёлые веки — только картинка: для игры глаза открыты.
    /// </summary>
    public sealed class EyelidView
    {
        /// <summary>Где край века в своей текстуре (по центру, доля высоты снизу).</summary>
        public const float UpperEdge = 0.42f, LowerEdge = 0.6f;
        /// <summary>Высота века относительно экрана.</summary>
        public const float LidHeight = 0.9f;

        readonly Texture2D upper, lower;
        float closure, blinkTimer = 4f, blinkT = -1f, blink, openTime = 0.3f;
        NightState lastState;

        /// <summary>Насколько закрыты веки, с морганием: 0 — открыты, 1 — сомкнуты.</summary>
        public float Closure => Mathf.Max(closure, blink);
        /// <summary>Сколько темноты «под веками» рисовать во весь экран: только когда веки почти сомкнулись.</summary>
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
                // резко из закрытых — веки распахиваются; после плавного открытия — дораскрываются спокойно
                // очнулся от микросна — веки вздрагивают и распахиваются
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
                _ => 0f,                                         // паралич — глаза распахнуты; утро, конец
            };
            // в микросон веки не смыкаются, а оседают — медленно, против воли
            float time = target > closure ? (st == NightState.Microsleep ? 0.7f : 0.16f) : st == NightState.Opening ? 0.2f : openTime;
            closure = Mathf.MoveTowards(closure, target, dt / time);

            // Моргание: быстро вниз, чуть медленнее вверх.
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

        // Плавное открытие (p — доля smoothOpenDelay): веки сразу размыкаются в щёлочку (с 0.77 есть просвет),
        // а потом медленно, с мелкой дрожью приоткрываются — подглядываешь. Дальше их раскрывает EyesOpen.
        static float Slit(float p)
        {
            p = Mathf.Clamp01(p);
            float part = 1f - Mathf.Pow(1f - Mathf.Clamp01(p / 0.2f), 2f);            // 1 → 0.74 за первую пятую
            float widen = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, p));   // 0.74 → 0.62
            float tremble = 0.018f * Mathf.Sin(Time.time * 13f) * Mathf.Sin(Time.time * 3.1f);
            return Mathf.Lerp(1f, 0.74f, part) - 0.12f * widen + tremble * part;
        }

        // После бессонной ночи моргаешь вдвое чаще.
        static float BlinkPause(NightController night) =>
            Random.Range(2.5f, 6.5f) * (night.SleepDeprived ? 0.5f : 1f);

        // Глаза открыты, а дрёма высокая — веки тяжёлые, то сползают, то поднимаются. Это предупреждение:
        // за 15 % до опасной дрёмы в кадр заползают ресницы, с опасной (резко открыть — паралич) веки закрывают
        // до трети экрана. Значения — закрытость: с 0.42 край века у верха кадра, 0.62 — треть экрана.
        // После бессонной ночи веки тяжёлые всю ночь, но легче, чем перед параличом, — их не спутать.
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
        /// Где центр края каждого века на экране высотой h (отсчёт сверху вниз). Открытые веки с ресницами целиком
        /// за кадром, сомкнутые заходят друг за друга.
        /// </summary>
        public void Edges(float h, out float upperY, out float lowerY)
        {
            float c = Closure;
            c = c * c * (3f - 2f * c);
            upperY = Mathf.Lerp(-0.42f * h, 0.7f * h, c);
            lowerY = Mathf.Lerp(1.25f * h, 0.42f * h, c);
        }

        // Веко: непрозрачное к своему краю экрана, мягкий изогнутый край, ресницы. Низкое разрешение + билинейная
        // фильтрация дают «размытость у самого глаза».
        static Texture2D Lid(bool isUpper)
        {
            const int W = 192, H = 96;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            float lashLen = isUpper ? 0.16f : 0.07f, soft = 0.06f;
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f) * 2f - 1f;
                // форма глаза — миндалина: просвет выше всего посередине, у висков веки сходятся
                float edge = isUpper ? UpperEdge - 0.24f * u * u : LowerEdge + 0.12f * u * u;
                for (int y = 0; y < H; y++)
                {
                    float v = y / (H - 1f);
                    float a = isUpper ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft, edge + soft * 0.6f, v))
                                      : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft * 0.6f, edge + soft, v));
                    // ресницы: тонкие пряди за краем, расходятся к вискам
                    float out_ = isUpper ? edge - v : v - edge;       // как далеко от края наружу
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
