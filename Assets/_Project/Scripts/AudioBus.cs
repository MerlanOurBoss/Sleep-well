using UnityEngine;

namespace SleepWell
{
    public enum Bus { Player, Monster, Room, UI }

    /// <summary>
    /// Sound buses per gamedev:audio-design. Every source plays into a bus; sliders and mix "snapshots"
    /// act on the bus, not on individual clips.
    ///   Player  — inside the head: heart, your own breathing, the paralysis hum;
    ///   Monster — footsteps, creaks, whispers, the creature's breathing;
    ///   Room    — the clock, the rustle of the blanket;
    ///   UI      — interface (empty for now).
    /// An AudioMixer can't be built from code (Unity has no public API for groups and effects), so the buses live here,
    /// and SoundEmitter applies them in each source's OnAudioFilterRead.
    /// Values are read from the audio thread: floats only, writes are atomic.
    /// </summary>
    public static class AudioBus
    {
        static readonly float[] slider = { 1, 1, 1, 1 };
        static readonly float[] duck = { 1, 1, 1, 1 };
        static readonly float[] muffle = { 0, 0, 0, 0 };
        static readonly float[] mask = { 1, 1, 1, 1 };
        static float master = 1f;

        /// <summary>
        /// Overall level fitted to the skill's mobile target: −18 ± 2 LUFS, peak no higher than −1 dBTP.
        /// Measured 2026-11-28 (AudioLab, a night with the bot, 60 s): −21.2 LUFS, peak −2.9 dBTP at 1.0.
        /// −18 can't be reached without clipping — the peaks are heartbeats, and they barely weigh in LUFS;
        /// hence +1.6 dB: −19.6 LUFS, peak −1.3 dBTP. Re-measure after replacing the sounds with recordings.
        /// </summary>
        public static float MasterTrim = 1.2f;

        /// <summary>Slider 0..1. Squared, as the skill advises: the change is audible across the whole range, 0 — silence.</summary>
        public static void SetSlider(Bus bus, float value) => slider[(int)bus] = Mathf.Clamp01(value);
        public static void SetMaster(float value) => master = Mathf.Clamp01(value);
        public static float GetSlider(Bus bus) => slider[(int)bus];

        public static float Gain(Bus bus)
        {
            float s = slider[(int)bus];
            return s * s * master * master * duck[(int)bus] * mask[(int)bus] * MasterTrim;
        }

        /// <summary>A bus masked by a loud sound (the phone rings — the monster's footsteps can't be heard): 1 — as is, 0 — silence.</summary>
        public static void SetMask(Bus bus, float value) => mask[(int)bus] = Mathf.Clamp01(value);

        /// <summary>0 — clean, 1 — "cotton wool" (the bus low-pass filter).</summary>
        public static float Muffle(Bus bus) => muffle[(int)bus];

        /// <summary>
        /// The "sleep paralysis" mix snapshot: the world goes muffled and distant, as if through cotton wool; inside the head — unchanged.
        /// p — 0 normally, 1 — paralysis (the caller sets the smoothing).
        /// </summary>
        public static void SetParalysis(float p)
        {
            duck[(int)Bus.Monster] = Mathf.Lerp(1f, 0.55f, p);
            duck[(int)Bus.Room] = Mathf.Lerp(1f, 0.25f, p);
            muffle[(int)Bus.Monster] = p;
            muffle[(int)Bus.Room] = p;
        }
    }
}
