using System;
using UnityEngine;

namespace SleepWell
{
    // Звуки-заглушки, синтезированные в коде. На вертикальном срезе заменить на записи (бинауральный микрофон на подушке).
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static System.Random Rng = new System.Random(7);

        // Свой шум на каждый дубль: take 0..N даёт разные, но повторяемые варианты (вариативность по audio-design).
        static void Seed(int salt, int take) => Rng = new System.Random(salt * 97 + take * 31 + 7);

        static float Noise() => (float)(Rng.NextDouble() * 2 - 1);
        static float Lp(float fc) => 1f - Mathf.Exp(-2f * Mathf.PI * fc / Rate);

        static AudioClip Build(string name, float seconds, Action<float[]> fill)
        {
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            fill(data);
            float peak = 0.0001f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            for (int i = 0; i < data.Length; i++) data[i] *= 0.9f / peak;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Затухающий низкий удар с падающим тоном.
        static void Thump(float[] d, float start, float amp, float f0, float decay)
        {
            double phase = 0;
            for (int i = (int)(start * Rate); i < d.Length; i++)
            {
                float t = i / (float)Rate - start;
                phase += 2 * Math.PI * f0 * (1 + Mathf.Exp(-t * 30f)) / Rate;
                d[i] += amp * Mathf.Exp(-t * decay) * (float)Math.Sin(phase);
            }
        }

        public static AudioClip Heartbeat() => Build("heartbeat", 0.45f, d =>
        {
            Thump(d, 0f, 1f, 48f, 16f);
            Thump(d, 0.17f, 0.7f, 42f, 18f);
        });

        public static AudioClip Footstep(int take = 0) => Build("footstep_" + take, 0.25f, d =>
        {
            Seed(1, take);
            Thump(d, 0f, 0.8f, 70f * (0.88f + 0.08f * take), 25f);
            float y = 0, a = Lp(900f * (0.8f + 0.15f * take));
            for (int i = 0; i < d.Length; i++)
            {
                y += a * (Noise() - y);
                d[i] += 0.5f * y * Mathf.Exp(-i / (float)Rate * 35f);
            }
        });

        // Скрип дверцы / пружин: дрожащая пила с плавающим тоном.
        public static AudioClip Creak(int take = 0) => Build("creak_" + take, 0.9f, d =>
        {
            Seed(2, take);
            float baseF = 95f * (0.85f + 0.1f * take), wob = 0.8f + 0.25f * take;
            double phase = 0;
            float y = 0, a = Lp(2500);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = baseF + 45f * Mathf.Sin(2 * Mathf.PI * wob * t) + 8f * Noise();
                phase = (phase + f / Rate) % 1.0;
                float env = Mathf.Sqrt(Mathf.Sin(Mathf.PI * t / 0.9f));
                y += a * ((float)phase * 2 - 1 - y);
                d[i] = y * env;
            }
        });

        public static AudioClip Scratch(int take = 0) => Build("scratch_" + take, 1f, d =>
        {
            Seed(3, take);
            float rate = 5.5f + 0.9f * take;
            float lp = 0, a = Lp(3000);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise();
                lp += a * (n - lp);
                float burst = Mathf.Pow(Mathf.Max(0, Mathf.Sin(2 * Mathf.PI * rate * t)), 3);
                d[i] = (n - lp) * burst * Mathf.Sin(Mathf.PI * t);
            }
        });

        // Вдох-выдох. growl > 0 — хрип монстра.
        public static AudioClip Breath(string name, float cutoff, float growl) => Build(name, 3f, d =>
        {
            float y = 0, a = Lp(cutoff);
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float inhale = t < 1.1f ? Mathf.Pow(Mathf.Sin(Mathf.PI * t / 1.1f), 2) * 0.6f : 0;
                float exhale = t > 1.4f && t < 2.8f ? Mathf.Pow(Mathf.Sin(Mathf.PI * (t - 1.4f) / 1.4f), 2) : 0;
                y += a * (Noise() - y);
                phase += 2 * Math.PI * 85 / Rate;
                d[i] = (y + growl * (float)Math.Sin(phase) * (0.5f + 0.5f * Noise())) * (inhale + exhale);
            }
        });

        public static AudioClip Whisper(int take = 0) => Build("whisper_" + take, 1.8f, d =>
        {
            Seed(4, take);
            float syl = 3.1f + 0.45f * take;
            float lo = 0, hi = 0, aLo = Lp(5000), aHi = Lp(1200);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise();
                lo += aLo * (n - lo);
                hi += aHi * (lo - hi);
                float syll = Mathf.Pow(Mathf.Abs(Mathf.Sin(2 * Mathf.PI * syl * t + Mathf.Sin(t * (7f + take)))), 2);
                d[i] = (lo - hi) * syll * Mathf.Sin(Mathf.PI * t / 1.8f);
            }
        });

        public static AudioClip Rustle() => Build("rustle", 0.7f, d =>
        {
            float lp = 0, a = Lp(1500), amp = 0.5f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise();
                lp += a * (n - lp);
                amp = Mathf.Clamp01(amp + Noise() * 0.004f);
                d[i] = (n - lp) * amp * Mathf.Sin(Mathf.PI * t / 0.7f);
            }
        });

        public static AudioClip Tick() => Build("tick", 0.04f, d =>
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Noise() * 0.5f + Mathf.Sin(2 * Mathf.PI * 3200 * t)) * Mathf.Exp(-t * 250f);
            }
        });

        // Стук костяшками по дереву (в шкафу): короткий удар повыше и щелчок.
        public static AudioClip Knock(int take = 0) => Build("knock_" + take, 0.2f, d =>
        {
            Seed(5, take);
            Thump(d, 0f, 1f, 160f * (0.9f + 0.1f * take), 45f);
            for (int i = 0; i < d.Length; i++) d[i] += 0.6f * Noise() * Mathf.Exp(-i / (float)Rate * 400f);
        });

        // Звонок старого дискового телефона: два звонка-чашки (700 и 920 Гц) под молоточек 22 Гц, 1 с звона.
        public static AudioClip PhoneRing() => Build("phone_ring", 1.1f, d =>
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float hammer = Mathf.Sin(2 * Mathf.PI * 22f * t) > 0 ? 1f : 0.35f;
                float bells = Mathf.Sin(2 * Mathf.PI * 700f * t) + 0.8f * Mathf.Sin(2 * Mathf.PI * 920f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 2100f * t);
                float env = Mathf.Min(1f, t / 0.01f) * (t < 1f ? 1f : Mathf.Exp(-(t - 1f) * 40f));
                d[i] = bells * hammer * env;
            }
        });

        // Музыкальная шкатулка: колыбельная из 16 нот — щипок гребёнки (синус с обертоном, быстрое затухание).
        public static AudioClip MusicBox() => Build("music_box", 9f, d =>
        {
            // ми-соль-ля-соль, ми-соль-ля-соль, до-си-ля-соль, ля-соль-ми-ре (вторая октава)
            float[] notes = { 659f, 784f, 880f, 784f, 659f, 784f, 880f, 784f, 1047f, 988f, 880f, 784f, 880f, 784f, 659f, 587f };
            const float step = 0.55f;
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(n * step * Rate);
                for (int i = start; i < d.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float env = Mathf.Exp(-t * 3.2f);
                    if (env < 0.001f) break;
                    d[i] += env * (Mathf.Sin(2 * Mathf.PI * notes[n] * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * notes[n] * 3.01f * t) * Mathf.Exp(-t * 9f));
                }
            }
        });

        // Крик над лицом в момент смерти: визг, падающий с 900 до 150 Гц, с хрипом.
        public static AudioClip Stinger() => Build("stinger", 1.4f, d =>
        {
            Seed(6, 0);
            double phase = 0;
            float y = 0, a = Lp(4000);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(900f, 150f, Mathf.Pow(t / 1.4f, 0.6f)) * (1f + 0.04f * Mathf.Sin(2 * Mathf.PI * 23f * t));
                phase = (phase + f / Rate) % 1.0;
                y += a * (Noise() - y);
                float env = Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-t * 1.6f);
                d[i] = ((float)phase * 2 - 1 + 0.8f * y) * env;
            }
        });

        // Гудение в ушах при параличе.
        public static AudioClip Hum() => Build("hum", 2f, d =>
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = Mathf.Sin(2 * Mathf.PI * 55 * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 110 * t) + 0.15f * Mathf.Sin(2 * Mathf.PI * 330 * t);
            }
        });
    }
}
