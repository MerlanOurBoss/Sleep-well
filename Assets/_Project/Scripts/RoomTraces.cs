using UnityEngine;

namespace SleepWell
{
    // Morning traces: from night 2 the room is slightly not the same as yesterday when the night starts — the door is ajar, the wardrobe door
    // is wide open, the chair with the coat stands closer to the bed, the ceiling lamp sways without wind. Nothing happens — it's just
    // creepy. One change per night (not the same as yesterday); in the finale — all at once. On night 9+ NightEvents opens the door.
    // Models rotate around their hinges: the FBX pivot is at the room origin, so we rotate around a point.
    public class RoomTraces : MonoBehaviour
    {
        enum Trace { DoorAjar, WardrobeOpen, ChairCloser, LampSway }

        [SerializeField] NightController night;
        [SerializeField] Transform door, wardrobeDoor, chair, coat, lamp;
        [Tooltip("Hinges and mount points (world): the door, the wardrobe door, the ceiling lamp mount")]
        [SerializeField] Vector3 doorHinge = new(-1.96f, 0f, 0.96f), wardrobeHinge = new(1.39f, 0f, 1.29f), lampMount = new(0f, 2.6f, 0.3f);
        [Tooltip("How far the door is ajar in the morning and how far the chair is moved")]
        [SerializeField] float doorAjar = 25f, wardrobeOpen = 105f;
        [SerializeField] Vector3 chairShift = new(0.45f, 0f, -0.55f);
        [SerializeField] float chairTurn = 25f;

        struct Pose { public Vector3 pos; public Quaternion rot; }
        Pose doorPose, wardrobePose, chairPose, coatPose, lampPose;
        float doorAngle, doorTarget, lampSwing, wardrobeCreakIn = -1f;
        int lastTrace = -1;
        AudioSource wardrobeSound;
        AudioClip creak;

        void Awake()
        {
            // the wardrobe door, opened by nightfall, creaks a second later — the eye goes there by itself
            creak = ProceduralAudio.Creak(2);
            wardrobeSound = SoundEmitter.Create(null, "Audio_WardrobeDoor", wardrobeHinge + new Vector3(-0.1f, 1.1f, -0.3f), Bus.Room, spatial: true, minDistance: 0.5f);
            wardrobeSound.transform.SetParent(transform, true);
            doorPose = Save(door);
            wardrobePose = Save(wardrobeDoor);
            chairPose = Save(chair);
            coatPose = Save(coat);
            lampPose = Save(lamp);
        }

        void OnEnable() => night.NightStarted += OnNightStarted;
        void OnDisable() => night.NightStarted -= OnNightStarted;

        static Pose Save(Transform t) => new() { pos = t.position, rot = t.rotation };

        static void Turn(Transform t, Pose from, Vector3 pivot, Quaternion q)
        {
            t.SetPositionAndRotation(pivot + q * (from.pos - pivot), q * from.rot);
        }

        void OnNightStarted()
        {
            // yesterday's changes go back
            doorAngle = doorTarget = 0f;
            lampSwing = 0f;
            wardrobeCreakIn = -1f;
            Turn(door, doorPose, doorHinge, Quaternion.identity);
            Turn(wardrobeDoor, wardrobePose, wardrobeHinge, Quaternion.identity);
            chair.SetPositionAndRotation(chairPose.pos, chairPose.rot);
            coat.SetPositionAndRotation(coatPose.pos, coatPose.rot);
            lamp.SetPositionAndRotation(lampPose.pos, lampPose.rot);

            if (night.Tutorial || night.Night < 2) return;
            if (night.FinalNight)
            {
                for (int i = 0; i < 4; i++) Apply((Trace)i);
                return;
            }
            int pick = Random.Range(0, 4);
            if (pick == lastTrace) pick = (pick + 1 + Random.Range(0, 3)) % 4;
            lastTrace = pick;
            Apply((Trace)pick);
        }

        void Apply(Trace trace)
        {
            switch (trace)
            {
                case Trace.DoorAjar: doorAngle = doorTarget = doorAjar; break;
                case Trace.WardrobeOpen:
                    Turn(wardrobeDoor, wardrobePose, wardrobeHinge, Quaternion.Euler(0f, wardrobeOpen, 0f));
                    wardrobeCreakIn = 1.2f;
                    break;
                case Trace.ChairCloser:
                    var q = Quaternion.Euler(0f, chairTurn, 0f);
                    Vector3 c = chairPose.pos + chairShift;   // turn the chair with the coat around the middle of the chair
                    chair.SetPositionAndRotation(c, q * chairPose.rot);
                    coat.SetPositionAndRotation(c + q * (coatPose.pos - chairPose.pos), q * coatPose.rot);
                    break;
                case Trace.LampSway: lampSwing = 1f; break;
            }
        }

        /// <summary>The bedroom door slowly opens by itself (a night event).</summary>
        public void OpenDoor(float angle) => doorTarget = angle;

        void Update()
        {
            if (wardrobeCreakIn > 0f && (wardrobeCreakIn -= Time.deltaTime) <= 0f)
            {
                wardrobeSound.pitch = 0.7f;
                wardrobeSound.PlayOneShot(creak, 0.8f);
            }

            doorAngle = Mathf.MoveTowards(doorAngle, doorTarget, 18f * Time.deltaTime);   // 70° — about 4 s
            Turn(door, doorPose, doorHinge, Quaternion.Euler(0f, doorAngle, 0f));

            if (lampSwing > 0f)
            {
                // sways and fades over ~40 s — as if just bumped
                lampSwing = Mathf.MoveTowards(lampSwing, 0.15f, Time.deltaTime / 40f);
                float a = 7f * lampSwing * Mathf.Sin(Time.time * 1.9f);
                Turn(lamp, lampPose, lampMount, Quaternion.Euler(a, 0f, a * 0.4f));
            }
        }
    }
}
