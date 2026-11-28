using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace SleepWell.EditorTools
{
    // Звуковая лаборатория (gamedev:audio-design, шаг «Measure, then listen»):
    //  • запись выхода Unity в WAV через AudioRenderer — синхронно с кадрами, можно шагать EditorApplication.Step;
    //  • громкость по ITU-R BS.1770: интегральная (LUFS, стробирование −70 и −10 LU) и пик (≈ true peak, 4× передискретизация);
    //  • тестовый маршрут 3D: дыхание и шаги вокруг головы, над лицом, у ног, в шкафу.
    // Всё запускается из Play mode (см. RunSpatialDemo / BeginCapture).
    public static class AudioLab
    {
        static List<float> captured;
        static int channels;
        static bool wasMuted;

        public static void BeginCapture()
        {
            captured = new List<float>(48000 * 2 * 60);
            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            // «Mute Audio» в Game view глушит и запись — снимаем на время записи и потом возвращаем.
            wasMuted = EditorUtility.audioMasterMute;
            EditorUtility.audioMasterMute = false;
            Time.captureFramerate = 50;
            AudioRenderer.Start();
        }

        public static void CaptureFrame()
        {
            int frames = AudioRenderer.GetSampleCountForCaptureFrame();
            // Пока не было ни одного Render, счётчик стоит на нуле — первый кадр «прокачиваем» пустым буфером.
            var buf = new NativeArray<float>(Mathf.Max(frames, 1) * channels, Allocator.Temp);
            AudioRenderer.Render(buf);
            if (frames > 0) captured.AddRange(buf);
            buf.Dispose();
        }

        /// <summary>Останавливает запись, пишет WAV, возвращает замер громкости.</summary>
        public static string EndCapture(string wavPath)
        {
            AudioRenderer.Stop();
            Time.captureFramerate = 0;
            EditorUtility.audioMasterMute = wasMuted;
            int rate = AudioSettings.outputSampleRate;
            WriteWav(wavPath, captured, channels, rate);
            return Measure(captured, channels, rate);
        }

        // ------------------------------------------------------------------ тестовый маршрут
        // На паузе (EditorApplication.Step) Unity держит источники на паузе — пишем при обычной игре,
        // кадр за кадром из EditorApplication.update. Окно Unity должно быть активным (в фоне Play mode стоит).
        public static string Status { get; private set; } = "";

        static AudioSource demoSrc;
        static SoundEmitter demoEmitter;
        static SoundPool demoSteps;
        static Transform demoListener;
        static float demoPlayer, demoRoom, demoStep;
        static int demoFrame, lastGameFrame;
        static string demoPath;
        static readonly Vector3 Wardrobe = new Vector3(1.7f, 1.0f, 0.7f);
        const int DemoFrames = 16 * 50;

        /// <summary>16 с: круг вокруг головы (спереди → справа → сзади → слева), вверх над лицом, вниз к ногам, в шкаф.
        /// Результат — в <see cref="Status"/>, когда запись закончится.</summary>
        public static string StartSpatialDemo(string wavPath)
        {
            if (!Application.isPlaying) return Status = "нужен Play mode";
            EditorApplication.isPaused = false;
            demoListener = Object.FindAnyObjectByType<AudioListener>().transform;
            var night = Object.FindAnyObjectByType<NightController>();
            demoPlayer = AudioBus.GetSlider(Bus.Player);
            demoRoom = AudioBus.GetSlider(Bus.Room);
            AudioBus.SetSlider(Bus.Player, 0f);   // слушаем только маршрут
            AudioBus.SetSlider(Bus.Room, 0f);

            demoSrc = SoundEmitter.Create(null, "AudioDemo", demoListener.TransformPoint(new Vector3(0, 0, 1.2f)), Bus.Monster, spatial: true, minDistance: 0.3f);
            demoEmitter = demoSrc.GetComponent<SoundEmitter>();
            demoSrc.clip = ProceduralAudio.Breath("demo_breath", 450, 0.35f);
            demoSrc.loop = true;
            demoSrc.volume = 0.8f;
            demoSrc.Play();
            demoSteps = new SoundPool(ProceduralAudio.Footstep, 4);
            demoFrame = 0;
            demoStep = 0f;
            lastGameFrame = Time.frameCount;
            demoPath = wavPath;
            BeginCapture();
            EditorApplication.update -= DemoTick;
            EditorApplication.update += DemoTick;
            return Status = "идёт запись";
        }

        static void DemoTick()
        {
            if (!Application.isPlaying || demoSrc == null)
            {
                EditorApplication.update -= DemoTick;
                AudioRenderer.Stop();
                Time.captureFramerate = 0;
                EditorUtility.audioMasterMute = wasMuted;
                Status = "прервано";
                return;
            }
            // Окно Unity без фокуса — игра стоит, а этот обработчик всё равно вызывается: ждём нового кадра,
            // иначе маршрут уедет вперёд, а в запись попадёт тишина.
            if (Time.frameCount == lastGameFrame) return;
            lastGameFrame = Time.frameCount;
            CaptureFrame();
            var local = Route(demoFrame / 50f, demoListener.InverseTransformPoint(Wardrobe), out float occ);
            demoSrc.transform.position = demoListener.TransformPoint(local);
            demoEmitter.Occlusion = occ;
            demoStep -= 0.02f;
            if (demoStep <= 0f) { demoStep = 0.5f; demoSteps.Play(demoSrc, 0.8f); }

            if (++demoFrame < DemoFrames) return;
            EditorApplication.update -= DemoTick;
            Status = EndCapture(demoPath);
            Debug.Log($"Sleep Well: запись готова — {demoPath}: {Status}");
            Object.Destroy(demoSrc.gameObject);
            AudioBus.SetSlider(Bus.Player, demoPlayer);
            AudioBus.SetSlider(Bus.Room, demoRoom);
        }

        // ------------------------------------------------------------------ целая ночь с ботом — для громкости
        // Шаг 8 скилла: «capture a representative session and meter it». Бот играет как осторожный игрок:
        // закрывает глаза при пульсе ≤ 90, поправляет одеяло, плавно открывает при 150. Пишутся все шины разом.
        static NightController capNight;
        static SleepInput capInput;
        static string capPath;

        [MenuItem("Sleep Well/Audio/Record Night For Loudness (Play mode)")]
        static void RecordNightMenu() => Debug.Log("Sleep Well: " + StartNightCapture("Temp/Captures/night_loudness.wav"));

        public static string StartNightCapture(string wavPath)
        {
            if (!Application.isPlaying) return Status = "нужен Play mode";
            EditorApplication.isPaused = false;
            capNight = Object.FindAnyObjectByType<NightController>();
            capInput = Object.FindAnyObjectByType<SleepInput>();
            capInput.enabled = false;                       // ввод даёт бот
            foreach (var p in new[] { "Held", "Moving", "Released", "ReleasedSmooth", "Blanket", "Tap", "ClockHeld" })
                SetInput(p, false);
            capPath = wavPath;
            lastGameFrame = Time.frameCount;
            BeginCapture();
            EditorApplication.update -= NightTick;
            EditorApplication.update += NightTick;
            return Status = "идёт запись ночи";
        }

        static void SetInput(string property, bool value) =>
            typeof(SleepInput).GetProperty(property).SetValue(capInput, value, null);

        static void NightTick()
        {
            if (!Application.isPlaying || capNight == null)
            {
                EditorApplication.update -= NightTick;
                AudioRenderer.Stop();
                Time.captureFramerate = 0;
                EditorUtility.audioMasterMute = wasMuted;
                Status = "прервано";
                return;
            }
            if (Time.frameCount == lastGameFrame) return;
            lastGameFrame = Time.frameCount;
            CaptureFrame();

            var n = capNight;
            if (n.State == NightState.Morning || n.State == NightState.Dead)
            {
                EditorApplication.update -= NightTick;
                Status = EndCapture(capPath) + $", ночь: {n.State}, {n.NightTime:0} с";
                capInput.enabled = true;
                Debug.Log($"Sleep Well: запись готова — {capPath}: {Status}");
                return;
            }
            SetInput("Released", false); SetInput("ReleasedSmooth", false); SetInput("Blanket", false); SetInput("Tap", false);
            if (n.State == NightState.EyesOpen) SetInput("Held", n.Pulse <= 90f);
            else if (n.State == NightState.EyesClosed)
            {
                if (n.LegOut && n.ClosedTime > 3f) SetInput("Blanket", true);
                if (n.Pulse >= 150f) { SetInput("Held", false); SetInput("Released", true); SetInput("ReleasedSmooth", true); }
            }
        }

        // ------------------------------------------------------------------ тот же маршрут офлайн (только свой синтез)
        [MenuItem("Sleep Well/Audio/Render Spatial Demo (offline)")]
        static void RenderSynthMenu() => Debug.Log("Sleep Well: " + RenderSynthDemo("Temp/Captures/spatial_synth.wav"));

        [MenuItem("Sleep Well/Audio/Record Spatial Demo (Play mode)")]
        static void RecordMenu() => Debug.Log("Sleep Well: " + StartSpatialDemo("Temp/Captures/spatial_playmode.wav"));

        /// <summary>Положение источника на маршруте в координатах слушателя; occ — глушение (в шкафу).</summary>
        static Vector3 Route(float t, Vector3 wardrobeLocal, out float occ)
        {
            occ = 0f;
            if (t < 8f)
            {
                float a = 2f * Mathf.PI * t / 8f;
                return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 1.2f;
            }
            if (t < 11f) return Vector3.Slerp(new Vector3(0, 0, 1.2f), new Vector3(0, 0.45f, 0.05f), (t - 8f) / 3f);
            if (t < 13f) return Vector3.Lerp(new Vector3(0, 0.45f, 0.05f), new Vector3(0.15f, -0.55f, 0.45f), (t - 11f) / 2f);
            occ = 0.85f;
            return wardrobeLocal;
        }

        /// <summary>
        /// Маршрут через BinauralRenderer без звукового движка Unity: работает в Edit mode, детерминированно.
        /// </summary>
        public static string RenderSynthDemo(string wavPath)
        {
            const int rate = 44100;                                     // частота ProceduralAudio
            float seconds = DemoFrames / 50f;
            int total = Mathf.CeilToInt(seconds * rate);
            var mono = new float[total];

            float[] breath = Samples(ProceduralAudio.Breath("demo_breath", 450, 0.35f));
            for (int i = 0; i < total; i++) mono[i] = 0.8f * breath[i % breath.Length];
            var takes = new float[4][];
            for (int k = 0; k < 4; k++) takes[k] = Samples(ProceduralAudio.Footstep(k));
            var rng = new System.Random(1);
            int last = -1;
            for (float te = 0f; te < seconds; te += 0.5f)               // шаги как SoundPool: другой дубль, ±1 полутон, ±2 дБ
            {
                int k = rng.Next(4);
                if (k == last) k = (k + 1 + rng.Next(3)) % 4;
                last = k;
                float pitch = Mathf.Pow(2f, ((float)rng.NextDouble() * 2f - 1f) / 12f);
                float gain = 0.8f * Mathf.Pow(10f, ((float)rng.NextDouble() * 4f - 2f) / 20f);
                int start = Mathf.RoundToInt(te * rate);
                var tk = takes[k];
                for (int i = 0; start + i < total; i++)
                {
                    float pos = i * pitch;
                    int j = (int)pos;
                    if (j + 1 >= tk.Length) break;
                    mono[start + i] += gain * Mathf.Lerp(tk[j], tk[j + 1], pos - j);
                }
            }

            var cam = GameObject.Find("PlayerCamera");
            Vector3 wardrobeLocal = cam != null ? cam.transform.InverseTransformPoint(Wardrobe) : new Vector3(1.7f, 0.2f, 2.2f);
            var renderer = new BinauralRenderer(rate, 0.3f);
            var outBuf = new List<float>(total * 2);
            const int block = 512;
            var buf = new float[block * 2];
            for (int startFrame = 0; startFrame < total; startFrame += block)
            {
                int n = Mathf.Min(block, total - startFrame);
                if (n < block) buf = new float[n * 2];
                var local = Route(startFrame / (float)rate, wardrobeLocal, out float occ);
                renderer.SetTarget(local, occ);
                for (int i = 0; i < n; i++) buf[2 * i] = buf[2 * i + 1] = mono[startFrame + i];
                renderer.Process(buf, 2, AudioBus.Gain(Bus.Monster), 0f);
                outBuf.AddRange(buf);
            }
            WriteWav(wavPath, outBuf, 2, rate);
            return Measure(outBuf, 2, rate);
        }

        static float[] Samples(AudioClip clip)
        {
            var d = new float[clip.samples * clip.channels];
            clip.GetData(d, 0);
            Object.DestroyImmediate(clip);
            return d;
        }

        // ------------------------------------------------------------------ WAV и громкость
        static void WriteWav(string path, List<float> s, int ch, int rate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var w = new BinaryWriter(File.Create(path));
            int bytes = s.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)ch);
            w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var v in s) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
        }

        struct Biquad
        {
            public double b0, b1, b2, a1, a2, z1, z2;
            public double Run(double x) { double y = b0 * x + z1; z1 = b1 * x - a1 * y + z2; z2 = b2 * x - a2 * y; return y; }
        }

        // K-фильтр BS.1770 для любой частоты (формулы как в pyloudnorm).
        static Biquad[] KWeighting(int rate)
        {
            double K = System.Math.Tan(System.Math.PI * 1681.974450955533 / rate), Q = 0.7071752369554196;
            double Vh = System.Math.Pow(10, 3.999843853973347 / 20), Vb = System.Math.Pow(Vh, 0.4996667741545416);
            double a0 = 1 + K / Q + K * K;
            var shelf = new Biquad { b0 = (Vh + Vb * K / Q + K * K) / a0, b1 = 2 * (K * K - Vh) / a0, b2 = (Vh - Vb * K / Q + K * K) / a0,
                                     a1 = 2 * (K * K - 1) / a0, a2 = (1 - K / Q + K * K) / a0 };
            K = System.Math.Tan(System.Math.PI * 38.13547087602444 / rate); Q = 0.5003270373238773;
            a0 = 1 + K / Q + K * K;
            var hp = new Biquad { b0 = 1, b1 = -2, b2 = 1, a1 = 2 * (K * K - 1) / a0, a2 = (1 - K / Q + K * K) / a0 };
            return new[] { shelf, hp };
        }

        public static string Measure(List<float> s, int ch, int rate)
        {
            int frames = s.Count / ch;
            if (frames < rate) return "слишком коротко";
            var power = new double[frames];
            for (int c = 0; c < ch; c++)
            {
                var k = KWeighting(rate);
                for (int i = 0; i < frames; i++)
                {
                    double y = k[1].Run(k[0].Run(s[i * ch + c]));
                    power[i] += y * y;                                   // L и R с весом 1
                }
            }
            int block = (int)(0.4 * rate), hop = block / 4;
            var blocks = new List<double>();
            for (int start = 0; start + block <= frames; start += hop)
            {
                double sum = 0;
                for (int i = start; i < start + block; i++) sum += power[i];
                blocks.Add(sum / block);
            }
            double Lufs(double z) => -0.691 + 10 * System.Math.Log10(System.Math.Max(z, 1e-12));
            var gated = blocks.FindAll(z => Lufs(z) > -70);
            double mean = 0; foreach (var z in gated) mean += z; mean /= System.Math.Max(1, gated.Count);
            double rel = Lufs(mean) - 10;
            var gated2 = gated.FindAll(z => Lufs(z) > rel);
            double mean2 = 0; foreach (var z in gated2) mean2 += z; mean2 /= System.Math.Max(1, gated2.Count);
            double integrated = gated2.Count > 0 ? Lufs(mean2) : double.NegativeInfinity;

            double peak = 0;                                             // ≈ true peak: 4 точки между сэмплами (Катмулл — Ром)
            for (int c = 0; c < ch; c++)
                for (int i = 1; i + 2 < frames; i++)
                {
                    double p0 = s[(i - 1) * ch + c], p1 = s[i * ch + c], p2 = s[(i + 1) * ch + c], p3 = s[(i + 2) * ch + c];
                    for (int k = 0; k < 4; k++)
                    {
                        double t = k / 4.0;
                        double v = 0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
                        peak = System.Math.Max(peak, System.Math.Abs(v));
                    }
                }
            double tp = 20 * System.Math.Log10(System.Math.Max(peak, 1e-9));
            return $"I = {integrated:0.0} LUFS, пик ≈ {tp:0.0} dBTP, {frames / (double)rate:0.0} с, {rate} Гц, {ch} кан.";
        }
    }
}
