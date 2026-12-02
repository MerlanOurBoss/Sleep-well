using UnityEngine;

namespace SleepWell
{
    // Toward morning the room gets lighter: the moon in the window gives way to a grey dawn, the ambient light gets brighter,
    // the sky outside turns grey and the windows in the building across go dark (the Window View shader, the _Dawn parameter).
    // Driven by NightController.NightProgress; a new night — dark again.
    public class DawnLight : MonoBehaviour
    {
        [SerializeField] NightController night;
        [SerializeField] RetroLook look;
        [SerializeField] Light moon;
        [SerializeField] Renderer windowGlass;
        [Tooltip("At which share of the night dawn starts")]
        [SerializeField, Range(0f, 1f)] float dawnStart = 0.45f;
        [SerializeField] Color dawnLightColor = new(0.85f, 0.82f, 0.88f);
        [SerializeField] float dawnIntensity = 4.5f;
        [SerializeField] float dawnRange = 8f;
        [SerializeField] Color dawnAmbient = new(0.3f, 0.3f, 0.35f);

        static readonly int DawnId = Shader.PropertyToID("_Dawn");

        Color moonColor, ambient;
        float moonIntensity, moonRange;
        MaterialPropertyBlock block;

        /// <summary>0 — night, 1 — dawn.</summary>
        public float Dawn { get; private set; }

        void Start()
        {
            moonColor = moon.color;
            moonIntensity = moon.intensity;
            moonRange = moon.range;
            ambient = look.Ambient;
            block = new MaterialPropertyBlock();  // don't touch the material itself: Play mode edits would be written into the asset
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
            block.SetFloat(DawnId, t);
            windowGlass.SetPropertyBlock(block);
        }

        void OnDisable()
        {
            if (look != null) look.Ambient = ambient;
        }
    }
}
