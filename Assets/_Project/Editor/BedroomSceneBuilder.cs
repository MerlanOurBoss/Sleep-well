using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SleepWell.EditorTools
{
    // Собирает сцену Prototype из моделей Blender (Art/blender/bedroom.py → Assets/_Project/Models):
    // спальня, свет, камера, монстр и объект Game со всеми системами, ссылки прописаны.
    // Модели выгружены от начала координат — встают на место без сдвигов.
    // Повторный запуск пересобирает эти объекты с нуля (ручные правки в них пропадут).
    public static class BedroomSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Prototype.unity";
        const string TuningPath = "Assets/_Project/SleepTuning.asset";
        static readonly string[] Roots = { "Bedroom", "Lights", "PlayerCamera", "Monster", "Game" };

        [MenuItem("Sleep Well/Rebuild Bedroom Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (var root in scene.GetRootGameObjects())
                if (System.Array.IndexOf(Roots, root.name) >= 0) Object.DestroyImmediate(root);

            var room = new GameObject("Bedroom").transform;
            foreach (var name in new[] { "Room", "Bed", "Wardrobe", "Nightstand", "Props" })
                Model(name, room);
            var leg = Model("PlayerLeg", room);
            leg.SetActive(false);
            var windowGlass = room.Find("Room/WindowGlass").GetComponent<Renderer>();

            // Табло электронных часов: центр — как в Art/blender/bedroom.py; локальная −Z смотрит на кровать.
            var display = new GameObject("ClockDisplay").transform;
            display.SetParent(room, false);
            display.SetPositionAndRotation(new Vector3(0.793f, 0.645f, -1.61f), Quaternion.Euler(0, 90, 0));
            var digital = display.gameObject.AddComponent<DigitalClock>();

            // Свет для Retro PS1 — до четырёх точечных: луна из окна, фары по потолку, часы, коридор под дверью.
            var lights = new GameObject("Lights").transform;
            var moon = PointLight(lights, "Moonlight", new Vector3(0.2f, 1.6f, 2.2f), new Color(0.45f, 0.55f, 1f), 2f, 5.5f);
            var cars = PointLight(lights, "CarHeadlights", new Vector3(1.6f, 2.45f, 2.3f), new Color(1f, 0.9f, 0.7f), 0f, 1.8f);
            cars.gameObject.AddComponent<CarLights>();
            var clock = PointLight(lights, "ClockGlow", new Vector3(0.72f, 0.72f, -1.6f), new Color(0.3f, 1f, 0.45f), 0.8f, 0.9f);
            var hall = PointLight(lights, "HallwayUnderDoor", new Vector3(-1.85f, 0.12f, 1.4f), new Color(1f, 0.75f, 0.45f), 0.9f, 1.3f);

            var camGo = new GameObject("PlayerCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetPositionAndRotation(new Vector3(0, 0.82f, -1.5f), Quaternion.Euler(-22, 0, 0));
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();

            var monsterGo = new GameObject("Monster");
            monsterGo.transform.position = new Vector3(1.7f, 0, 0.7f);
            var standing = Model("Creature", monsterGo.transform);
            var leaning = Model("CreatureLean", monsterGo.transform);
            leaning.SetActive(false);
            var monster = monsterGo.AddComponent<Monster>();

            var game = new GameObject("Game");
            var tuning = AssetDatabase.LoadAssetAtPath<SleepTuning>(TuningPath);
            var look = game.AddComponent<RetroLook>();
            var input = game.AddComponent<SleepInput>();
            var night = game.AddComponent<NightController>();
            var sound = game.AddComponent<SleepAudio>();
            var view = game.AddComponent<PrototypeView>();
            var headTurn = game.AddComponent<HeadTurn>();
            var dawn = game.AddComponent<DawnLight>();
            var visions = game.AddComponent<Hallucinations>();
            var events = game.AddComponent<NightEvents>();
            var traces = game.AddComponent<RoomTraces>();
            // Силуэт, что мерещится после бессонной ночи, — та же модель, что у монстра; Hallucinations ставит его сам.
            var phantom = Model("Creature", game.transform);
            phantom.name = "Phantom";
            phantom.SetActive(false);

            Set(look, ("lights", new[] { moon, cars, clock, hall }));
            Set(input, ("tuning", tuning));
            Set(night, ("tuning", tuning), ("input", input));
            // Точки — где стоят ступни. У лица — сбоку от подушки, руки упёрты в матрас.
            Set(monster, ("night", night), ("standing", standing), ("leaning", leaning),
                ("wardrobe", new Vector3(1.7f, 0, 0.7f)), ("underBed", new Vector3(0, 0, -0.6f)),
                ("roomMid", new Vector3(1.0f, 0, 1.7f)), ("bedSide", new Vector3(1.0f, 0, -0.9f)),
                ("bedFoot", new Vector3(0.2f, 0, 0.75f)), ("overFace", new Vector3(0.95f, 0, -1.2f)),
                ("headPoint", new Vector3(0, 0, -1.4f)));
            Set(sound, ("night", night), ("clockPos", new Vector3(0.85f, 0.65f, -1.6f)), ("feetPos", new Vector3(0.6f, 0.5f, 0.05f)));
            Set(view, ("night", night), ("monster", monster), ("cam", cam), ("leg", leg), ("look", look), ("head", headTurn));

            // Интерфейс (UI Toolkit): меню, HUD, экранные эффекты — GameUI.uxml по gamedev:game-ui-ux.
            var doc = game.AddComponent<UnityEngine.UIElements.UIDocument>();
            doc.panelSettings = EnsureUiAssets();
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(UiDir + "/GameUI.uxml");
            var ui = game.AddComponent<GameUI>();
            Set(ui, ("night", night), ("monster", monster), ("dawn", dawn), ("head", headTurn));
            Set(headTurn, ("night", night), ("input", input), ("head", cam.transform), ("clock", display));
            Set(digital, ("night", night), ("on", Mat("ClockGlow")), ("off", Mat("ClockOff")));
            Set(dawn, ("night", night), ("look", look), ("moon", moon), ("windowGlass", windowGlass));
            Set(visions, ("night", night), ("head", headTurn), ("phantom", phantom));
            Set(events, ("night", night), ("visions", visions), ("hallLight", hall), ("room", traces));
            Set(traces, ("night", night), ("door", room.Find("Room/Door")), ("wardrobeDoor", room.Find("Wardrobe/WardrobeDoorRight")),
                ("chair", room.Find("Props/Chair")), ("coat", room.Find("Props/Coat")), ("lamp", room.Find("Room/Lamp")));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Sleep Well: bedroom scene built");
        }


        const string UiDir = "Assets/_Project/UI";

        // Один масштаб на весь интерфейс (gamedev:game-ui-ux): эталон 1920×1080, подгонка по ширине и высоте 0.5.
        // Тема — своя пустая: всё оформление в GameUI.uss. Шрифт — Roboto с кириллицей (UI/Fonts).
        static UnityEngine.UIElements.PanelSettings EnsureUiAssets()
        {
            EnsureFont(UiDir + "/Fonts/Roboto-Regular.ttf", UiDir + "/Fonts/RobotoRegular.asset");
            EnsureFont(UiDir + "/Fonts/Roboto-Bold.ttf", UiDir + "/Fonts/RobotoBold.asset");

            string themePath = UiDir + "/SleepWellTheme.tss";
            if (!System.IO.File.Exists(themePath))
            {
                System.IO.File.WriteAllText(themePath, "VisualElement {}\n");
                AssetDatabase.ImportAsset(themePath);
            }
            var theme = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>(themePath);

            string path = UiDir + "/GamePanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(path);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                AssetDatabase.CreateAsset(ps, path);
            }
            ps.themeStyleSheet = theme;
            ps.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.clearColor = false;
            EditorUtility.SetDirty(ps);
            AssetDatabase.SaveAssets();
            return ps;
        }

        static void EnsureFont(string ttfPath, string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>(assetPath) != null) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            var fa = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(font);
            fa.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(fa, assetPath);
            foreach (var tex in fa.atlasTextures)
            {
                tex.name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(tex, fa);
            }
            fa.material.name = fa.name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{RetroSetup.MatDir}/Retro_{name}.mat");

        static GameObject Model(string name, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{RetroSetup.ModelDir}/{name}.fbx");
            if (asset == null) throw new System.IO.FileNotFoundException($"Нет модели {name}.fbx — запусти Art/blender/bedroom.py и bake_export.py в Blender");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, false);
            return go;
        }

        // Поля компонентов приватные ([SerializeField]) — заполняем их так же, как инспектор.
        static void Set(Object target, params (string field, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field);
                if (p == null) { Debug.LogError($"{target.GetType().Name}: нет поля {field}"); continue; }
                switch (value)
                {
                    case Object[] array:
                        p.arraySize = array.Length;
                        for (int i = 0; i < array.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                        break;
                    case Object obj: p.objectReferenceValue = obj; break;
                    case Vector3 v: p.vector3Value = v; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Light PointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent);
            l.type = LightType.Point;
            l.transform.position = pos;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
