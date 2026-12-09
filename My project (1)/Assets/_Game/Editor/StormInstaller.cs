using System.Collections.Generic;
using System.Linq;
using Game.Items;
using Game.Journey;
using Game.Player;
using Game.UI;
using Game.Vehicle;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Разово добавляет бурю: настройки, трассу и укрытие, стену пыли, прибор и зеркало, экраны.
    /// Существующее не пересоздаёт.
    /// </summary>
    public static class StormInstaller
    {
        const string ScenePath = "Assets/_Game/Scenes/TestTrack.unity";
        const string CarPath = "Assets/_Game/Prefabs/Car.prefab";
        const string PlayerPath = "Assets/_Game/Prefabs/Player.prefab";
        const string ConfigPath = "Assets/_Game/Data/StormConfig.asset";
        const string MaterialFolder = "Assets/_Game/Art/Materials";
        const string ShaderName = "Game/Dust Storm";
        const int CarLayer = 2;

        static readonly Color Cream = new(0.93f, 0.88f, 0.74f);

        [MenuItem("Game/Добавить бурю")]
        public static void Install()
        {
            var config = AssetDatabase.LoadAssetAtPath<StormConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<StormConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            var medKit = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/_Game/Data/Items/MedKit.asset");
            if (medKit.use == ItemUse.None)
            {
                medKit.use = ItemUse.MedKit;
                EditorUtility.SetDirty(medKit);
            }

            InstallPlayer();
            InstallCar();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(ScenePath);
            var route = Route();
            if (Object.FindAnyObjectByType<Storm>() == null)
                new GameObject("Storm", typeof(NetworkObject)).AddComponent<Storm>().Configure(config, route);
            BuildHangar(route);
            var radio = BuildView();
            BuildHud(radio);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Повторное открытие даёт новому NetworkObject в сцене постоянный идентификатор.
            scene = EditorSceneManager.OpenScene(ScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Буря добавлена.");
        }

        static void InstallPlayer()
        {
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                if (!player.TryGetComponent(out PlayerHealth _)) player.AddComponent<PlayerHealth>();
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
        }

        // Прибор бури на панели и зеркало заднего вида.
        static void InstallCar()
        {
            var car = PrefabUtility.LoadPrefabContents(CarPath);
            try
            {
                if (car.GetComponent<CarRadar>() != null) return;

                var dark = Material("RadarCase", "Universal Render Pipeline/Lit", m => m.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.05f)));
                var device = new GameObject("Radar").transform;
                device.SetParent(car.transform, false);
                device.localPosition = new Vector3(-0.11f, 0.69f, 0.42f);
                device.localScale = Vector3.one * 0.68f;
                Box(PrimitiveType.Cube, "Case", device, Vector3.zero, new Vector3(0.22f, 0.12f, 0.05f), dark);

                var screen = new GameObject("Screen").AddComponent<TextMeshPro>();
                screen.transform.SetParent(device, false);
                screen.transform.localPosition = new Vector3(0f, 0f, -0.027f);
                screen.rectTransform.sizeDelta = new Vector2(0.2f, 0.1f);
                screen.alignment = TextAlignmentOptions.Center;
                screen.enableAutoSizing = true;
                screen.fontSizeMin = 0.05f;
                screen.fontSizeMax = 1f;
                screen.text = "БУРЯ 900 м\n1:07";
                car.AddComponent<CarRadar>().Configure(screen);

                var texture = new RenderTexture(512, 160, 16) { name = "Mirror" };
                AssetDatabase.CreateAsset(texture, "Assets/_Game/Art/Mirror.renderTexture");
                var glass = Material("Mirror", "Universal Render Pipeline/Unlit", m =>
                {
                    m.SetTexture("_BaseMap", texture);
                    // Зеркало отражает: картинка слева направо перевёрнута.
                    m.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
                    m.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
                });

                var mirror = new GameObject("RearMirror").transform;
                mirror.SetParent(car.transform, false);
                mirror.localPosition = new Vector3(0f, 1.02f, 0.42f);
                mirror.localScale = Vector3.one * 0.82f;
                Box(PrimitiveType.Cube, "Frame", mirror, new Vector3(0f, 0f, 0.012f), new Vector3(0.36f, 0.125f, 0.02f), dark);
                Box(PrimitiveType.Quad, "Glass", mirror, Vector3.zero, new Vector3(0.34f, 0.106f, 1f), glass);

                var eye = new GameObject("MirrorCamera").AddComponent<Camera>();
                eye.transform.SetParent(car.transform, false);
                eye.transform.localPosition = new Vector3(0f, 1.45f, -1.3f);
                eye.transform.localEulerAngles = new Vector3(1f, 180f, 0f);
                eye.targetTexture = texture;
                eye.fieldOfView = 22f;
                eye.farClipPlane = 1500f;
                eye.enabled = false;

                foreach (var child in car.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = CarLayer;
                PrefabUtility.SaveAsPrefabAsset(car, CarPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(car);
            }
        }

        // Те же опорные точки, что у дороги тестовой трассы, от начала прямой до укрытия.
        static Vector3[] Route()
        {
            Vector3[] p =
            {
                new(0, 0, -40), new(0, 0, 120), new(0, 0, 220), new(25, 0, 275), new(80, 0, 300),
                new(140, 0, 280), new(160, 0, 220), new(125, 0, 165), new(150, 0, 100), new(130, 0, 35),
                new(100, 0, -20), new(105, 0, -75), new(70, 0, -110), new(25, 0, -100)
            };
            const int steps = 4;
            var route = new List<Vector3>();
            for (int i = 0; i < 10; i++)
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    int n = p.Length;
                    Vector3 p0 = p[(i - 1 + n) % n], p1 = p[i], p2 = p[i + 1], p3 = p[i + 2];
                    route.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t)
                                      + (-p0 + 3f * p1 - 3f * p2 + p3) * (t * t * t)));
                }
            route.Add(p[10]);
            return route.ToArray();
        }

        static void BuildHangar(Vector3[] route)
        {
            if (GameObject.Find("Shelter") != null) return;

            var concrete = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/Concrete.mat");
            var rust = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/Rust.mat");
            var root = new GameObject("Shelter").transform;
            Vector3 end = route[^1];
            root.SetPositionAndRotation(end, Quaternion.LookRotation(end - route[^2]));

            foreach (float x in new[] { -6.8f, 6.8f })
                Box(PrimitiveType.Cube, "Wall", root, new Vector3(x, 2.5f, 0f), new Vector3(0.6f, 5f, 18f), concrete, true);
            Box(PrimitiveType.Cube, "Roof", root, new Vector3(0f, 5.2f, 0f), new Vector3(14.6f, 0.4f, 18.4f), rust, true);
            Box(PrimitiveType.Cube, "Sign", root, new Vector3(0f, 4.4f, -9.1f), new Vector3(13f, 1.1f, 0.2f), rust);

            var title = new GameObject("Title").AddComponent<TextMeshPro>();
            title.transform.SetParent(root, false);
            title.transform.localPosition = new Vector3(0f, 4.4f, -9.22f);
            title.rectTransform.sizeDelta = new Vector2(12f, 1f);
            title.alignment = TextAlignmentOptions.Center;
            title.fontSize = 9f;
            title.color = Cream;
            title.text = "УКРЫТИЕ";

            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, 4.2f, 0f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.75f, 0.4f);
            lamp.range = 16f;
            lamp.intensity = 25f;
        }

        static Radio BuildView()
        {
            var existing = Object.FindAnyObjectByType<Radio>();
            if (existing != null) return existing;

            var root = new GameObject("StormView");
            var radio = root.AddComponent<Radio>();
            root.AddComponent<StormAudio>();

            var wall = new GameObject("Wall").transform;
            wall.SetParent(root.transform, false);
            var layers = new Renderer[3];
            for (int i = 0; i < layers.Length; i++)
            {
                int index = i;
                var material = Material($"StormWall{i}", ShaderName, m =>
                {
                    m.color = Color.Lerp(new Color(0.36f, 0.23f, 0.13f), new Color(0.17f, 0.11f, 0.09f), index / 2f);
                    m.SetFloat("_Seed", index * 13.7f);
                    m.SetVector("_Scale", new Vector4(24f, 3f, 0f, 0f));
                    m.SetVector("_Speed", new Vector4(0.015f * (index - 1), -0.02f - 0.008f * index, 0f, 0f));
                });
                // Передние клубы ниже, задние выше: у стены есть объём.
                float height = 95f + i * 40f;
                layers[i] = Box(PrimitiveType.Quad, $"Layer{i}", wall, new Vector3(0f, height * 0.5f - 4f, -i * 9f),
                    new Vector3(1200f + i * 150f, height, 1f), material).GetComponent<Renderer>();
                layers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var veilMaterial = Material("StormVeil", ShaderName, m =>
            {
                m.SetFloat("_Wall", 0f);
                m.SetFloat("_Noise", 0.15f);
                m.renderQueue = 2900;
            });
            var veil = Box(PrimitiveType.Sphere, "Veil", root.transform, Vector3.zero, Vector3.one * 500f, veilMaterial)
                .GetComponent<Renderer>();
            veil.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var bolt = new GameObject("Bolt").AddComponent<LineRenderer>();
            bolt.transform.SetParent(root.transform, false);
            bolt.useWorldSpace = true;
            bolt.widthMultiplier = 1.1f;
            bolt.sharedMaterial = Material("Lightning", ShaderName, m =>
            {
                m.color = new Color(0.85f, 0.9f, 1f);
                m.SetFloat("_Wall", 0f);
                m.SetFloat("_Noise", 0f);
                m.renderQueue = 3050;
            });

            var sun = GameObject.Find("Sun").GetComponent<Light>();
            var car = Object.FindAnyObjectByType<CarRadar>().transform;
            var mirror = car.Find("MirrorCamera").GetComponent<Camera>();
            root.AddComponent<StormView>().Configure(wall, layers, veil, sun, Dust(root.transform), bolt, mirror,
                new[] { car.Find("DriverEye"), car.Find("NavigatorEye") });
            return radio;
        }

        static ParticleSystem Dust(Transform parent)
        {
            var dust = new GameObject("Dust").AddComponent<ParticleSystem>();
            dust.transform.SetParent(parent, false);

            var main = dust.main;
            main.playOnAwake = false;
            main.startLifetime = 1.6f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.5f);
            main.startColor = new Color(0.55f, 0.4f, 0.25f, 0.55f);
            main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 8f, 24f);

            var velocity = dust.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(4f, 11f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.5f, 1f);
            velocity.z = new ParticleSystem.MinMaxCurve(6f, 14f);

            var emission = dust.emission;
            emission.rateOverTime = 0f;

            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/Steam.mat");
            return dust;
        }

        static void BuildHud(Radio radio)
        {
            if (Object.FindAnyObjectByType<StormHud>() != null) return;

            var canvas = Object.FindAnyObjectByType<DriveHud>().transform;
            var distance = Label(canvas, "StormDistance", new Vector2(0.5f, 1f), new Vector2(0f, -105f), new Vector2(900f, 50f), 34);
            var health = Label(canvas, "Health", new Vector2(0f, 0f), new Vector2(180f, 125f), new Vector2(320f, 45f), 30);
            var subtitles = Label(canvas, "Radio", new Vector2(0.5f, 0f), new Vector2(0f, 215f), new Vector2(1200f, 90f), 32);

            var panel = new GameObject("EndPanel", typeof(Image));
            panel.transform.SetParent(canvas, false);
            Place(panel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 400f));
            panel.GetComponent<Image>().color = new Color(0.12f, 0.1f, 0.08f, 0.95f);
            var title = Label(panel.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(680f, 70f), 52);
            var reason = Label(panel.transform, "Reason", new Vector2(0.5f, 0.5f), new Vector2(0f, 55f), new Vector2(660f, 80f), 30);
            var retry = MenuButton(panel.transform, "Повторить выезд", -50f);
            var menu = MenuButton(panel.transform, "Главное меню", -125f);

            canvas.Find("MenuPanel").SetAsLastSibling();
            var camera = Object.FindAnyObjectByType<VehicleCamera>();
            canvas.gameObject.AddComponent<StormHud>()
                .Configure(radio, camera, distance, health, subtitles, panel, title, reason, retry, menu);
        }

        static GameObject Box(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale,
            Material material, bool solid = false)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(shape.GetComponent<Collider>());
            return shape;
        }

        static Material Material(string name, string shader, System.Action<Material> setup)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            setup(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static TMP_Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float fontSize)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            Place(label.rectTransform, anchor, position, size);
            label.fontSize = fontSize;
            label.color = Cream;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = "";
            return label;
        }

        static Button MenuButton(Transform parent, string text, float y)
        {
            var button = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
            button.name = text;
            button.transform.SetParent(parent, false);
            Place(button.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(440f, 62f));
            button.GetComponent<Image>().color = new Color(0.83f, 0.66f, 0.32f);
            var label = button.GetComponentInChildren<TMP_Text>();
            label.text = text;
            label.fontSize = 28;
            label.color = new Color(0.12f, 0.11f, 0.08f);
            return button.GetComponent<Button>();
        }
    }
}
