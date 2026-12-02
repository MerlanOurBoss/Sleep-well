using UnityEngine;

namespace SleepWell
{
    // Moonlight through the window. The Retro PS1 shader lights without shadows, so we draw "light through the window" ourselves:
    //   • the patch — on the bed, the floor, the creature it is bright only where the moon is visible through the glass (by the window panes,
    //     with the mullion shadow between them). Retro PS1 computes it per pixel, the _RetroWindow* parameters are set here;
    //   • the shafts — a transparent prism per pane, from the window down to the bed (the Light Shaft shader), fading toward the end.
    // Both go away toward dawn (DawnLight.Dawn). The moon itself is Moonlight by the glass: it lights the whole room.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WindowLight : MonoBehaviour
    {
        [SerializeField] DawnLight dawn;
        [Tooltip("Window panes (world): x — left to right, y — bottom to top; as in Art/blender/bedroom.py (window, transom, vent panes)")]
        [SerializeField] Rect[] panes =
        {
            Rect.MinMaxRect(-0.35f, 1.0f, 0.175f, 1.68f), Rect.MinMaxRect(0.225f, 1.0f, 0.75f, 1.68f),
            Rect.MinMaxRect(-0.35f, 1.73f, 0.175f, 2.0f), Rect.MinMaxRect(0.225f, 1.73f, 0.75f, 2.0f),
        };
        [Tooltip("Where the glass is along the room depth (z)")]
        [SerializeField] float glassZ = 2.53f;
        [Tooltip("Where the moonlight goes: from the window inward, down and slightly left — the moon is at the top right of the window. " +
                 "Chosen so the window patch lands on the blanket in front of the camera")]
        [SerializeField] Vector3 direction = new(-0.15f, -0.33f, -1f);
        [Tooltip("Shaft length, m: they fade toward the end")]
        [SerializeField] float length = 3.2f;
        [Tooltip("Shafts in the air at night: color and brightness")]
        [SerializeField, ColorUsage(false, true)] Color shaftColor = new(0.09f, 0.115f, 0.21f);
        [Tooltip("The window patch on the bed and floor at night: color and brightness")]
        [SerializeField, ColorUsage(false, true)] Color patchColor = new(0.55f, 0.66f, 1.15f);

        static readonly int ShaftColorId = Shader.PropertyToID("_Color");
        static readonly int DirId = Shader.PropertyToID("_RetroWindowDir");
        static readonly int PatchColorId = Shader.PropertyToID("_RetroWindowColor");
        static readonly int PanesId = Shader.PropertyToID("_RetroWindowPanes");

        MeshRenderer meshRenderer;
        MaterialPropertyBlock block;
        Mesh mesh;
        readonly Vector4[] paneData = new Vector4[4];

        void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            block = new MaterialPropertyBlock();
            mesh = Build();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            for (int i = 0; i < paneData.Length; i++)
                paneData[i] = i < panes.Length ? new Vector4(panes[i].xMin, panes[i].yMin, panes[i].xMax, panes[i].yMax) : Vector4.zero;
        }

        void OnDisable() => Shader.SetGlobalColor(PatchColorId, Color.black);

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        void Update()
        {
            float night = dawn != null ? 1f - dawn.Dawn : 1f;
            meshRenderer.enabled = night > 0.01f;
            block.SetColor(ShaftColorId, shaftColor * night);
            meshRenderer.SetPropertyBlock(block);

            var d = direction.normalized;
            Shader.SetGlobalVector(DirId, new Vector4(d.x, d.y, d.z, glassZ));
            Shader.SetGlobalColor(PatchColorId, patchColor * night);
            Shader.SetGlobalVectorArray(PanesId, paneData);
        }

        // The mesh is in world space, so the object must sit at the origin without rotation.
        Mesh Build()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var colors = new System.Collections.Generic.List<Color>();
            var tris = new System.Collections.Generic.List<int>();
            Vector3 d = direction.normalized * length;
            foreach (var p in panes)
            {
                var near = new[]
                {
                    new Vector3(p.xMin, p.yMin, glassZ), new Vector3(p.xMax, p.yMin, glassZ),
                    new Vector3(p.xMax, p.yMax, glassZ), new Vector3(p.xMin, p.yMax, glassZ),
                };
                for (int i = 0; i < 4; i++)   // four side faces of the prism
                {
                    Vector3 a = near[i], b = near[(i + 1) % 4];
                    Vector3 n = Vector3.Cross(b - a, d).normalized;
                    int start = verts.Count;
                    verts.AddRange(new[] { a, b, b + d, a + d });
                    for (int k = 0; k < 4; k++) normals.Add(n);
                    colors.AddRange(new[] { Color.white, Color.white, Color.clear, Color.clear });
                    tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            }
            var m = new Mesh { name = "MoonShafts" };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetColors(colors);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
