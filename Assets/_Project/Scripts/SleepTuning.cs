using UnityEngine;

namespace SleepWell
{
    // Every number from the concept in one asset. Edits made in Play mode are kept — handy for playtesting.
    [CreateAssetMenu(fileName = "SleepTuning", menuName = "Sleep Well/Sleep Tuning")]
    public class SleepTuning : ScriptableObject
    {
        [Header("Night")]
        [Tooltip("What time the night starts on the clock")]
        public float nightStartHour = 1f;
        [Tooltip("Dawn: not asleep by this hour — a sleepless morning, the next night is sleep-deprived")]
        public float dawnHour = 6f;
        [Tooltip("How many real seconds the night lasts until dawn")]
        public float nightLength = 90f;

        [Header("Sleep, %")]
        public float sleepGainClosed = 5f;
        public float sleepLossOpen = 1.5f;
        [Tooltip("Sleep loss with open eyes by night 10")]
        public float sleepLossOpenNight10 = 1.8f;
        [Tooltip("Balance fix: for the first N seconds of a closure sleep builds more slowly. 0 = as in the concept")]
        public float sleepWarmup = 3f;

        [Header("Pulse, bpm")]
        public float restPulse = 70f;
        public float deathPulse = 180f;
        public float pulseRise = 4f;
        [Tooltip("Increase of the pulse rise rate for every second of keeping the eyes closed")]
        public float pulseRiseAccel = 0.5f;
        public float pulseRisePerNight = 0.2f;
        public float pulseFallOpen = 10f;
        [Tooltip("Slow opening: how many seconds the pulse keeps rising")]
        public float smoothOpenDelay = 1f;

        [Header("Drowsiness, %")]
        public float drowsGain = 6f;
        public float drowsLoss = 3f;
        public float dangerDrowsiness = 60f;
        public float paralysisChanceAtDanger = 0.3f;
        public float paralysisChancePer10 = 0.15f;

        [Header("Sleep paralysis: breathe evenly to break free")]
        [Tooltip("Seconds to break free: a 1 s pause + breaths; 17 s allows one missed breath")]
        public float paralysisTimeLimit = 17f;
        [Tooltip("How many even breaths are needed")]
        public int paralysisBreaths = 3;
        [Tooltip("Pulse rise during paralysis, bpm per second")]
        public float paralysisRise = 2f;
        [Tooltip("Inhale (hold) and exhale (release), s; the breath sound is fitted to them")]
        public float breathIn = 1.6f, breathOut = 2.2f;
        [Tooltip("Seconds after an inhale/exhale switch that don't count — time to react")]
        public float breathGrace = 0.3f;
        [Tooltip("Share of a breath that must match for it to count as even")]
        [Range(0.5f, 1f)] public float breathSyncNeeded = 0.75f;
        [Tooltip("An even breath calms the heart by this much")]
        public float breathGoodPulse = 10f;
        [Tooltip("Lost the rhythm — the heart jumps by this much")]
        public float breathBadPulse = 5f;
        public float paralysisSleepCost = 15f;

        [Header("Finale")]
        [Tooltip("The last night: fall asleep and the game is completed")]
        public int finalNight = 10;
        [Tooltip("In the finale the pulse falls more slowly with open eyes: share of pulseFallOpen")]
        [Range(0.1f, 1f)] public float finalPulseFall = 0.9f;

        [Header("Monster and night events")]
        [Tooltip("The monster lunged at the bed — the heart skips by this much")]
        public float monsterRushScare = 6f;
        [Tooltip("While the hallway is dark, the pulse rises faster with closed eyes by this much per second")]
        public float darkPulseRise = 1.5f;
        [Tooltip("Knocking in the wardrobe (from night 4) while the eyes are closed")]
        public float knockScare = 8f;
        [Tooltip("Opened the eyes when called (from night 6) — and he stands by the bed")]
        public float callScare = 15f;
        [Tooltip("The phone rings (from night 7): so loud his footsteps can't be heard — the monster bus drops to this share")]
        [Range(0f, 1f)] public float phoneMask = 0.2f;
        [Tooltip("The music box plays (from night 8), eyes closed: the pulse rises slower by this much per second")]
        public float musicBoxCalm = 1.5f;
        [Tooltip("The bedroom door opens by itself (from night 9) while the eyes are closed")]
        public float doorScare = 6f;

        [Header("Blanket")]
        public float legOutMin = 6f;
        public float legOutMax = 10f;
        public float legOutPulseBonus = 2f;
        public float legTouchDelay = 5f;
        public float legTouchPulse = 10f;
        public float blanketFixSleepCost = 5f;

        [Header("Multiplier")]
        public float multStep = 0.5f;
        public float multStepInterval = 2f;
        public float multMax = 5f;

        [Header("Score")]
        public float pointsPerSleepPercent = 10f;
        public float asleepPoints = 500f;
        public float speedBonusMax = 500f;
        [Tooltip("Full speed bonus at x seconds into the night, zero at y. Can't fall asleep faster than ~35 s: in one closure the pulse won't let you gather more than ~60 % sleep")]
        public Vector2 speedBonusWindow = new Vector2(35f, 70f);
        public float noParalysisBonus = 250f;
        public float braveBonus = 200f;
        public float edgePulse = 160f;
        [Tooltip("Closed the eyes with the pulse above edgePulse, held on for edgeMinClosed and opened them alive. Once per night. Must be worth the risk — comparable to the sleep points")]
        public float edgeBonus = 500f;
        [Tooltip("How many seconds the eyes must stay shut after closing them on the edge for the bonus to count (otherwise it gets farmed with taps)")]
        public float edgeMinClosed = 2f;

        [Header("Sleep deprivation (the night after a sleepless night)")]
        [Tooltip("Drowsiness from the very start, and it never drops below this")]
        public float deprivedDrowsiness = 40f;
        [Tooltip("Added to the resting pulse")]
        public float deprivedRestPulse = 15f;
        [Tooltip("How many times faster sleep builds")]
        public float deprivedSleepGain = 1.1f;
        public float deprivedScoreMult = 1.5f;
        [Tooltip("\"On the edge\" bonus — fell asleep after a sleepless night")]
        public float deprivedBonus = 500f;
        [Tooltip("Microsleep: after how many seconds with open eyes (from–to)")]
        public Vector2 microsleepEvery = new Vector2(12f, 25f);
        [Tooltip("A microsleep ends by itself after this many seconds unless you wake up earlier")]
        public float microsleepMax = 3f;
        [Tooltip("Phantom sounds: once every this many seconds (from–to)")]
        public Vector2 phantomSoundEvery = new Vector2(8f, 18f);
        [Tooltip("Chance to see a silhouette when opening the eyes")]
        [Range(0f, 1f)] public float phantomChance = 0.3f;
        [Tooltip("The clock lies: once every this many seconds (from–to)")]
        public Vector2 clockGlitchEvery = new Vector2(6f, 14f);

        [Header("Controls")]
        public float mouseJitterPx = 2f;
        public float touchJitterPx = 4f;
        public float smoothOpenSwipePx = 80f;
        public float blanketSwipePx = 60f;
        [Tooltip("A click or tap to the right of this share of the screen width looks at the clock (and doesn't close the eyes)")]
        [Range(0.5f, 0.95f)] public float clockZone = 0.7f;
    }
}
