using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SleepWell
{
    /// <summary>
    /// Обучающая ночь (ночь 0): по шагу за раз, следующий — когда игрок сделал то, о чём просили.
    /// Закрыть глаза → почувствовать сон и сердце → открыть → снова закрыть → открыть плавно →
    /// поправить одеяло → посмотреть на часы → уснуть. Смерти и паралича в этой ночи нет (NightController.Tutorial).
    /// Текст — в плашке tutorialLabel; на телефоне — варианты строк с суффиксом Touch.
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
                case Step.Hold:   // сон копится, сердце бьётся громче — пора открывать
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
                    else if (s == NightState.EyesOpen) step = Step.CloseAgain;   // открыл резко — ещё раз
                    break;
                case Step.Blanket:
                    if (!night.LegOut) step = Step.Clock;
                    break;
                case Step.Clock:
                    clockTime = head != null && head.LookingAtClock ? clockTime + dt : 0f;
                    if (clockTime > 1f) step = Step.Sleep;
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
