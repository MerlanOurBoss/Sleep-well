using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SleepWell.EditorTools
{
    // Builds the Prototype scene from the Blender models (Art/blender/bedroom.py → Assets/_Project/Models):
    // the bedroom, lights, camera, monster and the Game object with all systems, references wired up.
    // The models are exported relative to the origin — they fall into place without offsets.
    // Running it again rebuilds these objects from scratch (manual edits in them are lost).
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

            // The digital clock display: the center is as in Art/blender/bedroom.py; local −Z faces the bed.
            var display = new GameObject("ClockDisplay").transform;
            display.SetParent(room, false);
            display.SetPositionAndRotation(new Vector3(0.793f, 0.645f, -1.61f), Quaternion.Euler(0, 90, 0));
            var digital = display.gameObject.AddComponent<DigitalClock>();

            // Lights for Retro PS1 — point lights (up to four): the moon from the window, the clock, the hallway under the door.
            // Car headlights aren't a Light: CarLights projects them through the window (AddCarHeadlights).
            var lights = new GameObject("Lights").transform;
            var moon = PointLight(lights, "Moonlight", MoonPos, MoonColor, MoonIntensity, MoonRange);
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
            // The silhouette seen after a sleepless night — the same model as the monster; Hallucinations places it itself.
            var phantom = Model("Creature", game.transform);
            phantom.name = "Phantom";
            phantom.SetActive(false);

            Set(look, ("lights", new[] { moon, clock, hall }));
            Set(input, ("tuning", tuning));
            Set(night, ("tuning", tuning), ("input", input));
            // Points are where the feet stand. At the face — beside the pillow, hands pressed into the mattress.
            Set(monster, ("night", night), ("standing", standing), ("leaning", leaning),
                ("wardrobe", new Vector3(1.7f, 0, 0.7f)), ("underBed", new Vector3(0, 0, -0.6f)),
                ("roomMid", new Vector3(1.0f, 0, 1.7f)), ("bedSide", new Vector3(1.0f, 0, -0.9f)),
                ("bedFoot", new Vector3(0.2f, 0, 0.75f)), ("overFace", new Vector3(0.95f, 0, -1.2f)),
                ("headPoint", new Vector3(0, 0, -1.4f)));
            Set(sound, ("night", night), ("clockPos", new Vector3(0.85f, 0.65f, -1.6f)), ("feetPos", new Vector3(0.6f, 0.5f, 0.05f)));
            Set(view, ("night", night), ("monster", monster), ("cam", cam), ("leg", leg), ("look", look), ("head", headTurn));

            // Interface (UI Toolkit): menus, HUD, screen effects — GameUI.uxml per gamedev:game-ui-ux.
            var doc = game.AddComponent<UnityEngine.UIElements.UIDocument>();
            doc.panelSettings = EnsureUiAssets();
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(UiDir + "/GameUI.uxml");
            var ui = game.AddComponent<GameUI>();
            Set(ui, ("night", night), ("monster", monster), ("dawn", dawn), ("head", headTurn));
            Set(headTurn, ("night", night), ("input", input), ("head", cam.transform), ("clock", display));
            Set(digital, ("night", night), ("on", Mat("ClockGlow")), ("off", Mat("ClockOff")));
            Set(dawn, ("night", night), ("look", look), ("moon", moon), ("windowGlass", windowGlass));
            AddMoonShafts(lights, dawn);
            AddCarHeadlights(lights, dawn);
            Set(visions, ("night", night), ("head", headTurn), ("phantom", phantom));
            Set(events, ("night", night), ("visions", visions), ("hallLight", hall), ("room", traces));
            Set(traces, ("night", night), ("door", room.Find("Room/Door")), ("wardrobeDoor", room.Find("Wardrobe/WardrobeDoorRight")),
                ("chair", room.Find("Props/Chair")), ("coat", room.Find("Props/Coat")), ("lamp", room.Find("Room/Lamp")));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Sleep Well: bedroom scene built");
        }


        // The moon is right by the glass, on the right (where it is in the window view too): the wall around the window is darker than the room,
        // and the window glows on it. The window patch on the bed and the shafts in the air are drawn by WindowLight.
        static readonly Vector3 MoonPos = new(0.4f, 1.75f, 2.42f);
        static readonly Color MoonColor = new(0.45f, 0.55f, 1f);
        const float MoonIntensity = 2.4f, MoonRange = 6.5f;

        static void AddMoonShafts(Transform lights, DawnLight dawn)
        {
            var go = new GameObject("MoonShafts", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(lights, false);   // the mesh is in world space: the object sits at the origin, without rotation
            go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{RetroSetup.MatDir}/LightShaft.mat");
            var shafts = go.AddComponent<WindowLight>();
            Set(shafts, ("dawn", dawn));
        }

        // Cars on the street below: the headlights come through the window as a patch on the ceiling, plus engine sound.
        static void AddCarHeadlights(Transform lights, DawnLight dawn)
        {
            var go = new GameObject("CarHeadlights");
            go.transform.SetParent(lights, false);
            Set(go.AddComponent<CarLights>(), ("dawn", dawn));
        }

        // Window light in an already built scene, without a rebuild: the moon by the glass, the shafts, the car headlights
        // (RetroSetup.SetupWindowLight).
        public static void SetupWindowLight()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Transform lights = null;
            DawnLight dawn = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Lights") lights = root.transform;
                if (dawn == null) dawn = root.GetComponentInChildren<DawnLight>();
            }
            if (lights == null || dawn == null) { Debug.LogError("Sleep Well: the scene has no Lights or DawnLight — rebuild it (Rebuild Bedroom Scene)"); return; }

            var moon = lights.Find("Moonlight").GetComponent<Light>();
            moon.transform.position = MoonPos;
            moon.color = MoonColor;
            moon.intensity = MoonIntensity;
            moon.range = MoonRange;
            var old = lights.Find("MoonShafts");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            AddMoonShafts(lights, dawn);

            // the old headlights were a point light under the ceiling: replace it and free the light slot in RetroLook
            var oldCars = lights.Find("CarHeadlights");
            if (oldCars != null) Object.DestroyImmediate(oldCars.gameObject);
            AddCarHeadlights(lights, dawn);
            var look = dawn.GetComponent<RetroLook>();
            if (look != null)
            {
                var clock = lights.Find("ClockGlow").GetComponent<Light>();
                var hall = lights.Find("HallwayUnderDoor").GetComponent<Light>();
                Set(look, ("lights", new[] { moon, clock, hall }));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Sleep Well: window light ready");
        }

        const string UiDir = "Assets/_Project/UI";

        // One scale for the whole interface (gamedev:game-ui-ux): reference 1920×1080, match width and height 0.5.
        // The theme is our own empty one: all styling is in GameUI.uss. The font is Roboto with Cyrillic (UI/Fonts).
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
            if (asset == null) throw new System.IO.FileNotFoundException($"No model {name}.fbx — run Art/blender/bedroom.py and bake_export.py in Blender");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, false);
            return go;
        }

        // Component fields are private ([SerializeField]) — we fill them the same way the Inspector does.
        static void Set(Object target, params (string field, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field);
                if (p == null) { Debug.LogError($"{target.GetType().Name}: no field {field}"); continue; }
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
