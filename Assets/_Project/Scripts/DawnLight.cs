using UnityEngine;

namespace SleepWell
{
    // К утру в комнате светлеет: луна в окне сменяется серым рассветом, окно и общий свет становятся ярче.
    // Ведёт NightController.NightProgress; новая ночь — снова темно.
    public class DawnLight : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] RetroLook look;
        [SerializeField] Light moon;
        [SerializeField] Renderer windowGlass;
        [Tooltip("С какой доли ночи начинает светать")]
        [SerializeField, Range(0f, 1f)] float dawnStart = 0.45f;
        [SerializeField] Color dawnLightColor = new(0.85f, 0.82f, 0.88f);
        [SerializeField] float dawnIntensity = 4.5f;
        [SerializeField] float dawnRange = 8f;
        [SerializeField] Color dawnAmbient = new(0.3f, 0.3f, 0.35f);
        [SerializeField] Color dawnWindow = new(0.78f, 0.76f, 0.84f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Color moonColor, ambient, windowColor;
        float moonIntensity, moonRange;
        MaterialPropertyBlock block;

        /// <summary>0 — ночь, 1 — рассвет.</summary>
        public float Dawn { get; private set; }

        void Start()
        {
            moonColor = moon.color;
            moonIntensity = moon.intensity;
            moonRange = moon.range;
            ambient = look.Ambient;
            windowColor = windowGlass.sharedMaterial.GetColor(BaseColorId);
            block = new MaterialPropertyBlock();  // не трогаем сам материал: правки в Play mode записались бы в ассет
        }

        void Update()
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dawnStart, 1f, night.NightProgress));
            Dawn = t;
            moon.color = Color.Lerp(moonColor, dawnLightColor, t);
            moon.intensity = Mathf.Lerp(moonIntensity, dawnIntensity, t);
            moon.range = Mathf.Lerp(moonRange, dawnRange, t);
            look.Ambient = Color.Lerp(ambient, dawnAmbient, t);
            windowGlass.GetPropertyBlock(block);
            block.SetColor(BaseColorId, Color.Lerp(windowColor, dawnWindow, t));
            windowGlass.SetPropertyBlock(block);
        }

        void OnDisable()
        {
            if (look != null) look.Ambient = ambient;
        }
    }
}
