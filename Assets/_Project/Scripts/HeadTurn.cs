using UnityEngine;

namespace SleepWell
{
    // Повернуть голову к часам на тумбочке при открытых глазах: пока держишь C, кнопку мыши или палец в правой части
    // экрана; отпустил — голова возвращается. Закрыл глаза — голова сама ложится прямо.
    // Здесь только считается поворот; на камеру его кладёт PrototypeView в LateUpdate (вместе с дрожью от пульса).
    public class HeadTurn : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] SleepInput input;
        [SerializeField] Transform head;
        [Tooltip("На что смотреть — табло часов")]
        [SerializeField] Transform clock;
        [SerializeField] float turnTime = 0.45f;
        [Tooltip("Угол обзора, когда всматриваешься в часы: на 240 строках цифры иначе не прочесть")]
        [SerializeField] float clockFov = 28f;

        public bool LookingAtClock { get; private set; }
        /// <summary>Поворот головы сейчас (без дрожи).</summary>
        public Quaternion Look { get; private set; }
        /// <summary>Угол обзора сейчас: сужается, пока смотришь на часы.</summary>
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
