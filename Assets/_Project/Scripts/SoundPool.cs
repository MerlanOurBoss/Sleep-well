using System;
using UnityEngine;

namespace SleepWell
{
    /// <summary>
    /// Несколько дублей одного звука (gamedev:audio-design, «SFX variation»): каждый раз другой дубль,
    /// не тот же, что в прошлый раз, высота ±1 полутон, громкость ±2 дБ — без «пулемёта» одинаковых шагов.
    /// </summary>
    public sealed class SoundPool
    {
        readonly AudioClip[] takes;
        int last = -1;

        public SoundPool(Func<int, AudioClip> make, int count)
        {
            takes = new AudioClip[count];
            for (int i = 0; i < count; i++) takes[i] = make(i);
        }

        public void Play(AudioSource source, float volume)
        {
            int i = UnityEngine.Random.Range(0, takes.Length);
            if (takes.Length > 1 && i == last) i = (i + 1 + UnityEngine.Random.Range(0, takes.Length - 1)) % takes.Length;
            last = i;
            source.pitch = Mathf.Pow(2f, UnityEngine.Random.Range(-1f, 1f) / 12f);
            float db = UnityEngine.Random.Range(-2f, 2f);
            source.PlayOneShot(takes[i], volume * Mathf.Pow(10f, db / 20f));
        }
    }
}
