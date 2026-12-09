using System.IO;
using Game.Net;
using Game.Player;
using Game.UI;
using Game.Vehicle;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Разовая сборка тестовой трассы этапа 1. Существующую сцену не трогает,
    /// чтобы не стереть ручные правки.
    /// </summary>
    public static class TestTrackBuilder
    {
        const string ScenePath = "Assets/_Game/Scenes/TestTrack.unity";
        const string CarPath = "Assets/_Game/Prefabs/Car.prefab";
        const string ConfigPath = "Assets/_Game/Data/CarConfig.asset";
        const string ActionsPath = "Assets/_Game/Data/GameControls.inputactions";
        const string MaterialFolder = "Assets/_Game/Art/Materials";
        const int CarLayer = 2; // Ignore Raycast: колёса не должны «ехать» по своему кузову.

        [MenuItem("Game/Создать тестовую трассу")]
        public static void Build()
        {
            if (File.Exists(ScenePath))
            {
                Debug.LogWarning($"{ScenePath} уже есть. Удалите сцену вручную, чтобы собрать заново.");
                return;
            }

            foreach (string folder in new[] { "Assets/_Game/Scenes", "Assets/_Game/Prefabs", MaterialFolder })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            var config = LoadOrCreate<VehicleConfig>(ConfigPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            BuildTrack();

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPath);
            if (prefab == null) prefab = BuildCarPrefab(config);
            var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            car.transform.position = new Vector3(0f, 0.65f, 0f);
            var crew = car.GetComponent<CarCrew>();

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 3f, -8f);
            cameraObject.GetComponent<Camera>().farClipPlane = 1500f;
            cameraObject.AddComponent<VehicleCamera>().Configure(actions, crew,
                car.transform.Find("DriverEye"), car.transform.Find("NavigatorEye"));

            new GameObject("LocalPlayer").AddComponent<DriverInput>().Configure(actions, crew);

            var session = BuildSession();
            BuildUi(session, actions, crew);

            EditorSceneManager.SaveScene(scene, ScenePath);
            // Повторное открытие даёт NetworkObject в сцене постоянный идентификатор.
            scene = EditorSceneManager.OpenScene(ScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Debug.Log("Тестовая трасса создана: " + ScenePath);
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static Material Mat(string name, Color color, float smoothness = 0.15f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale,
            Material material, bool collider = true, Vector3 euler = default)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localEulerAngles = euler;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(shape.GetComponent<Collider>());
            return shape;
        }

        static void BuildLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.82f, 0.62f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.eulerAngles = new Vector3(24f, -35f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.42f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.5f, 0.4f);
            RenderSettings.fogStartDistance = 80f;
            RenderSettings.fogEndDistance = 700f;
        }

        static void BuildTrack()
        {
            var root = new GameObject("Track").transform;
            var asphalt = Mat("Asphalt", new Color(0.13f, 0.13f, 0.14f));
            var dirt = Mat("Dirt", new Color(0.42f, 0.31f, 0.2f), 0.02f);
            var concrete = Mat("Concrete", new Color(0.55f, 0.53f, 0.5f));
            var rust = Mat("Rust", new Color(0.45f, 0.2f, 0.1f));
            var paint = Mat("RoadPaint", new Color(0.8f, 0.72f, 0.5f));

            var ground = Shape(PrimitiveType.Cube, "Ground", root, new Vector3(0f, -0.5f, 150f),
                new Vector3(700f, 1f, 800f), dirt).AddComponent<DriveSurface>();
            ground.grip = 0.65f;
            ground.rollingResistanceMultiplier = 3f;

            // Замкнутая петля: прямая, повороты разной крутизны, обратная извилистая часть.
            Vector3[] points =
            {
                new(0, 0, -40), new(0, 0, 120), new(0, 0, 220), new(25, 0, 275), new(80, 0, 300),
                new(140, 0, 280), new(160, 0, 220), new(125, 0, 165), new(150, 0, 100), new(130, 0, 35),
                new(100, 0, -20), new(105, 0, -75), new(70, 0, -110), new(25, 0, -100)
            };

            const int steps = 8;
            for (int i = 0; i < points.Length; i++)
            {
                for (int s = 0; s < steps; s++)
                {
                    Vector3 a = CatmullRom(points, i, s / (float)steps);
                    Vector3 b = CatmullRom(points, i, (s + 1) / (float)steps);
                    Vector3 direction = b - a;
                    float yaw = Quaternion.LookRotation(direction).eulerAngles.y;
                    // Соседние куски на разной высоте на миллиметр, чтобы не мерцали на стыках.
                    float y = 0.02f + ((i * steps + s) % 2) * 0.002f - 0.05f;
                    Shape(PrimitiveType.Cube, "Road", root, (a + b) * 0.5f + Vector3.up * y,
                        new Vector3(11f, 0.1f, direction.magnitude + 1.2f), asphalt, true, new Vector3(0, yaw, 0));
                    if (s % 2 == 0)
                        Shape(PrimitiveType.Cube, "Line", root, (a + b) * 0.5f + Vector3.up * 0.026f,
                            new Vector3(0.18f, 0.005f, 2.4f), paint, false, new Vector3(0, yaw, 0));
                    if (s == 0)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, direction.normalized) * 7.5f;
                        Shape(PrimitiveType.Cylinder, "Post", root, a + side + Vector3.up * 0.6f, new Vector3(0.2f, 0.6f, 0.2f), rust);
                        Shape(PrimitiveType.Cylinder, "Post", root, a - side + Vector3.up * 0.6f, new Vector3(0.2f, 0.6f, 0.2f), concrete);
                    }
                }
            }

            // Ухабы, трамплин и завал с читаемым проездом.
            for (int i = 0; i < 3; i++)
                Shape(PrimitiveType.Cylinder, "Bump", root, new Vector3(0f, -0.13f, 70f + i * 4f),
                    new Vector3(0.45f, 5.5f, 0.45f), concrete, true, new Vector3(0f, 0f, 90f))
                    .AddRoundCollider();
            Shape(PrimitiveType.Cube, "Ramp", root, new Vector3(-12f, 0.25f, 120f), new Vector3(5f, 0.3f, 8f), rust, true, new Vector3(-9f, 0f, 0f));
            Shape(PrimitiveType.Cube, "Barrier", root, new Vector3(-2.8f, 0.6f, 170f), new Vector3(5f, 1.2f, 1f), concrete);
            Shape(PrimitiveType.Cube, "Barrier", root, new Vector3(2.8f, 0.6f, 195f), new Vector3(5f, 1.2f, 1f), concrete);
        }

        static void AddRoundCollider(this GameObject cylinder)
        {
            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            var mesh = cylinder.AddComponent<MeshCollider>();
            mesh.convex = true;
        }

        static Vector3 CatmullRom(Vector3[] p, int i, float t)
        {
            int n = p.Length;
            Vector3 p0 = p[(i - 1 + n) % n], p1 = p[i], p2 = p[(i + 1) % n], p3 = p[(i + 2) % n];
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t)
                           + (-p0 + 3f * p1 - 3f * p2 + p3) * (t * t * t));
        }

        static GameObject BuildCarPrefab(VehicleConfig config)
        {
            var body = Mat("CarPaint", new Color(0.33f, 0.38f, 0.26f), 0.35f);
            var glass = Mat("CarGlass", new Color(0.08f, 0.11f, 0.13f), 0.8f);
            var rubber = Mat("Rubber", new Color(0.04f, 0.04f, 0.04f), 0.05f);
            var metal = Mat("Metal", new Color(0.5f, 0.48f, 0.45f), 0.4f);

            var car = new GameObject("Car");
            var rigidbody = car.AddComponent<Rigidbody>();
            rigidbody.mass = config.mass;
            rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            AddBox(car, new Vector3(0f, 0.2f, 0f), new Vector3(1.8f, 0.55f, 4.4f));
            AddBox(car, new Vector3(0f, 0.72f, -0.25f), new Vector3(1.65f, 0.5f, 2.1f));

            // Временный кузов из простых форм; заменится моделью «Скитальца» из Blender.
            var visual = new GameObject("PlaceholderBody").transform;
            visual.SetParent(car.transform, false);
            Shape(PrimitiveType.Cube, "Lower", visual, new Vector3(0f, 0.2f, 0f), new Vector3(1.8f, 0.5f, 4.4f), body, false);
            Shape(PrimitiveType.Cube, "Roof", visual, new Vector3(0f, 1.0f, -0.3f), new Vector3(1.62f, 0.08f, 1.9f), body, false);
            foreach (float x in new[] { -0.77f, 0.77f })
            {
                Shape(PrimitiveType.Cube, "PillarFront", visual, new Vector3(x, 0.72f, 0.65f), new Vector3(0.08f, 0.55f, 0.08f), body, false);
                Shape(PrimitiveType.Cube, "PillarRear", visual, new Vector3(x, 0.72f, -1.2f), new Vector3(0.08f, 0.55f, 0.08f), body, false);
            }
            Shape(PrimitiveType.Cube, "Dashboard", visual, new Vector3(0f, 0.52f, 0.5f), new Vector3(1.55f, 0.14f, 0.35f), glass, false);
            Shape(PrimitiveType.Cube, "Bumper", visual, new Vector3(0f, 0.08f, 2.25f), new Vector3(1.85f, 0.2f, 0.15f), metal, false);

            var wheels = new CarController.Wheel[4];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float x = i % 2 == 0 ? -0.86f : 0.86f;
                var anchor = new GameObject($"Anchor{i}").transform;
                anchor.SetParent(car.transform, false);
                anchor.localPosition = new Vector3(x, 0f, front ? 1.4f : -1.35f);

                var pivot = new GameObject($"Wheel{i}").transform;
                pivot.SetParent(car.transform, false);
                pivot.localPosition = anchor.localPosition + Vector3.down * config.suspensionRest;
                float diameter = config.wheelRadius * 2f;
                Shape(PrimitiveType.Cylinder, "Tyre", pivot, Vector3.zero, new Vector3(diameter, 0.12f, diameter), rubber, false, new Vector3(0, 0, 90));
                Shape(PrimitiveType.Cube, "Hub", pivot, Vector3.zero, new Vector3(0.26f, 0.38f, 0.07f), metal, false);

                wheels[i] = new CarController.Wheel { anchor = anchor, visual = pivot, steers = front, driven = !front, rear = !front };
            }

            Marker(car.transform, "DriverEye", new Vector3(-0.38f, 0.85f, -0.15f));
            Marker(car.transform, "NavigatorEye", new Vector3(0.38f, 0.85f, -0.15f));

            car.AddComponent<NetworkObject>();
            car.AddComponent<NetworkTransform>();
            car.AddComponent<NetworkRigidbody>();
            var controller = car.AddComponent<CarController>();
            controller.Configure(config, wheels);
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("groundMask").intValue = ~(1 << CarLayer);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            car.AddComponent<CarCrew>();

            foreach (var child in car.GetComponentsInChildren<Transform>()) child.gameObject.layer = CarLayer;

            var prefab = PrefabUtility.SaveAsPrefabAsset(car, CarPath);
            Object.DestroyImmediate(car);
            return prefab;
        }

        static void AddBox(GameObject target, Vector3 center, Vector3 size)
        {
            var box = target.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        static void Marker(Transform parent, string name, Vector3 position)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.localPosition = position;
        }

        static GameSession BuildSession()
        {
            var sessionObject = new GameObject("Session");
            var network = sessionObject.AddComponent<NetworkManager>();
            var transport = sessionObject.AddComponent<UnityTransport>();
            if (network.NetworkConfig == null) network.NetworkConfig = new NetworkConfig();
            network.NetworkConfig.NetworkTransport = transport;
            network.NetworkConfig.ConnectionApproval = true;
            EditorUtility.SetDirty(network);
            return sessionObject.AddComponent<GameSession>();
        }

        static void BuildUi(GameSession session, InputActionAsset actions, CarCrew crew)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var canvas = canvasObject.transform;

            var cream = new Color(0.93f, 0.88f, 0.74f);
            var olive = new Color(0.16f, 0.18f, 0.12f, 0.94f);

            var speed = Label(canvas, "Speed", new Vector2(1f, 0f), new Vector2(-220f, 90f), new Vector2(380f, 90f), 64, cream);
            var seat = Label(canvas, "Seat", new Vector2(0f, 0f), new Vector2(380f, 60f), new Vector2(720f, 50f), 28, cream);
            var status = Label(canvas, "Status", new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(900f, 50f), 30, cream);

            var panel = new GameObject("MenuPanel", typeof(Image));
            panel.transform.SetParent(canvas, false);
            Place(panel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 520f));
            panel.GetComponent<Image>().color = olive;

            var title = Label(panel.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 205f), new Vector2(480f, 60f), 36, cream);
            title.text = "Тестовая трасса";

            var solo = MenuButton(panel.transform, "Ехать одному", 120f);
            var host = MenuButton(panel.transform, "Создать игру на двоих", 45f);

            var fieldObject = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            fieldObject.name = "Address";
            fieldObject.transform.SetParent(panel.transform, false);
            Place(fieldObject.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -35f), new Vector2(420f, 56f));
            var address = fieldObject.GetComponent<TMP_InputField>();
            address.pointSize = 26;
            address.text = "127.0.0.1";

            var join = MenuButton(panel.transform, "Подключиться по IP", -110f);
            var leave = MenuButton(panel.transform, "Завершить сессию", -190f);

            var menu = canvasObject.AddComponent<SessionMenu>();
            menu.Configure(session, actions, panel, solo, host, join, leave, address, status);
            canvasObject.AddComponent<DriveHud>().Configure(crew, speed, seat);
        }

        static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static TMP_Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, Color color)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            Place(label.rectTransform, anchor, position, size);
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = "";
            return label;
        }

        static Button MenuButton(Transform parent, string text, float y)
        {
            var buttonObject = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
            buttonObject.name = text;
            buttonObject.transform.SetParent(parent, false);
            Place(buttonObject.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(420f, 62f));
            buttonObject.GetComponent<Image>().color = new Color(0.83f, 0.66f, 0.32f);
            var label = buttonObject.GetComponentInChildren<TMP_Text>();
            label.text = text;
            label.fontSize = 28;
            label.color = new Color(0.12f, 0.11f, 0.08f);
            return buttonObject.GetComponent<Button>();
        }
    }
}
