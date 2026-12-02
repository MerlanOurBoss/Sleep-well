using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SleepWell
{
    /// <summary>
    /// The tutorial night (night 0): one step at a time, the next one when the player has done what was asked.
    /// Close the eyes → feel the sleep and the heart → open → close again → open slowly →
    /// fix the blanket → look at the clock → fall asleep. No death and no paralysis this night (NightController.Tutorial).
    /// Before the "fall asleep" step sleep stops short of 100 % (NightController.TutorialSleepAllowed) — the tutorial can't be finished by accident.
    /// The text is in the tutorialLabel banner; on a phone — string variants with the Touch suffix.
    /// </summary>
    public sealed class TutorialGuide
    {
        enum Step { Close, Hold, Open, CloseAgain, Smooth, Blanket, Clock, Sleep }

        readonly NightController night;
        readonly HeadTurn head;
        readonly Label label;
        Step step;
        float clockTime;

        public TutorialGuide(NightController night, HeadTurn head, Label label)
        {
            this.night = night;
            this.head = head;
            this.label = label;
        }

        public void Begin()
        {
            step = Step.Close;
            clockTime = 0f;
        }

        static bool TouchOnly => Touchscreen.current != null && Keyboard.current == null;

        static string Text(string key) => UiText.Get(TouchOnly && UiText.Has(key + "Touch") ? key + "Touch" : key);

        public void Tick(float dt)
        {
            bool on = night.Tutorial && night.State != NightState.Idle && night.State != NightState.Morning;
            label.EnableInClassList("hidden", !on);
            if (!on) return;

            var s = night.State;
            switch (step)
            {
                case Step.Close:
                    if (s == NightState.EyesClosed) step = Step.Hold;
                    break;
                case Step.Hold:   // sleep builds up, the heart beats louder — time to open
                    if (s != NightState.EyesClosed) step = Step.Close;
                    else if (night.Sleep >= 20f || night.Pulse >= 135f) step = Step.Open;
                    break;
                case Step.Open:
                    if (s == NightState.EyesOpen) step = Step.CloseAgain;
                    break;
                case Step.CloseAgain:
                    if (s == NightState.EyesClosed && night.StateTime > 3f) step = Step.Smooth;
                    break;
                case Step.Smooth:
                    if (s == NightState.Opening) { step = Step.Blanket; night.ForceLegOut(); }
                    else if (s == NightState.EyesOpen) step = Step.CloseAgain;   // opened sharply — once more
                    break;
                case Step.Blanket:
                    if (!night.LegOut) step = Step.Clock;
                    break;
                case Step.Clock:
                    clockTime = head != null && head.LookingAtClock ? clockTime + dt : 0f;
                    if (clockTime > 1f) { step = Step.Sleep; night.TutorialSleepAllowed = true; }
                    break;
            }

            string text = Text(step switch
            {
                Step.Close => "tutClose",
                Step.Hold => "tutHold",
                Step.Open => "tutOpen",
                Step.CloseAgain => "tutCloseAgain",
                Step.Smooth => "tutSmooth",
                Step.Blanket => "tutBlanket",
                Step.Clock => "tutClock",
                _ => "tutSleep",
            });
            if (label.text != text) label.text = text;
        }
    }
}
