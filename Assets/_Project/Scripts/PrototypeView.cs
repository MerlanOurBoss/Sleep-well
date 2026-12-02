using UnityEngine;
using UnityEngine.InputSystem;

namespace SleepWell
{
    // The player's camera and "body": head turn (HeadTurn) and pulse tremor, the leg sticking out, the VHS tape
    // that gets nervous along with the player. Everything drawn over the frame lives in GameUI (UI Toolkit).
    // Debug (editor and Development Build): H — bars (accessibility mode), X — the monster through the eyelids.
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
            night.Died += Kick;          // death — the tape tears along with the scream
            night.ParalysisEscaped += Kick;   // broke out of paralysis — he vanishes in a tracking glitch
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
            // Debug — editor and Development Build only (isDebugBuild is true in both):
            // X in a release would be a cheat (the monster through the eyelids).
            var kb = Debug.isDebugBuild ? Keyboard.current : null;
            if (kb != null && kb.hKey.wasPressedThisFrame) GameSettings.Bars = !GameSettings.Bars;
            if (kb != null && kb.xKey.wasPressedThisFrame) monster.Xray = !monster.Xray;

            float dt = Time.deltaTime;
            glitchKick = Mathf.MoveTowards(glitchKick, 0, dt * 1.5f);
            leg.SetActive(night.LegOut);

            // The tape gets nervous with the player: pulse — line jitter, paralysis and the touch — a tracking glitch.
            if (look != null)
            {
                look.Stress = Fear;
                // light interference in paralysis: the black silhouette over you must not drown in noise
                look.Glitch = Mathf.Max(glitchKick, night.State == NightState.Paralysis ? 0.12f : 0f);
            }

            // Camera shake from the pulse; in paralysis the body and the camera freeze.
            float amp = night.State == NightState.Paralysis ? 0 : Fear * Fear * 1.5f;
            float t = Time.time * 7f;
            shake = Quaternion.Euler((Mathf.PerlinNoise(t, 0) - 0.5f) * 2 * amp, (Mathf.PerlinNoise(0, t) - 0.5f) * 2 * amp, 0);
        }

        // HeadTurn computes the head turn in Update; we place the camera after all Updates.
        void LateUpdate()
        {
            cam.transform.localRotation = head.Look * shake;
            cam.fieldOfView = head.FieldOfView;
        }
    }
}
