using UnityEngine;

namespace SleepWell
{
    /// <summary>
    /// Источник звука в шине (<see cref="AudioBus"/>).
    ///   • объёмный — собственный бинауральный синтез (<see cref="BinauralRenderer"/>);
    ///   • «в голове» (сердце, своё дыхание) — без объёма, только шина.
    /// Steam Audio сравнивали 2026-11-28 и отказались: свой синтез читается чётче и не тянет 275 МБ библиотек.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SoundEmitter : MonoBehaviour
    {
        [SerializeField] Bus bus;
        [SerializeField] bool spatial;
        [SerializeField] float minDistance = 0.4f;

        /// <summary>0 — между источником и игроком пусто, 1 — закрыт (шкаф, кровать); задаёт владелец.</summary>
        public float Occlusion { get; set; }

        BinauralRenderer binaural;
        float busGain, kSmooth, mLp, mL1, mL2, mR1, mR2;
        int fs;

        static Transform listener;

        public static AudioSource Create(Transform parent, string name, Vector3 localPos, Bus bus, bool spatial, float minDistance = 0.4f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            var e = go.AddComponent<SoundEmitter>();
            e.bus = bus;
            e.spatial = spatial;
            e.minDistance = minDistance;
            e.Configure(s);
            return s;
        }

        void Configure(AudioSource s)
        {
            fs = AudioSettings.outputSampleRate;
            kSmooth = 1f - Mathf.Exp(-1f / (0.012f * fs));
            busGain = AudioBus.Gain(bus);
            s.spatialBlend = 0f;   // объём считаем сами — Unity отдаёт сигнал без панорамы
            s.spatialize = false;
            if (spatial)
            {
                binaural = new BinauralRenderer(fs, minDistance);
                UpdateTarget();
            }
        }

        static Transform Listener
        {
            get
            {
                if (listener == null)
                {
                    var l = FindAnyObjectByType<AudioListener>();
                    if (l != null) listener = l.transform;
                }
                return listener;
            }
        }

        void LateUpdate() => UpdateTarget();

        void UpdateTarget()
        {
            if (binaural == null) return;
            var lis = Listener;
            if (lis != null) binaural.SetTarget(lis.InverseTransformPoint(transform.position), Occlusion);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float gain = AudioBus.Gain(bus), muffle = AudioBus.Muffle(bus);
            if (binaural != null) binaural.Process(data, channels, gain, muffle);
            else BusOnly(data, channels, gain, muffle);
        }

        // Без объёма: только громкость шины и «вата».
        void BusOnly(float[] data, int channels, float targetBus, float muffle)
        {
            if (fs == 0) return;
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Lerp(18000f, 500f, muffle) / fs);
            int frames = data.Length / channels;
            for (int i = 0; i < frames; i++)
            {
                busGain += (targetBus - busGain) * kSmooth;
                mLp += (a - mLp) * kSmooth;
                int o = i * channels;
                for (int c = 0; c < channels; c++)
                {
                    float x = data[o + c];
                    if (c == 0) { mL1 += mLp * (x - mL1); mL2 += mLp * (mL1 - mL2); x = mL2; }
                    else if (c == 1) { mR1 += mLp * (x - mR1); mR2 += mLp * (mR1 - mR2); x = mR2; }
                    data[o + c] = x * busGain;
                }
            }
        }
    }
}
