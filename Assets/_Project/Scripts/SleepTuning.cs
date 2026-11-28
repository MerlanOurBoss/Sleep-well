using UnityEngine;

namespace SleepWell
{
    // Все цифры из концепта в одном ассете. Правки в Play mode сохраняются — удобно для плейтеста.
    [CreateAssetMenu(fileName = "SleepTuning", menuName = "Sleep Well/Sleep Tuning")]
    public class SleepTuning : ScriptableObject
    {
        [Header("Ночь")]
        [Tooltip("Во сколько ночь начинается на часах")]
        public float nightStartHour = 1f;
        [Tooltip("Рассвет: не уснул к этому часу — утро без сна, следующая ночь с недосыпом")]
        public float dawnHour = 6f;
        [Tooltip("Сколько реальных секунд длится ночь до рассвета")]
        public float nightLength = 90f;

        [Header("Сон, %")]
        public float sleepGainClosed = 5f;
        public float sleepLossOpen = 1.5f;
        [Tooltip("Потеря сна с открытыми глазами к 10-й ночи")]
        public float sleepLossOpenNight10 = 3f;
        [Tooltip("Фикс баланса: первые N секунд захода сон набирается медленнее. 0 = как в концепте")]
        public float sleepWarmup = 3f;

        [Header("Пульс, уд/мин")]
        public float restPulse = 70f;
        public float deathPulse = 180f;
        public float pulseRise = 4f;
        [Tooltip("Прирост скорости пульса за каждую секунду с закрытыми глазами подряд")]
        public float pulseRiseAccel = 0.5f;
        public float pulseRisePerNight = 0.3f;
        public float pulseFallOpen = 10f;
        [Tooltip("Плавное открытие: сколько секунд пульс ещё растёт")]
        public float smoothOpenDelay = 1f;

        [Header("Дрёма, %")]
        public float drowsGain = 6f;
        public float drowsLoss = 3f;
        public float dangerDrowsiness = 60f;
        public float paralysisChanceAtDanger = 0.3f;
        public float paralysisChancePer10 = 0.15f;

        [Header("Сонный паралич")]
        public float paralysisTime = 3f;
        public int paralysisTapsNeeded = 4;
        public float paralysisPulseRise = 4f;
        [Tooltip("Допуск попадания в удар сердца, сек")]
        public float beatHitWindow = 0.12f;
        public float paralysisSleepCost = 15f;

        [Header("Одеяло")]
        public float legOutMin = 6f;
        public float legOutMax = 10f;
        public float legOutPulseBonus = 2f;
        public float legTouchDelay = 5f;
        public float legTouchPulse = 10f;
        public float blanketFixSleepCost = 5f;

        [Header("Множитель")]
        public float multStep = 0.5f;
        public float multStepInterval = 2f;
        public float multMax = 5f;

        [Header("Очки")]
        public float pointsPerSleepPercent = 10f;
        public float asleepPoints = 500f;
        public float speedBonusMax = 500f;
        [Tooltip("Полный бонус за скорость при x секундах ночи, ноль при y")]
        public Vector2 speedBonusWindow = new Vector2(20f, 60f);
        public float noParalysisBonus = 250f;
        public float braveBonus = 200f;
        public float edgePulse = 160f;
        public float edgeBonus = 100f;

        [Header("Недосып (ночь после ночи без сна)")]
        [Tooltip("Дрёма с самого начала и не опускается ниже")]
        public float deprivedDrowsiness = 40f;
        [Tooltip("Прибавка к пульсу в покое")]
        public float deprivedRestPulse = 15f;
        [Tooltip("Во сколько раз быстрее набирается сон")]
        public float deprivedSleepGain = 1.3f;
        public float deprivedScoreMult = 1.5f;
        [Tooltip("Бонус «На пределе» — уснул после бессонной ночи")]
        public float deprivedBonus = 500f;
        [Tooltip("Микросон: через сколько секунд с открытыми глазами (от–до)")]
        public Vector2 microsleepEvery = new Vector2(12f, 25f);
        [Tooltip("Микросон кончается сам через столько секунд, если не очнуться раньше")]
        public float microsleepMax = 3f;
        [Tooltip("Мерещатся звуки: раз в столько секунд (от–до)")]
        public Vector2 phantomSoundEvery = new Vector2(8f, 18f);
        [Tooltip("Шанс увидеть силуэт, открыв глаза")]
        [Range(0f, 1f)] public float phantomChance = 0.3f;
        [Tooltip("Часы врут: раз в столько секунд (от–до)")]
        public Vector2 clockGlitchEvery = new Vector2(6f, 14f);

        [Header("Управление")]
        public float mouseJitterPx = 2f;
        public float touchJitterPx = 4f;
        public float smoothOpenSwipePx = 80f;
        public float blanketSwipePx = 60f;
        [Tooltip("Клик или касание правее этой доли ширины экрана — посмотреть на часы (и не закрывать глаза)")]
        [Range(0.5f, 0.95f)] public float clockZone = 0.7f;
    }
}
