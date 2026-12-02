using UnityEngine;

namespace SleepWell
{
    /// <summary>
    /// Our own binaural synthesis (no plugins). Independent of Unity's audio engine: the same code runs
    /// in OnAudioFilterRead (SoundEmitter) and offline (AudioLab writes a test WAV with it).
    ///   • interaural delay (ITD, Woodworth's formula: up to 0.66 ms) — the main left/right cue;
    ///   • head shadow: the far ear is quieter and duller (ILD), right at the face the difference is sharper — "breathing over your ear";
    ///   • behind — darker (the pinna blocks the highs);
    ///   • the pinna notch at 5.5–10 kHz rises with the source — the above/below cue;
    ///   • distance attenuation, air absorption, occlusion (wardrobe, bed);
    ///   • early reflections of a small room, more noticeable the farther the source;
    ///   • bus: volume and "cotton wool" (AudioBus).
    /// SetTarget — from the main thread, Process — from the audio thread (floats only, writes are atomic).
    /// </summary>
    public sealed class BinauralRenderer
    {
        const float HeadRadius = 0.0875f, SpeedOfSound = 343f;
        static readonly float[] TapMs = { 5.3f, 7.9f, 12.1f, 17.6f, 24.3f, 31.0f };
        static readonly float[] TapGain = { 0.32f, 0.28f, 0.22f, 0.18f, 0.14f, 0.11f };

        readonly int fs, mask;
        readonly float minDistance, kSmooth;
        readonly float[] ring;
        readonly int[] tapSamples;
        int write;

        float tAz, tEl, tDist = 1f, tOcc;
        float gL, gR, delL, delR, lpL, lpR, gRoom, busGain;
        float l1, l2, r1, r2, rlL, rlR;
        float bzL1, bzL2, bzR1, bzR2;

        public BinauralRenderer(int sampleRate, float minDistance)
        {
            fs = sampleRate;
            this.minDistance = minDistance;
            kSmooth = 1f - Mathf.Exp(-1f / (0.012f * fs));
            int size = Mathf.NextPowerOfTwo(Mathf.CeilToInt(0.045f * fs));
            ring = new float[size];
            mask = size - 1;
            tapSamples = new int[TapMs.Length];
            for (int i = 0; i < TapMs.Length; i++) tapSamples[i] = Mathf.RoundToInt(TapMs[i] * 0.001f * fs);
        }

        /// <summary>Where the source is relative to the head: azimuth (+ right), elevation (+ up) in radians, distance in m, occlusion 0..1.</summary>
        public void SetTarget(float azimuth, float elevation, float distance, float occlusion)
        {
            tAz = azimuth;
            tEl = elevation;
            tDist = distance;
            tOcc = occlusion;
        }

        /// <summary>The same targets from a point in listener space (x — right, y — up, z — forward).</summary>
        public void SetTarget(Vector3 local, float occlusion)
        {
            float d = local.magnitude;
            SetTarget(Mathf.Atan2(local.x, local.z), d > 1e-4f ? Mathf.Asin(Mathf.Clamp(local.y / d, -1f, 1f)) : 0f, d, occlusion);
        }

        float Lp(float cutoff) => 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Min(cutoff, 0.45f * fs) / fs);

        /// <summary>Input is mono (the same in both channels), output is binaural stereo in place.</summary>
        public void Process(float[] data, int channels, float targetBus, float muffle)
        {
            int frames = data.Length / channels;
            float az = tAz, el = tEl, dist = Mathf.Max(tDist, 0.05f), occ = tOcc;
            float side = Mathf.Sin(az) * Mathf.Cos(el);              // +1 right, −1 left
            float lat = Mathf.Abs(side);
            float phi = Mathf.Asin(lat);
            float itd = HeadRadius / SpeedOfSound * (phi + Mathf.Sin(phi)) * fs;
            bool rightNear = side >= 0f;
            float back = Mathf.Max(0f, -Mathf.Cos(az)) * Mathf.Cos(el);
            float close = Mathf.Clamp01((0.6f - dist) / 0.5f);       // near field — right at the face

            float g = Mathf.Min(1f, minDistance / dist) * Mathf.Lerp(1f, 0.45f, occ);
            float farGain = Mathf.Lerp(1f, 0.42f, lat) * Mathf.Lerp(1f, 0.55f, close * lat);
            float nearGain = Mathf.Lerp(1f, 1.12f, lat);

            float common = Mathf.Min(Mathf.Lerp(18000f, 5500f, back), Mathf.Lerp(18000f, 6000f, Mathf.Clamp01(dist / 8f)));
            common = Mathf.Min(common, Mathf.Lerp(18000f, 700f, occ));
            common = Mathf.Min(common, Mathf.Lerp(18000f, 500f, muffle));
            float farCut = Mathf.Min(common, Mathf.Lerp(18000f, 1400f, Mathf.Pow(lat, 0.8f)));

            float tgL = g * (rightNear ? farGain : nearGain), tgR = g * (rightNear ? nearGain : farGain);
            float tdL = rightNear ? itd : 0f, tdR = rightNear ? 0f : itd;
            float taL = Lp(rightNear ? farCut : common), taR = Lp(rightNear ? common : farCut);
            float tRoom = Mathf.Lerp(0.16f, 0.42f, Mathf.Clamp01(dist / 3f)) * Mathf.Sqrt(Mathf.Min(1f, minDistance / dist))
                          * (1f - 0.5f * occ);
            float aRefl = Lp(Mathf.Min(3500f, Mathf.Lerp(18000f, 500f, muffle)));

            // pinna notch: below ~5.5 kHz, above ~10 kHz (peaking EQ −10 dB, RBJ)
            float f0 = Mathf.Lerp(5500f, 10000f, (el / (Mathf.PI / 2f) + 1f) * 0.5f);
            float A = Mathf.Pow(10f, -10f / 40f), w0 = 2f * Mathf.PI * Mathf.Min(f0, 0.45f * fs) / fs;
            float alpha = Mathf.Sin(w0) / (2f * 2.2f), cw = Mathf.Cos(w0);
            float a0 = 1f + alpha / A;
            float b0 = (1f + alpha * A) / a0, b1 = -2f * cw / a0, b2 = (1f - alpha * A) / a0, a1 = -2f * cw / a0, a2 = (1f - alpha / A) / a0;

            for (int i = 0; i < frames; i++)
            {
                int o = i * channels;
                float x = channels > 1 ? 0.5f * (data[o] + data[o + 1]) : data[o];
                ring[write] = x;

                busGain += (targetBus - busGain) * kSmooth;
                gL += (tgL - gL) * kSmooth;
                gR += (tgR - gR) * kSmooth;
                lpL += (taL - lpL) * kSmooth;
                lpR += (taR - lpR) * kSmooth;
                gRoom += (tRoom - gRoom) * kSmooth;
                delL = Mathf.MoveTowards(delL, tdL, 0.02f);         // slowly — no "whistle" when the head turns
                delR = Mathf.MoveTowards(delR, tdR, 0.02f);

                float l = Read(delL), r = Read(delR);

                float yl = b0 * l + bzL1;
                bzL1 = b1 * l - a1 * yl + bzL2;
                bzL2 = b2 * l - a2 * yl;
                float yr = b0 * r + bzR1;
                bzR1 = b1 * r - a1 * yr + bzR2;
                bzR2 = b2 * r - a2 * yr;

                l1 += lpL * (yl - l1); l2 += lpL * (l1 - l2);
                r1 += lpR * (yr - r1); r2 += lpR * (r1 - r2);

                float tl = 0f, tr = 0f;
                for (int k = 0; k < tapSamples.Length; k++)
                {
                    float v = ring[(write - tapSamples[k]) & mask] * TapGain[k];
                    if ((k & 1) == 0) tl += v; else tr += v;
                }
                rlL += aRefl * (tl - rlL);
                rlR += aRefl * (tr - rlR);

                float outL = busGain * (gL * l2 + gRoom * rlL);
                float outR = busGain * (gR * r2 + gRoom * rlR);
                if (channels > 1)
                {
                    data[o] = outL;
                    data[o + 1] = outR;
                    for (int c = 2; c < channels; c++) data[o + c] = 0f;
                }
                else data[o] = 0.5f * (outL + outR);

                write = (write + 1) & mask;
            }
        }

        float Read(float delay)
        {
            float pos = write - delay;
            int i0 = Mathf.FloorToInt(pos);
            float f = pos - i0;
            return ring[i0 & mask] * (1f - f) + ring[(i0 + 1) & mask] * f;
        }
    }
}
