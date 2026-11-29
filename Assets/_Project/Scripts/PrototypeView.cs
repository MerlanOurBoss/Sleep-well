using UnityEngine;
using UnityEngine.InputSystem;

namespace SleepWell
{
    // Камера и «тело» игрока: поворот головы (HeadTurn) и дрожь от пульса, высунутая нога, кассета VHS,
    // которая нервничает вместе с игроком. Всё, что рисуется поверх кадра, — в GameUI (UI Toolkit).
    // Отладка: H — шкалы (режим доступности), X — монстр сквозь веки.
    public class PrototypeView : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] Monster monster;
        [SerializeField] Camera cam;
        [SerializeField] GameObject leg;
        [SerializeField] RetroLook look;
        [SerializeField] HeadTurn head;

        Quaternion shake = Quaternion.identity;
        float glitchKick;

        void OnEnable()
        {
            night.LegTouched += Kick;
            night.ParalysisStarted += Kick;
            night.Died += Kick;          // смерть — срыв кассеты вместе с криком
            night.ParalysisEscaped += Kick;   // вырвался из паралича — он пропадает в срыве трекинга
        }

        void OnDisable()
        {
            night.LegTouched -= Kick;
            night.ParalysisStarted -= Kick;
            night.Died -= Kick;
            night.ParalysisEscaped -= Kick;
        }

        void Kick() => glitchKick = 1;

        float Fear => Mathf.InverseLerp(night.Tuning.restPulse, night.Tuning.deathPulse, night.Pulse);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) GameSettings.Bars = !GameSettings.Bars;
            if (kb != null && kb.xKey.wasPressedThisFrame) monster.Xray = !monster.Xray;

            float dt = Time.deltaTime;
            glitchKick = Mathf.MoveTowards(glitchKick, 0, dt * 1.5f);
            leg.SetActive(night.LegOut);

            // Кассета нервничает вместе с игроком: пульс — дрожь строк, паралич и касание — срыв трекинга.
            if (look != null)
            {
                look.Stress = Fear;
                // в параличе помехи слабые: чёрный силуэт над тобой не должен тонуть в шуме
                look.Glitch = Mathf.Max(glitchKick, night.State == NightState.Paralysis ? 0.12f : 0f);
            }

            // Дрожание камеры от пульса; в параличе тело и камера замирают.
            float amp = night.State == NightState.Paralysis ? 0 : Fear * Fear * 1.5f;
            float t = Time.time * 7f;
            shake = Quaternion.Euler((Mathf.PerlinNoise(t, 0) - 0.5f) * 2 * amp, (Mathf.PerlinNoise(0, t) - 0.5f) * 2 * amp, 0);
        }

        // Поворот головы считает HeadTurn в Update; камеру ставим после всех Update.
        void LateUpdate()
        {
            cam.transform.localRotation = head.Look * shake;
            cam.fieldOfView = head.FieldOfView;
        }
    }
}
