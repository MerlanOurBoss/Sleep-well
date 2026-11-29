using UnityEngine;
using UnityEngine.InputSystem;

namespace SleepWell
{
    // ПК: пробел держать — глаза закрыты, отпустить — резко, Shift+отпустить — плавно, S — одеяло, мышь не трогать.
    //     Зажать кнопку мыши в правой части экрана или C — смотреть на часы, пока держишь.
    // Телефон: держать палец не сдвигая, сдвинуть вверх и отпустить — плавно, свайп вторым пальцем вниз — одеяло.
    //     Держать палец в правой части экрана — смотреть на часы; такое касание глаза не закрывает.
    // Сонный паралич: держать (пробел, палец где угодно) — вдох, отпустить — выдох.
    public class SleepInput : MonoBehaviour
    {
        [SerializeField] SleepTuning tuning;

        public bool Held { get; private set; }
        public bool Moving { get; private set; }
        public bool Released { get; private set; }
        public bool ReleasedSmooth { get; private set; }
        public bool Blanket { get; private set; }
        public bool Tap { get; private set; }
        /// <summary>Зажаты C, кнопка мыши или палец, нажатые в зоне часов (правая часть экрана) — смотреть на часы, пока держишь.</summary>
        public bool ClockHeld { get; private set; }
        /// <summary>Вдох в сонном параличе: пробел или палец где угодно, кроме кнопок интерфейса (часы в параличе не нужны).</summary>
        public bool BreathHeld { get; private set; }

        /// <summary>Есть ли под точкой экрана кнопка или ползунок интерфейса (задаёт GameUI). Такие нажатия — интерфейсу, не игре.</summary>
        public static System.Func<Vector2, bool> PointerOverUi;

        bool touchSmooth, touchForClock, touchForUi, mouseForClock;

        bool InClockZone(Vector2 screenPos) => screenPos.x >= tuning.clockZone * Screen.width;
        static bool OverUi(Vector2 screenPos) => PointerOverUi != null && PointerOverUi(screenPos);

        void Update()
        {
            Moving = Released = ReleasedSmooth = Blanket = Tap = ClockHeld = false;
            bool held = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                held |= kb.spaceKey.isPressed;
                Tap |= kb.spaceKey.wasPressedThisFrame;
                Blanket |= kb.sKey.wasPressedThisFrame;
                ClockHeld = kb.cKey.isPressed;
                if (kb.spaceKey.wasReleasedThisFrame)
                {
                    Released = true;
                    ReleasedSmooth = kb.shiftKey.isPressed;
                }
                var mouse = Mouse.current;
                if (kb.spaceKey.isPressed && mouse != null && mouse.delta.ReadValue().magnitude > tuning.mouseJitterPx)
                    Moving = true;
            }

            var m = Mouse.current;
            if (m != null)
            {
                Vector2 pos = m.position.ReadValue();
                if (m.leftButton.wasPressedThisFrame) mouseForClock = !OverUi(pos) && InClockZone(pos);
                ClockHeld |= mouseForClock && m.leftButton.isPressed;
            }

            var ts = Touchscreen.current;
            if (ts != null)
            {
                var p = ts.primaryTouch;
                if (p.press.wasPressedThisFrame)
                {
                    touchSmooth = false;
                    touchForUi = OverUi(p.position.ReadValue());
                    touchForClock = !touchForUi && InClockZone(p.position.ReadValue());
                    Tap = !touchForUi;
                }
                // Касание в зоне часов — только взгляд на часы, по кнопке интерфейса — только интерфейс:
                // глаза такие касания не закрывают и не открывают.
                bool forGame = !touchForClock && !touchForUi;
                ClockHeld |= touchForClock && p.press.isPressed;
                if (p.press.isPressed && forGame)
                {
                    held = true;
                    Vector2 fromStart = p.position.ReadValue() - p.startPosition.ReadValue();
                    if (fromStart.y > tuning.smoothOpenSwipePx) touchSmooth = true;
                    else if (p.delta.ReadValue().magnitude > tuning.touchJitterPx) Moving = true;
                }
                if (p.press.wasReleasedThisFrame && forGame)
                {
                    Released = true;
                    ReleasedSmooth = touchSmooth;
                }

                int primaryId = p.touchId.ReadValue();
                foreach (var t in ts.touches)
                {
                    if (!t.press.wasReleasedThisFrame || t.touchId.ReadValue() == primaryId) continue;
                    if (t.position.ReadValue().y - t.startPosition.ReadValue().y < -tuning.blanketSwipePx)
                        Blanket = true;
                }
            }

            Held = held;
            BreathHeld = (kb != null && kb.spaceKey.isPressed) || (ts != null && ts.primaryTouch.press.isPressed && !touchForUi);
        }
    }
}
