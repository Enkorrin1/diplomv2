using System;
using System.Linq;
using Game.Items;
using Game.Player;
using Game.UI;
using Game.Vehicle;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Разово добавляет узлы машины, ремонт руками и всё нужное для их проверки на трассе.
    /// Существующее не пересоздаёт.
    /// </summary>
    public static class CarSystemsInstaller
    {
        const string ScenePath = "Assets/_Game/Scenes/TestTrack.unity";
        const string CarPath = "Assets/_Game/Prefabs/Car.prefab";
        const string PlayerPath = "Assets/_Game/Prefabs/Player.prefab";
        const string ConfigPath = "Assets/_Game/Data/CarSystemsConfig.asset";
        const string DefinitionFolder = "Assets/_Game/Data/Items";
        const string ItemFolder = "Assets/_Game/Prefabs/Items";
        const string MaterialFolder = "Assets/_Game/Art/Materials";
        const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";
        const int CarLayer = 2;

        static readonly FootModeInstaller.Spec Wrench = new()
        {
            name = "Wrench", title = "Гаечный ключ", model = "Item_Wrench", kind = 7, width = 1, depth = 1, stack = 1,
            height = 0.03f, mass = 1f
        };

        static readonly FootModeInstaller.Spec Battery = new()
        {
            name = "Battery", title = "Аккумулятор", model = "Item_Battery", kind = 8, large = true, width = 1, depth = 1,
            stack = 1, height = 0.24f, mass = 15f
        };

        [MenuItem("Game/Добавить узлы машины и ремонт")]
        public static void Install()
        {
            var config = AssetDatabase.LoadAssetAtPath<CarSystemsConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CarSystemsConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            var wrench = FootModeInstaller.BuildItem(Wrench);
            var battery = FootModeInstaller.BuildItem(Battery);
            SetUse("Canister", ItemUse.Fuel, 10f);
            SetUse("WaterJug", ItemUse.Coolant, 5f);
            SetUse("OilCan", ItemUse.Oil, 3f);
            SetUse("RepairKit", ItemUse.RepairKit, 0f);
            SetUse("SpareWheel", ItemUse.Wheel, 1f);
            SetUse("Wrench", ItemUse.Wrench, 0f);
            SetUse("Battery", ItemUse.Battery, 1f);
            AssetDatabase.SaveAssets();

            InstallCar(config);
            var wheel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ItemFolder}/SpareWheel.prefab");
            InstallPlayer(wheel.GetComponent<WorldItem>(), battery.GetComponent<WorldItem>());

            var scene = EditorSceneManager.OpenScene(ScenePath);
            RegisterPrefabs(wheel, battery);
            PlaceItem(wrench, new Vector3(-2.2f, 0.1f, -2f));
            PlaceItem(battery, new Vector3(-3.2f, 0.1f, -2.4f));
            BuildDebris();
            InstallHud();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Повторное открытие даёт новым NetworkObject в сцене постоянный идентификатор.
            scene = EditorSceneManager.OpenScene(ScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Узлы машины и ремонт добавлены.");
        }

        static void SetUse(string name, ItemUse use, float capacity)
        {
            var definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{DefinitionFolder}/{name}.asset");
            if (definition.use != ItemUse.None) return;
            definition.use = use;
            definition.capacity = capacity;
            EditorUtility.SetDirty(definition);
        }

        static Transform Find(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)
            ?? throw new InvalidOperationException($"В модели машины нет объекта {name}");

        static void InstallCar(CarSystemsConfig config)
        {
            var car = PrefabUtility.LoadPrefabContents(CarPath);
            try
            {
                if (car.GetComponent<CarSystems>() != null) return;
                var model = car.transform.Find("Model").gameObject;

                car.AddComponent<CarSystems>().Configure(config);
                var headlights = new[] { Headlight(car.transform, "LightL", -0.62f), Headlight(car.transform, "LightR", 0.62f) };
                car.AddComponent<CarEffects>().Configure(Find(model, "Hood"), Find(model, "Battery").gameObject,
                    Steam(car.transform), headlights);
                car.GetComponent<CarDashboard>().ConfigureGauges(Find(model, "Needle_Fuel"), Find(model, "Needle_Temp"));

                Zone(car.transform, "ZoneHood", CarZoneKind.Hood, 0, new Vector3(0f, 0.38f, 2.24f), new Vector3(1.6f, 0.2f, 0.2f));
                Zone(car.transform, "ZoneRadiator", CarZoneKind.Radiator, 0, new Vector3(0f, 0.15f, 2.02f), new Vector3(0.95f, 0.3f, 0.2f));
                Zone(car.transform, "ZoneCoolant", CarZoneKind.CoolantCap, 0, new Vector3(0.3f, 0.36f, 1.99f), new Vector3(0.18f, 0.14f, 0.18f));
                Zone(car.transform, "ZoneOil", CarZoneKind.OilCap, 0, new Vector3(0f, 0.37f, 1.5f), new Vector3(0.2f, 0.16f, 0.2f));
                Zone(car.transform, "ZoneEngine", CarZoneKind.Engine, 0, new Vector3(0f, 0.17f, 1.34f), new Vector3(0.55f, 0.32f, 0.6f));
                Zone(car.transform, "ZoneBattery", CarZoneKind.Battery, 0, new Vector3(-0.55f, 0.14f, 1.28f), new Vector3(0.32f, 0.28f, 0.38f));
                Zone(car.transform, "ZoneFuel", CarZoneKind.FuelCap, 0, new Vector3(-0.97f, 0.29f, -1.88f), new Vector3(0.14f, 0.24f, 0.24f));
                for (int i = 0; i < CarState.WheelCount; i++)
                {
                    var anchor = car.transform.Find($"Anchor{i}").localPosition;
                    Zone(car.transform, $"ZoneWheel{i}", CarZoneKind.Wheel, i,
                        new Vector3(Mathf.Sign(anchor.x) * 1.0f, -0.25f, anchor.z), new Vector3(0.22f, 0.64f, 0.7f));
                }

                foreach (var child in car.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = CarLayer;
                PrefabUtility.SaveAsPrefabAsset(car, CarPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(car);
            }
        }

        static void Zone(Transform car, string name, CarZoneKind kind, int index, Vector3 position, Vector3 size)
        {
            var zone = new GameObject(name);
            zone.transform.SetParent(car, false);
            zone.transform.localPosition = position;
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var carZone = zone.AddComponent<CarZone>();
            carZone.kind = kind;
            carZone.index = index;
        }

        static Light Headlight(Transform car, string name, float x)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(car, false);
            light.transform.localPosition = new Vector3(x, 0.22f, 2.42f);
            light.transform.localEulerAngles = new Vector3(5f, 0f, 0f);
            light.type = LightType.Spot;
            light.spotAngle = 70f;
            light.innerSpotAngle = 35f;
            light.color = new Color(1f, 0.92f, 0.75f);
            light.enabled = false;
            return light;
        }

        static ParticleSystem Steam(Transform car)
        {
            var steam = new GameObject("Steam").AddComponent<ParticleSystem>();
            steam.transform.SetParent(car, false);
            steam.transform.localPosition = new Vector3(0f, 0.4f, 1.85f);
            steam.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);

            var main = steam.main;
            main.playOnAwake = false;
            main.startLifetime = 1.8f;
            main.startSpeed = 1.1f;
            main.startSize = 0.55f;
            main.startColor = new Color(0.85f, 0.85f, 0.85f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var shape = steam.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.25f;

            var size = steam.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.5f));

            var color = steam.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;

            var renderer = steam.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SteamMaterial();
            return steam;
        }

        static Material SteamMaterial()
        {
            const string path = MaterialFolder + "/Steam.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void InstallPlayer(WorldItem wheel, WorldItem battery)
        {
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                // Unity сама добавляет PlayerWork по RequireComponent, но без ссылок на вещи.
                if (!player.TryGetComponent(out PlayerWork work)) work = player.AddComponent<PlayerWork>();
                if (work.IsConfigured) return;
                work.Configure(wheel, battery);
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
        }

        // Снятые колесо и аккумулятор создаются во время игры, поэтому сеть должна знать их префабы.
        static void RegisterPrefabs(params GameObject[] prefabs)
        {
            var network = Object.FindAnyObjectByType<NetworkManager>();
            var lists = network.NetworkConfig.Prefabs.NetworkPrefabsLists;
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
            if (list == null) throw new InvalidOperationException("Нет списка сетевых префабов.");

            foreach (var prefab in prefabs)
                if (!list.Contains(prefab))
                    list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);

            if (!lists.Contains(list)) lists.Add(list);
            EditorUtility.SetDirty(network);
        }

        static void PlaceItem(GameObject prefab, Vector3 spot)
        {
            var definition = prefab.GetComponent<WorldItem>().Definition;
            if (Object.FindObjectsByType<WorldItem>().Any(i => i.Definition == definition)) return;

            var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            item.transform.position = spot;
            var world = item.GetComponent<WorldItem>();
            world.AssignId(Guid.NewGuid().ToString("N"));
            PrefabUtility.RecordPrefabInstancePropertyModifications(world);
        }

        // Полоса обломков на правой половине дороги: наехал — пробил, объехал — цел.
        static void BuildDebris()
        {
            if (GameObject.Find("Debris") != null) return;

            var rust = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/Rust.mat");
            var root = new GameObject("Debris").transform;
            root.position = new Vector3(2.75f, 0f, 140f);

            var strip = new GameObject("Strip");
            strip.transform.SetParent(root, false);
            var box = strip.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.015f, 0f);
            box.size = new Vector3(5f, 0.03f, 7f);
            var surface = strip.AddComponent<DriveSurface>();
            surface.grip = 0.85f;
            surface.tyreWear = 0.25f;

            var random = new System.Random(7);
            for (int i = 0; i < 70; i++)
            {
                var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(shard.GetComponent<Collider>());
                shard.name = "Shard";
                shard.transform.SetParent(root, false);
                shard.transform.localPosition = new Vector3((float)random.NextDouble() * 4.8f - 2.4f, 0.05f,
                    (float)random.NextDouble() * 6.8f - 3.4f);
                shard.transform.localEulerAngles = new Vector3(random.Next(-35, 35), random.Next(0, 360), random.Next(-35, 35));
                shard.transform.localScale = new Vector3(0.05f, 0.04f, 0.15f + (float)random.NextDouble() * 0.3f);
                shard.GetComponent<Renderer>().sharedMaterial = rust;
            }
        }

        static void InstallHud()
        {
            if (Object.FindAnyObjectByType<CarStatusHud>() != null) return;

            var canvas = Object.FindAnyObjectByType<DriveHud>().transform;
            var cream = new Color(0.93f, 0.88f, 0.74f);
            var gauges = Label(canvas, "Gauges", new Vector2(1f, 0f), new Vector2(-260f, 165f), new Vector2(460f, 45f), 28, cream);
            var warnings = Label(canvas, "Warnings", new Vector2(0f, 1f), new Vector2(300f, -220f), new Vector2(560f, 360f), 28,
                new Color(1f, 0.68f, 0.25f));
            warnings.alignment = TextAlignmentOptions.TopLeft;
            canvas.Find("MenuPanel").SetAsLastSibling();
            canvas.gameObject.AddComponent<CarStatusHud>().Configure(gauges, warnings);
        }

        static TMP_Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, Color color)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = size;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = "";
            return label;
        }
    }
}
