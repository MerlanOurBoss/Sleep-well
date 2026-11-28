using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SleepWell
{
    /// <summary>
    /// Картинка «как на PS1» (из «Без слёз»): шейдер SleepWell/Retro PS1 берёт отсюда разрешение, дрожание
    /// вершин, дизеринг, свет и туман. Свет — из обычных Light (до четырёх), но по вершинам и без теней.
    /// Низкое разрешение — через Render Scale URP с растяжкой Point; после выхода из игры Render Scale
    /// возвращается в ассет. Поверх — кассета VHS (шейдер SleepWell/VHS в Full Screen Pass рендерера).
    /// Игра подкручивает её через <see cref="Stress"/> (пульс) и <see cref="Glitch"/> (паралич, касание).
    /// </summary>
    [ExecuteAlways]
    public class RetroLook : MonoBehaviour
    {
        [Header("Разрешение")]
        [Tooltip("Строк по вертикали. У PS1 — 240")]
        [SerializeField, Range(120, 720)] int lines = 240;
        [Tooltip("Сетка, к которой прилипают вершины, доля от разрешения. Меньше — модели дрожат сильнее")]
        [SerializeField, Range(0.2f, 1f)] float snap = 0.5f;
        [Tooltip("15-битный цвет с дизерингом 4×4")]
        [SerializeField] bool dither = true;
        [SerializeField, Range(0f, 2f)] float ditherStrength = 1f;

        [Header("Свет")]
        [Tooltip("До четырёх источников. Радиус и цвет — из Light, яркость гаснет к краю радиуса. Задаёт BedroomSceneBuilder")]
        [SerializeField] Light[] lights;
        [SerializeField] Color ambient = new(0.09f, 0.09f, 0.14f);

        /// <summary>Общий свет комнаты; к утру его поднимает DawnLight.</summary>
        public Color Ambient { get => ambient; set => ambient = value; }

        [Header("Туман")]
        [SerializeField] Color fogColor = Color.black;
        [Tooltip("С какого и до какого расстояния (м) сгущается туман")]
        [SerializeField] Vector2 fogRange = new(1.5f, 6f);
        [SerializeField, Range(0f, 1f)] float fogMax = 0.8f;

        [Header("VHS (шейдер SleepWell/VHS в Full Screen Pass рендерера)")]
        [SerializeField, Range(0f, 1f)] float vhs = 1f;
        [Tooltip("Цвет расплывается по горизонтали, пикселей кадра")]
        [SerializeField, Range(0f, 12f)] float chromaBlur = 5f;
        [Tooltip("И отстаёт от яркости вправо, пикселей: спокойно / пульс на пределе")]
        [SerializeField] Vector2 chromaShift = new(1.5f, 5f);
        [SerializeField, Range(0f, 1.5f)] float saturation = 0.8f;
        [SerializeField, Range(0f, 0.3f)] float grain = 0.07f;
        [Tooltip("Строки дрожат по горизонтали, пикселей: спокойно / пульс на пределе")]
        [SerializeField] Vector2 lineJitter = new(0.4f, 1.6f);
        [Tooltip("Светлые ореолы на краях — подчёркивание резкости в видеомагнитофоне")]
        [SerializeField, Range(0f, 1f)] float edgeHalo = 0.35f;
        [Tooltip("Полоса переключения головок внизу кадра, доля высоты")]
        [SerializeField, Range(0f, 0.08f)] float headSwitch = 0.03f;
        [Tooltip("Срыв трекинга: раз в столько секунд (от X до Y) снизу вверх проползает полоса помех")]
        [SerializeField] Vector2 trackingEvery = new(15f, 35f);
        [SerializeField] float trackingTime = 1.8f;
        [Tooltip("Высота полосы трекинга, доля кадра")]
        [SerializeField, Range(0.02f, 0.3f)] float trackingHeight = 0.08f;

        /// <summary>0…1 — пульс: строки дрожат сильнее, цвет отстаёт дальше.</summary>
        public float Stress { get; set; }
        /// <summary>0…1 — кассету рвёт трекингом (паралич, касание ноги).</summary>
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

        // Кассета — только в кадре игры: окно сцены и превью остаются чистыми.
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
            float roll = age < 1f ? Mathf.Sin(age * Mathf.PI) : 0f;  // плавно нарастает и уходит
            float band = Mathf.Max(roll, Glitch);
            float pos = (age < 1f ? age : Mathf.Repeat(t * 0.75f, 1f)) * 1.2f - 0.1f; // ползёт снизу вверх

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
            urp.renderScale = Mathf.Clamp(lines / (float)Mathf.Max(1, Screen.height), 0.1f, 1f); // меньше 0.1 URP не даёт
        }

        void RestoreScale()
        {
            if (urp != null && savedScale > 0f) urp.renderScale = savedScale;
            urp = null;
        }
    }
}
