using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SleepWell.EditorTools
{
    // Картинка как в «Без слёз»: текстуры спальни, материалы Retro PS1, импорт моделей из Blender
    // (Art/blender → Assets/_Project/Models), VHS-проход, растяжка Point, затем сборка сцены (BedroomSceneBuilder).
    // Sleep Well → Setup Retro Look. Всё на сидах — повторный запуск даёт те же файлы.
    public static class RetroSetup
    {
        const string Root = "Assets/_Project";
        const string Tex = Root + "/Textures";
        public const string MatDir = Root + "/Materials";
        public const string ModelDir = Root + "/Models";

        [MenuItem("Sleep Well/Setup Retro Look")]
        public static void Run()
        {
            BedroomTextures.Generate(Tex);
            // Имена — как в Art/blender/lib.py (MATS): при импорте FBX материалы подставляются по имени.
            MakeMaterial("Retro_Wallpaper", "wallpaper");
            MakeMaterial("Retro_Ceiling", "plaster");
            MakeMaterial("Retro_Floor", "floorboards");
            MakeMaterial("Retro_Rug", "rug");
            MakeMaterial("Retro_Wood", "wood", gloss: 0.3f);
            MakeMaterial("Retro_Door", "door", gloss: 0.2f);
            MakeMaterial("Retro_Linen", "linen");
            MakeMaterial("Retro_Blanket", "blanket");
            MakeMaterial("Retro_Skin", "skin");
            MakeMaterial("Retro_Plastic", "plastic", color: new Color(0.25f, 0.25f, 0.27f), gloss: 0.4f);
            MakeMaterial("Retro_Window", null, color: new Color(0.22f, 0.3f, 0.52f), lit: 0);
            MakeMaterial("Retro_ClockGlow", null, color: Color.black, emission: new Color(0.15f, 0.7f, 0.25f));
            MakeMaterial("Retro_ClockOff", null, color: Color.black, emission: new Color(0.02f, 0.07f, 0.03f));  // погасший сегмент табло
            MakeMaterial("Retro_Creature", null, color: new Color(0.02f, 0.02f, 0.02f), lit: 0);
            MakeMaterial("Retro_Carpet", "carpet");
            MakeMaterial("Retro_Curtain", "linen", color: new Color(0.75f, 0.55f, 0.5f));
            MakeMaterial("Retro_Clothes", "linen", color: new Color(0.35f, 0.3f, 0.28f));
            MakeMaterial("Retro_Paint", "plastic", color: new Color(0.86f, 0.84f, 0.76f), gloss: 0.3f);
            MakeMaterial("Retro_Metal", "plastic", color: new Color(0.7f, 0.7f, 0.72f), gloss: 1.2f);
            MakeMaterial("Retro_Dark", null, color: new Color(0.02f, 0.02f, 0.02f), lit: 0);
            AssetDatabase.SaveAssets();
            ConfigureModels();

            var vhs = MakeMaterial("VHS", null, shader: "SleepWell/VHS");
            foreach (var rp in new[] { "PC", "Mobile" })
            {
                AddVhsPass(AssetDatabase.LoadAssetAtPath<UniversalRendererData>($"Assets/Settings/{rp}_Renderer.asset"), vhs);
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"Assets/Settings/{rp}_RPAsset.asset");
                if (asset == null) continue;
                asset.upscalingFilter = UpscalingFilterSelection.Point;
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
            BedroomSceneBuilder.Build();
            Debug.Log("Sleep Well: retro look ready");
        }

        static Material MakeMaterial(string name, string texture, string shader = "SleepWell/Retro PS1",
            Color? color = null, float gloss = 0, float lit = 1, Color? emission = null)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find(shader);
            if (shader != "SleepWell/Retro PS1") return m;
            m.SetTexture("_BaseMap", texture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{texture}.png") : null);
            m.SetColor("_BaseColor", color ?? Color.white);
            m.SetColor("_EmissionColor", emission ?? Color.black);
            m.SetFloat("_Gloss", gloss);
            m.SetFloat("_Lit", lit);
            EditorUtility.SetDirty(m);
            return m;
        }

        // FBX из Blender: без камер, света и анимации, оси как в «Без слёз», материалы — наши, по имени.
        static void ConfigureModels()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir }))
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.bakeAxisConversion = true;
                imp.importNormals = ModelImporterNormals.Import;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                imp.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
                imp.SaveAndReimport();
            }
        }

        static void AddVhsPass(UniversalRendererData data, Material vhs)
        {
            if (data == null) return;
            foreach (var f in data.rendererFeatures)
                if (f is FullScreenPassRendererFeature fs && fs.passMaterial == vhs) return;

            var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = "VHS";
            feature.passMaterial = vhs;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);

            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
            var so = new SerializedObject(data);
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(data);
        }
    }

    // Текстуры спальни в манере «Без слёз» (Art/blender/textures.py): маленькие, бесшовные, на сидах.
    // Штукатурка, дерево, дверь, половик, кожа и пластик взяты оттуда готовыми.
    static class BedroomTextures
    {
        public static void Generate(string dir)
        {
            Directory.CreateDirectory(dir);
            Save(dir, "wallpaper", Wallpaper());
            Save(dir, "floorboards", Floorboards());
            Save(dir, "blanket", Blanket());
            Save(dir, "linen", Linen());
            Save(dir, "carpet", Carpet());
        }

        // Ковёр на стену (текстура = весь ковёр): бордовое поле, тёмно-синяя кайма, медальон в центре и по углам.
        static Color[,] Carpet()
        {
            const int s = 64;
            Color red = new(0.5f, 0.1f, 0.09f), navy = new(0.13f, 0.14f, 0.3f), cream = new(0.82f, 0.72f, 0.5f), gold = new(0.72f, 0.5f, 0.18f);
            var g = new System.Random(241);
            var c = new Color[s, s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                    float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                    float mid = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
                    float corner = Mathf.Min(Mathf.Min(u + v, 2 - u - v), Mathf.Min(1 - u + v, 1 + u - v));
                    Color rgb = red;
                    if (edge < 0.04f) rgb = navy;
                    else if (edge < 0.055f) rgb = cream;
                    else if (edge < 0.11f) rgb = ((x + y) % 6 < 3) ^ ((x - y + 64) % 6 < 3) ? navy : red;
                    else if (edge < 0.125f) rgb = cream;
                    else if (mid < 0.06f) rgb = cream;
                    else if (mid < 0.12f) rgb = red;
                    else if (mid < 0.2f) rgb = (int)(mid * 50) % 2 == 0 ? navy : gold;
                    else if (mid < 0.23f) rgb = cream;
                    else if (corner < 0.32f) rgb = corner < 0.27f ? navy : cream;
                    else if ((x % 8 == 4 && y % 8 == 4) || (Mathf.Abs(x % 8 - 4) + Mathf.Abs(y % 8 - 4) == 1)) rgb = gold;
                    c[y, x] = rgb * (0.85f + 0.2f * (float)g.NextDouble());
                }
            return c;
        }

        // Выцветшие обои (текстура = 0.5 м): полосы, ромбики, желтизна, подтёки.
        static Color[,] Wallpaper()
        {
            const int s = 64;
            var n = Fbm(s, s, 4, 4, 201);
            var st = Stains(s, s, 202, 0.68f, 0.4f, new Color(0.8f, 0.62f, 0.38f));
            var c = new Color[s, s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var rgb = new Color(0.60f, 0.64f, 0.53f) * (0.9f + 0.16f * n[y, x]);
                    int sx = x % 16;
                    if (sx == 0 || sx == 1) rgb *= 0.82f;
                    if (sx == 3) rgb = Color.Lerp(rgb, new Color(0.78f, 0.74f, 0.58f), 0.5f);
                    int dx = Mathf.Abs(x % 16 - 9), dy = Mathf.Abs(y % 16 - 8);
                    if (dx + dy <= 2) rgb = Color.Lerp(rgb, new Color(0.52f, 0.36f, 0.34f), 0.7f);
                    c[y, x] = Mul(rgb, st[y, x]);
                }
            return c;
        }

        // Крашеные половицы (текстура = 0.8 м, 4 доски): стыки, волокна, вытертая до дерева краска.
        static Color[,] Floorboards()
        {
            const int s = 64;
            var n = Fbm(s, s, 4, 3, 211);
            var wear = Fbm(s, s, 3, 4, 212);
            var g = new System.Random(213);
            var tint = new float[4];
            var joint = new int[4];
            for (int i = 0; i < 4; i++) { tint[i] = 0.9f + 0.15f * (float)g.NextDouble(); joint[i] = g.Next(s); }
            var c = new Color[s, s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int plank = x / 16;
                    float grain = Mathf.Sin((x + 5 * n[y, x] + plank * 7) / 16f * Mathf.PI * 2 * 1.5f);
                    var paint = new Color(0.46f, 0.22f, 0.15f) * tint[plank] * (0.92f + 0.06f * grain + 0.08f * n[y, x]);
                    var bare = new Color(0.55f, 0.40f, 0.26f) * (0.88f + 0.12f * grain);
                    var rgb = Color.Lerp(paint, bare, Smooth(0.62f, 0.72f, wear[y, x]));
                    if (x % 16 == 0 || y == joint[plank]) rgb *= 0.45f;
                    c[y, x] = rgb;
                }
            return c;
        }

        // Шерстяное одеяло в клетку (текстура = 0.5 м).
        static Color[,] Blanket()
        {
            const int s = 32;
            var g = new System.Random(221);
            var c = new Color[s, s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var rgb = new Color(0.27f, 0.32f, 0.47f);
                    bool vx = x % 16 >= 2 && x % 16 < 5, hy = y % 16 >= 2 && y % 16 < 5;
                    if (vx || hy) rgb = Color.Lerp(rgb, new Color(0.58f, 0.22f, 0.2f), vx && hy ? 0.85f : 0.5f);
                    if (x % 16 == 10 || y % 16 == 10) rgb = Color.Lerp(rgb, new Color(0.8f, 0.72f, 0.5f), 0.45f);
                    c[y, x] = rgb * (0.84f + 0.2f * (float)g.NextDouble());
                }
            return c;
        }

        // Застиранное бельё (текстура = 0.4 м): сероватое, мелкие голубые цветочки.
        static Color[,] Linen()
        {
            const int s = 32;
            var n = Fbm(s, s, 4, 3, 231);
            var c = new Color[s, s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var rgb = new Color(0.80f, 0.79f, 0.74f) * (0.92f + 0.1f * n[y, x]);
                    int dx = Mathf.Abs((x + (y / 8 % 2) * 4) % 8 - 4), dy = Mathf.Abs(y % 8 - 4);
                    if (dx + dy <= 1) rgb = Color.Lerp(rgb, new Color(0.5f, 0.6f, 0.75f), dx + dy == 0 ? 0.7f : 0.35f);
                    c[y, x] = rgb;
                }
            return c;
        }

        static void Save(string dir, string name, Color[,] rgb)
        {
            int h = rgb.GetLength(0), w = rgb.GetLength(1);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = rgb[y, x];
                    tex.SetPixel(x, y, new Color(Mathf.Clamp01(p.r), Mathf.Clamp01(p.g), Mathf.Clamp01(p.b), 1));
                }
            string path = $"{dir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }

        static Color Mul(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b);

        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        // Плавный бесшовный шум 0..1 — как periodic_noise в textures.py.
        static float[,] Periodic(int w, int h, int cx, int cy, int seed)
        {
            var g = new System.Random(seed);
            var r = new float[cy, cx];
            for (int j = 0; j < cy; j++)
                for (int i = 0; i < cx; i++) r[j, i] = (float)g.NextDouble();
            var o = new float[h, w];
            for (int y = 0; y < h; y++)
            {
                float ty = y * cy / (float)h;
                int y0 = (int)ty % cy, y1 = (y0 + 1) % cy;
                float fy = ty - Mathf.Floor(ty); fy = fy * fy * (3 - 2 * fy);
                for (int x = 0; x < w; x++)
                {
                    float tx = x * cx / (float)w;
                    int x0 = (int)tx % cx, x1 = (x0 + 1) % cx;
                    float fx = tx - Mathf.Floor(tx); fx = fx * fx * (3 - 2 * fx);
                    float a = Mathf.Lerp(r[y0, x0], r[y0, x1], fx), b = Mathf.Lerp(r[y1, x0], r[y1, x1], fx);
                    o[y, x] = Mathf.Lerp(a, b, fy);
                }
            }
            return o;
        }

        static float[,] Fbm(int w, int h, int cells, int octaves, int seed)
        {
            var acc = new float[h, w];
            float amp = 1, total = 0;
            for (int o = 0; o < octaves; o++)
            {
                int c = Mathf.Min(w, cells << o);
                var p = Periodic(w, h, c, Mathf.Min(h, cells << o), seed + o * 17);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) acc[y, x] += p[y, x] * amp;
                total += amp;
                amp *= 0.5f;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) acc[y, x] /= total;
            return acc;
        }

        // Подтёки и пятна: где шум выше порога — темнее и с оттенком, по краю — тёмный ободок.
        static Color[,] Stains(int w, int h, int seed, float threshold, float strength, Color tint)
        {
            var n = Fbm(w, h, 3, 4, seed);
            var o = new Color[h, w];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float m = Smooth(threshold, threshold + 0.08f, n[y, x]);
                    float rim = Smooth(threshold - 0.02f, threshold + 0.01f, n[y, x]) * (1 - Smooth(threshold + 0.02f, threshold + 0.06f, n[y, x]));
                    float k = 0.25f * strength * rim;
                    o[y, x] = new Color(
                        1 - strength * m * (1 - tint.r) - k,
                        1 - strength * m * (1 - tint.g) - k,
                        1 - strength * m * (1 - tint.b) - k);
                }
            return o;
        }
    }
}
