using UnityEngine;
using UnityEngine.InputSystem;

namespace SleepWell
{
    // PC: hold Space — eyes closed, release — sharp, Shift+release — slow, S — blanket, don't touch the mouse.
    //     Hold a mouse button on the right side of the screen or C — look at the clock while held.
    // Phone: hold a finger without moving it, slide up and release — slow, swipe down with a second finger — blanket.
    //     Hold a finger on the right side of the screen — look at the clock; such a touch doesn't close the eyes.
    // Sleep paralysis: hold (Space, a finger anywhere) — inhale, release — exhale.
    public class SleepInput : MonoBehaviour
    {
        [SerializeField] SleepTuning tuning;

        public bool Held { get; private set; }
        public bool Moving { get; private set; }
        public bool Released { get; private set; }
        public bool ReleasedSmooth { get; private set; }
        public bool Blanket { get; private set; }
        public bool Tap { get; private set; }
        /// <summary>C, a mouse button or a finger pressed in the clock zone (right side of the screen) is held — look at the clock while held.</summary>
        public bool ClockHeld { get; private set; }
        /// <summary>Inhale in sleep paralysis: Space or a finger anywhere except interface buttons (the clock isn't needed in paralysis).</summary>
        public bool BreathHeld { get; private set; }

        /// <summary>Whether an interface button or slider is under a screen point (set by GameUI). Such presses go to the interface, not the game.</summary>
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
                // A touch in the clock zone is only a glance at the clock, on an interface button — only the interface:
                // such touches neither close nor open the eyes.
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
