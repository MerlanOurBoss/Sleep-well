using System;
using UnityEngine;

namespace SleepWell
{
    /// <summary>
    /// Several takes of one sound (gamedev:audio-design, "SFX variation"): a different take each time,
    /// never the same as last time, pitch ±1 semitone, volume ±2 dB — no "machine gun" of identical steps.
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
