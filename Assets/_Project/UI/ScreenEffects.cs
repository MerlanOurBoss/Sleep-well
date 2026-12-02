using UnityEngine;
using UnityEngine.UIElements;

namespace SleepWell
{
    /// <summary>
    /// Screen effects — the bottom interface layer, under the HUD and menus: eyelids (<see cref="EyelidView"/>), the darkness
    /// under them with phosphenes and the warm sleep glow, the pulse vignette, the blue and grain of paralysis.
    /// Static styling is in GameUI.uss (fx-* classes); here only what changes every frame
    /// (lid positions, opacity, tint), and textures generated in code.
    /// </summary>
    public sealed class ScreenEffects
    {
        readonly EyelidView lids = new();
        readonly Texture2D vignetteTex, blobTex, glowTex;
        readonly VisualElement closedDark, sleepGlow, lidUpper, lidUpperFill, lidLower, lidLowerFill, vignette, paralysisTint, paralysisDark;
        readonly VisualElement[] blobs = new VisualElement[7];
        readonly Vector2[] blobPos = new Vector2[7], blobVel = new Vector2[7];
        float beatFlash;

        public ScreenEffects(VisualElement layer)
        {
            vignetteTex = Radial(128, r => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 1.05f, r)));
            blobTex = Radial(64, r => Mathf.Pow(Mathf.Clamp01(1 - r), 2));

            // The lids are under the darkness and always opaque: while the darkness fades in or out they're already shut
            // and cover the whole frame. If you crossfaded one into the other, halfway both would be translucent and the room would flicker.
            lidUpperFill = Add(layer, "fx-lid-fill fx-lid-fill--top");
            lidUpper = Add(layer, "fx-lid", lids.UpperTexture);
            lidLowerFill = Add(layer, "fx-lid-fill fx-lid-fill--bottom");
            lidLower = Add(layer, "fx-lid", lids.LowerTexture);
            closedDark = Add(layer, "fx-full");
            for (int i = 0; i < blobs.Length; i++)
            {
                blobs[i] = Add(layer, "fx-blob", blobTex);
                blobPos[i] = new Vector2(Random.value, Random.value);
                blobVel[i] = Random.insideUnitCircle * 0.03f;
            }
            // Steeper falloff than the phosphenes, plus noise in the tail: on near-black a faint edge would otherwise quantize into a sharp ring.
            glowTex = Radial(128, r => Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(1 - r), 3.5f) + (Random.value - 0.5f) * 0.04f * Mathf.Clamp01(1 - r)));
            sleepGlow = Add(layer, "fx-blob", glowTex);
            vignette = Add(layer, "fx-full fx-image", vignetteTex);
            paralysisTint = Add(layer, "fx-full fx-paralysis-tint");
            paralysisDark = Add(layer, "fx-full fx-image", vignetteTex);
        }

        static VisualElement Add(VisualElement parent, string classes, Texture2D image = null)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) e.AddToClassList(c);
            if (image != null) e.style.backgroundImage = new StyleBackground(image);   // the texture is made in code — USS can't reference it
            parent.Add(e);
            return e;
        }

        public void OnBeat() => beatFlash = 1f;

        public void Destroy()
        {
            lids.Destroy();
            Object.Destroy(vignetteTex);
            Object.Destroy(blobTex);
            Object.Destroy(glowTex);
        }

        /// <param name="w">layer width in panel units</param>
        /// <param name="h">layer height</param>
        public void Tick(NightController night, bool xray, float dawn, float dt, float w, float h)
        {
            lids.Tick(night, dt);
            beatFlash = Mathf.MoveTowards(beatFlash, 0f, dt * 4f);
            float s = h / 1080f, xr = xray ? 0.6f : 1f;            // with x-ray (X) the lids are translucent — the monster is visible

            // Under shut eyelids: darkness and phosphenes; toward dawn the light through the skin tints it red.
            float closed = lids.ClosedView;
            var dark = Color.Lerp(new Color(0.025f, 0f, 0.045f), new Color(0.2f, 0.04f, 0.035f), dawn * 0.7f);
            dark.a = closed * xr;
            closedDark.style.backgroundColor = dark;
            bool dreaming = night.Drowsiness >= night.Tuning.dangerDrowsiness;
            for (int i = 0; i < blobs.Length; i++)
            {
                blobPos[i] += blobVel[i] * dt;
                if (blobPos[i].x < 0 || blobPos[i].x > 1) blobVel[i].x *= -1;
                if (blobPos[i].y < 0 || blobPos[i].y > 1) blobVel[i].y *= -1;
                float size = (dreaming ? 520f : 360f) * s * (0.6f + 0.08f * i);
                var c = dreaming
                    ? Color.Lerp(new Color(0.7f, 0.3f, 0.2f), new Color(0.5f, 0.2f, 0.5f), i / 7f)
                    : Color.Lerp(new Color(0.25f, 0.1f, 0.45f), new Color(0.1f, 0.35f, 0.3f), i / 7f);
                c.a = closed * (dreaming ? 0.22f : 0.12f) * (0.6f + 0.4f * Mathf.Sin(Time.time * 0.7f + i));
                var b = blobs[i].style;
                b.left = blobPos[i].x * w - size / 2f;
                b.top = blobPos[i].y * h - size / 2f;
                b.width = size;
                b.height = size;
                b.unityBackgroundImageTintColor = c;
            }

            // How much you slept shows under the eyelids: a warm spot in the center grows with sleep and breathes. Almost nothing — no sleep,
            // it fills half the screen — you're about to fall asleep. No bars needed for this.
            float slept = night.Sleep / 100f;
            float glowSize = Mathf.Lerp(0.3f, 1.3f, slept) * h;
            var glow = sleepGlow.style;
            glow.left = w / 2f - glowSize / 2f;
            glow.top = h / 2f - glowSize / 2f;
            glow.width = glowSize;
            glow.height = glowSize;
            float breathe = 0.85f + 0.15f * Mathf.Sin(Time.time * 1.3f);
            glow.unityBackgroundImageTintColor = new Color(1f, 0.72f, 0.42f, closed * xr * Mathf.Lerp(0.02f, 0.3f, slept) * breathe);

            // Eyelids: close from top and bottom; once shut, they go under the darkness with phosphenes.
            var lidColor = Color.Lerp(new Color(0.02f, 0.008f, 0.015f), new Color(0.14f, 0.035f, 0.03f), dawn * 0.6f);
            lidColor.a = xr;
            lids.Edges(h, out float upperY, out float lowerY);
            float lidH = EyelidView.LidHeight * h;
            float upTop = upperY - lidH * (1f - EyelidView.UpperEdge);
            float loTop = lowerY - lidH * (1f - EyelidView.LowerEdge);
            bool any = lids.Closure > 0.001f;
            SetLid(lidUpper, upTop, lidH, lidColor, any);
            SetLid(lidLower, loTop, lidH, lidColor, any);
            SetFill(lidUpperFill, 0f, Mathf.Max(0f, upTop + 1f), lidColor, any);
            SetFill(lidLowerFill, loTop + lidH - 1f, Mathf.Max(0f, h - (loTop + lidH - 1f)), lidColor, any);

            // Pulse — a vignette that twitches with the heartbeat.
            float fear = Mathf.InverseLerp(night.Tuning.restPulse, night.Tuning.deathPulse, night.Pulse);
            vignette.style.unityBackgroundImageTintColor = new Color(0.08f, 0f, 0f, Mathf.Clamp01(fear * 0.9f + beatFlash * fear * 0.35f));

            // Paralysis: the room froze in blue light, the view narrows. No white grain on top — it washes black into grey,
            // and he, standing over you, drowns in noise; the noise comes from the VHS pass in the frame itself.
            bool para = night.State == NightState.Paralysis;
            var display = para ? DisplayStyle.Flex : DisplayStyle.None;
            paralysisTint.style.display = display;
            paralysisDark.style.display = display;
            if (para) paralysisDark.style.unityBackgroundImageTintColor = Color.black;
        }

        static void SetLid(VisualElement e, float top, float height, Color tint, bool visible)
        {
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            e.style.top = top;
            e.style.height = height;
            e.style.unityBackgroundImageTintColor = tint;
        }

        static void SetFill(VisualElement e, float top, float height, Color color, bool visible)
        {
            bool show = visible && height > 0f;
            e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            e.style.top = top;
            e.style.height = height;
            e.style.backgroundColor = color;
        }

        static Texture2D Radial(int size, System.Func<float, float> alpha)
        {
            var t = new Texture2D(size, size) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    float r = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude / (size / 2f);
                    t.SetPixel(x, y, new Color(1, 1, 1, alpha(r)));
                }
            t.Apply();
            return t;
        }
    }
}
