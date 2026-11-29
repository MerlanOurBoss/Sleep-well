using UnityEngine;

namespace SleepWell
{
    public enum Bus { Player, Monster, Room, UI }

    /// <summary>
    /// Шины звука по gamedev:audio-design. Каждый источник играет в шину; слайдеры и «снимки» микса
    /// действуют на шину, а не на отдельные клипы.
    ///   Player  — внутри головы: сердце, своё дыхание, гул паралича;
    ///   Monster — шаги, скрипы, шёпот, дыхание существа;
    ///   Room    — часы, шорох одеяла;
    ///   UI      — интерфейс (пока пусто).
    /// AudioMixer из кода не собрать (у Unity нет публичного API для групп и эффектов), поэтому шины здесь,
    /// а применяет их SoundEmitter в OnAudioFilterRead каждого источника.
    /// Значения читаются из аудиопотока: только float, запись атомарна.
    /// </summary>
    public static class AudioBus
    {
        static readonly float[] slider = { 1, 1, 1, 1 };
        static readonly float[] duck = { 1, 1, 1, 1 };
        static readonly float[] muffle = { 0, 0, 0, 0 };
        static readonly float[] mask = { 1, 1, 1, 1 };
        static float master = 1f;

        /// <summary>
        /// Подгонка общего уровня под мобильную цель скилла: −18 ± 2 LUFS, пик не выше −1 dBTP.
        /// Замер 2026-11-28 (AudioLab, ночь с ботом, 60 с): −21.2 LUFS, пик −2.9 dBTP при 1.0.
        /// До −18 не дотянуть без перегруза — пики дают удары сердца, а они почти не весят в LUFS;
        /// поэтому +1.6 дБ: −19.6 LUFS, пик −1.3 dBTP. Перемерить после замены звуков на записи.
        /// </summary>
        public static float MasterTrim = 1.2f;

        /// <summary>Слайдер 0..1. Как советует скилл — по квадрату: изменение слышно по всему ходу, 0 — тишина.</summary>
        public static void SetSlider(Bus bus, float value) => slider[(int)bus] = Mathf.Clamp01(value);
        public static void SetMaster(float value) => master = Mathf.Clamp01(value);
        public static float GetSlider(Bus bus) => slider[(int)bus];

        public static float Gain(Bus bus)
        {
            float s = slider[(int)bus];
            return s * s * master * master * duck[(int)bus] * mask[(int)bus] * MasterTrim;
        }

        /// <summary>Маскировка шины громким звуком (звонит телефон — шагов монстра не слышно): 1 — как есть, 0 — тишина.</summary>
        public static void SetMask(Bus bus, float value) => mask[(int)bus] = Mathf.Clamp01(value);

        /// <summary>0 — чисто, 1 — «как в вате» (низкочастотный фильтр шины).</summary>
        public static float Muffle(Bus bus) => muffle[(int)bus];

        /// <summary>
        /// Снимок микса «сонный паралич»: мир глохнет и уходит, как в вате; внутри головы — без изменений.
        /// p — 0 обычно, 1 — паралич (плавность задаёт вызывающий).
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
