using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SleepWell
{
    /// <summary>
    /// A "PS1-style" picture (from "Without Tears"): the SleepWell/Retro PS1 shader takes resolution, vertex jitter,
    /// dithering, light and fog from here. Light comes from regular Lights (up to four), but per vertex and without shadows.
    /// Low resolution — via URP Render Scale with Point upscaling; after leaving the game Render Scale
    /// goes back into the asset. On top — a VHS tape (the SleepWell/VHS shader in the renderer's Full Screen Pass).
    /// The game tweaks it through <see cref="Stress"/> (pulse) and <see cref="Glitch"/> (paralysis, the touch).
    /// </summary>
    [ExecuteAlways]
    public class RetroLook : MonoBehaviour
    {
        [Header("Resolution")]
        [Tooltip("Vertical lines. The PS1 had 240")]
        [SerializeField, Range(120, 720)] int lines = 240;
        [Tooltip("Grid the vertices snap to, share of the resolution. Lower — models jitter more")]
        [SerializeField, Range(0.2f, 1f)] float snap = 0.5f;
        [Tooltip("15-bit color with 4×4 dithering")]
        [SerializeField] bool dither = true;
        [SerializeField, Range(0f, 2f)] float ditherStrength = 1f;

        [Header("Light")]
        [Tooltip("Up to four sources. Range and color come from the Light, brightness fades toward the edge of the range. Set by BedroomSceneBuilder")]
        [SerializeField] Light[] lights;
        [SerializeField] Color ambient = new(0.09f, 0.09f, 0.14f);

        /// <summary>Ambient room light; DawnLight raises it toward morning.</summary>
        public Color Ambient { get => ambient; set => ambient = value; }

        [Header("Fog")]
        [SerializeField] Color fogColor = Color.black;
        [Tooltip("From and to which distance (m) the fog thickens")]
        [SerializeField] Vector2 fogRange = new(1.5f, 6f);
        [SerializeField, Range(0f, 1f)] float fogMax = 0.8f;

        [Header("VHS (the SleepWell/VHS shader in the renderer's Full Screen Pass)")]
        [SerializeField, Range(0f, 1f)] float vhs = 1f;
        [Tooltip("Color bleeds horizontally, frame pixels")]
        [SerializeField, Range(0f, 12f)] float chromaBlur = 5f;
        [Tooltip("And lags behind brightness to the right, pixels: calm / pulse at the limit")]
        [SerializeField] Vector2 chromaShift = new(1.5f, 5f);
        [SerializeField, Range(0f, 1.5f)] float saturation = 0.8f;
        [SerializeField, Range(0f, 0.3f)] float grain = 0.07f;
        [Tooltip("Lines jitter horizontally, pixels: calm / pulse at the limit")]
        [SerializeField] Vector2 lineJitter = new(0.4f, 1.6f);
        [Tooltip("Bright halos on edges — the VCR sharpening")]
        [SerializeField, Range(0f, 1f)] float edgeHalo = 0.35f;
        [Tooltip("Head-switching band at the bottom of the frame, share of the height")]
        [SerializeField, Range(0f, 0.08f)] float headSwitch = 0.03f;
        [Tooltip("Tracking glitch: once every this many seconds (from X to Y) a band of noise crawls from bottom to top")]
        [SerializeField] Vector2 trackingEvery = new(15f, 35f);
        [SerializeField] float trackingTime = 1.8f;
        [Tooltip("Tracking band height, share of the frame")]
        [SerializeField, Range(0.02f, 0.3f)] float trackingHeight = 0.08f;

        /// <summary>0…1 — pulse: lines jitter more, color lags further.</summary>
        public float Stress { get; set; }
        /// <summary>0…1 — the tape gets torn by tracking (paralysis, the touch on the leg).</summary>
        public float Glitch { get; set; }

        static readonly int SnapId = Shader.PropertyToID("_RetroSnap");
        static readonly int DitherId = Shader.PropertyToID("_RetroDither");
        static readonly int AmbientId = Shader.PropertyToID("_RetroAmbient");
        static readonly int FogColorId = Shader.PropertyToID("_RetroFogColor");
        static readonly int FogId = Shader.PropertyToID("_RetroFogParams");
        static readonly int CountId = Shader.PropertyToID("_RetroLightCount");
        static readonly int PosId = Shader.PropertyToID("_RetroLightPos");
        static readonly int ColorId = Shader.PropertyToID("_RetroLightColor");
        static readonly int VhsAId = Shader.PropertyToID("_VhsA");
        static readonly int VhsBId = Shader.PropertyToID("_VhsB");
        static readonly int VhsCId = Shader.PropertyToID("_VhsC");
        static readonly int VhsCameraId = Shader.PropertyToID("_VhsCamera");

        readonly Vector4[] lightPos = new Vector4[4];
        readonly Vector4[] lightColor = new Vector4[4];
        UniversalRenderPipelineAsset urp;
        float savedScale = -1f, trackingStart = -100f, nextTracking;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            nextTracking = Time.time + Random.Range(trackingEvery.x, trackingEvery.y);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Shader.SetGlobalFloat(VhsCameraId, 0f);
            RestoreScale();
        }

        // The tape is only in the game view: the Scene view and previews stay clean.
        static void OnBeginCamera(ScriptableRenderContext _, Camera cam) =>
            Shader.SetGlobalFloat(VhsCameraId, cam.cameraType == CameraType.Game ? 1f : 0f);

        void LateUpdate()
        {
            Push();
            PushVhs();
            if (Application.isPlaying) ApplyScale();
        }

        void PushVhs()
        {
            float t = Time.time;
            if (t >= nextTracking)
            {
                trackingStart = t;
                nextTracking = t + trackingTime + Random.Range(trackingEvery.x, trackingEvery.y);
            }
            float age = (t - trackingStart) / Mathf.Max(0.1f, trackingTime);
            float roll = age < 1f ? Mathf.Sin(age * Mathf.PI) : 0f;  // builds up and fades smoothly
            float band = Mathf.Max(roll, Glitch);
            float pos = (age < 1f ? age : Mathf.Repeat(t * 0.75f, 1f)) * 1.2f - 0.1f; // crawls from bottom to top

            float s = Mathf.Clamp01(Stress);
            Shader.SetGlobalVector(VhsAId, new Vector4(vhs, chromaBlur, Mathf.Lerp(chromaShift.x, chromaShift.y, s), saturation));
            Shader.SetGlobalVector(VhsBId, new Vector4(grain, Mathf.Lerp(lineJitter.x, lineJitter.y, s), band, edgeHalo));
            Shader.SetGlobalVector(VhsCId, new Vector4(pos, trackingHeight, t, headSwitch));
        }

        void Push()
        {
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            Shader.SetGlobalVector(SnapId, new Vector4(lines * aspect * snap, lines * snap, 1f, 0f));
            Shader.SetGlobalVector(DitherId, new Vector4(dither ? 1f : 0f, ditherStrength, 0f, 0f));
            Shader.SetGlobalColor(AmbientId, ambient.linear);
            Shader.SetGlobalColor(FogColorId, fogColor.linear);
            Shader.SetGlobalVector(FogId, new Vector4(fogRange.x, fogRange.y, fogMax, 0f));

            int n = 0;
            if (lights != null)
                foreach (var l in lights)
                {
                    if (l == null || !l.isActiveAndEnabled || n == lightPos.Length) continue;
                    var p = l.transform.position;
                    lightPos[n] = new Vector4(p.x, p.y, p.z, Mathf.Max(0.01f, l.range));
                    lightColor[n] = l.color.linear * l.intensity;
                    n++;
                }
            Shader.SetGlobalFloat(CountId, n);
            Shader.SetGlobalVectorArray(PosId, lightPos);
            Shader.SetGlobalVectorArray(ColorId, lightColor);
        }

        void ApplyScale()
        {
            if (urp == null)
            {
                urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (urp == null) return;
                savedScale = urp.renderScale;
            }
            urp.renderScale = Mathf.Clamp(lines / (float)Mathf.Max(1, Screen.height), 0.1f, 1f); // URP doesn't allow less than 0.1
        }

        void RestoreScale()
        {
            if (urp != null && savedScale > 0f) urp.renderScale = savedScale;
            urp = null;
        }
    }
}
