using UnityEngine;

namespace SleepWell
{
    // Turn the head to the clock on the nightstand with open eyes: while C, a mouse button or a finger on the right side
    // of the screen is held; release — the head turns back. Close the eyes — the head settles straight by itself.
    // Only the turn is computed here; PrototypeView applies it to the camera in LateUpdate (together with the pulse tremor).
    public class HeadTurn : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] SleepInput input;
        [SerializeField] Transform head;
        [Tooltip("What to look at — the clock display")]
        [SerializeField] Transform clock;
        [SerializeField] float turnTime = 0.45f;
        [Tooltip("Field of view while peering at the clock: otherwise the digits can't be read at 240 lines")]
        [SerializeField] float clockFov = 28f;

        public bool LookingAtClock { get; private set; }
        /// <summary>Current head turn (without tremor).</summary>
        public Quaternion Look { get; private set; }
        /// <summary>Current field of view: narrows while looking at the clock.</summary>
        public float FieldOfView { get; private set; }

        Quaternion straight, toClock;
        float t, normalFov;

        void Awake()
        {
            straight = head.localRotation;
            normalFov = head.GetComponent<Camera>().fieldOfView;
            FieldOfView = normalFov;
            Vector3 dir = clock.position - head.position;
            toClock = Quaternion.LookRotation(dir, Vector3.up);
            Look = straight;
        }

        void Update()
        {
            LookingAtClock = night.State == NightState.EyesOpen && input.ClockHeld;

            t = Mathf.MoveTowards(t, LookingAtClock ? 1f : 0f, Time.deltaTime / turnTime);
            float s = t * t * (3 - 2 * t);
            Look = Quaternion.Slerp(straight, toClock, s);
            FieldOfView = Mathf.Lerp(normalFov, clockFov, s);
        }
    }
}
