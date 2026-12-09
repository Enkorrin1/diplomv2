using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Items;
using Game.Journey;
using Game.Station;
using Game.UI;
using Game.Vehicle;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Разово добавляет СТО «Северная», торговлю, детали машины, короткую дорогу с ценным грузом
    /// и экраны. Если СТО уже есть в сцене, сцену не трогает.
    /// </summary>
    public static class StationInstaller
    {
        const string ScenePath = "Assets/_Game/Scenes/TestTrack.unity";
        const string CarPath = "Assets/_Game/Prefabs/Car.prefab";
        const string ActionsPath = "Assets/_Game/Data/GameControls.inputactions";
        const string ConfigPath = "Assets/_Game/Data/StationConfig.asset";
        const string CatalogPath = "Assets/_Game/Data/Parts/Catalog.asset";
        const string PartFolder = "Assets/_Game/Data/Parts";
        const string DefinitionFolder = "Assets/_Game/Data/Items";
        const string ItemFolder = "Assets/_Game/Prefabs/Items";
        const string MaterialFolder = "Assets/_Game/Art/Materials";
        const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";
        const int CarLayer = 2;

        const float GateSouth = -34f, GateNorth = 8f, HalfWidth = 12f;

        static readonly Color Cream = new(0.93f, 0.88f, 0.74f);

        // ---------- детали и вещи ----------

        struct Part
        {
            public byte id;
            public string asset, title, plus, minus;
            public PartSlot slot;
            public bool factory;
            public int price;
            public float mass;
            public Vector3 size;
            public Action<PartDefinition> effect;
        }

        static readonly Part[] Parts =
        {
            new() { id = 1, asset = "EngineStock", title = "Двигатель заводской", slot = PartSlot.Engine, factory = true, price = 100,
                mass = 40f, size = new Vector3(0.7f, 0.5f, 0.65f), effect = _ => { } },
            new() { id = 2, asset = "RadiatorStock", title = "Радиатор заводской", slot = PartSlot.Radiator, factory = true, price = 60,
                mass = 8f, size = new Vector3(0.85f, 0.45f, 0.14f), effect = _ => { } },
            new() { id = 3, asset = "WheelsStock", title = "Колёса дорожные", slot = PartSlot.Wheels, factory = true, price = 60,
                mass = 30f, size = new Vector3(0.75f, 0.45f, 0.75f), effect = _ => { } },
            new() { id = 4, asset = "EngineThrifty", title = "Двигатель экономный", slot = PartSlot.Engine, price = 220, mass = 38f,
                size = new Vector3(0.65f, 0.45f, 0.6f), plus = "расход −25 %", minus = "тяга −10 %",
                effect = p => { p.fuel = 0.75f; p.power = 0.9f; } },
            new() { id = 5, asset = "EngineForced", title = "Двигатель форсированный", slot = PartSlot.Engine, price = 260, mass = 45f,
                size = new Vector3(0.8f, 0.6f, 0.7f), plus = "тяга +20 %", minus = "расход +25 %, греется сильнее",
                effect = p => { p.power = 1.2f; p.fuel = 1.25f; p.heat = 1.2f; } },
            new() { id = 6, asset = "RadiatorStrong", title = "Радиатор усиленный", slot = PartSlot.Radiator, price = 120, mass = 16f,
                size = new Vector3(0.95f, 0.55f, 0.24f), plus = "охлаждение +40 %", minus = "тяжелее на 8 кг",
                effect = p => { p.cooling = 1.4f; p.mass = 8f; } },
            new() { id = 7, asset = "WheelsMud", title = "Колёса грязевые", slot = PartSlot.Wheels, price = 140, mass = 34f,
                size = new Vector3(0.85f, 0.55f, 0.85f), plus = "держат грунт и меньше вязнут", minus = "больше расход, хуже на асфальте",
                effect = p => { p.dirtGrip = 1.4f; p.roadGrip = 0.9f; p.fuel = 1.08f; } },
            new() { id = 8, asset = "WheelsStrong", title = "Колёса усиленные", slot = PartSlot.Wheels, price = 160, mass = 42f,
                size = new Vector3(0.78f, 0.5f, 0.78f), plus = "прокол втрое реже", minus = "хуже разгон",
                effect = p => { p.tyreWear = 0.33f; p.power = 0.93f; p.mass = 12f; } },
            new() { id = 9, asset = "Underbody", title = "Защита днища", slot = PartSlot.Underbody, price = 110, mass = 35f,
                size = new Vector3(1.1f, 0.12f, 0.9f), plus = "камни не бьют масло и каркас", minus = "тяжелее на 35 кг",
                effect = p => { p.rockProtection = 0.95f; p.mass = 35f; } },
            new() { id = 10, asset = "Ram", title = "Бампер-таран", slot = PartSlot.Bumper, price = 150, mass = 45f,
                size = new Vector3(1.4f, 0.32f, 0.24f), plus = "передок и радиатор целее при ударе", minus = "тяжелее на 45 кг",
                effect = p => { p.frontDamage = 0.4f; p.mass = 45f; } }
        };

        struct Loot
        {
            public string asset, title;
            public int kind, value, width, depth;
            public bool large;
            public float mass;
            public Vector3 size;
            public Color color;
        }

        static readonly Loot[] Loots =
        {
            new() { asset = "RadioParts", title = "Радиодетали", kind = 31, value = 35, width = 1, depth = 1, mass = 3f,
                size = new Vector3(0.34f, 0.2f, 0.26f), color = new Color(0.2f, 0.35f, 0.45f) },
            new() { asset = "AirFilter", title = "Воздушный фильтр", kind = 32, value = 25, width = 1, depth = 1, mass = 2f,
                size = new Vector3(0.28f, 0.22f, 0.28f), color = new Color(0.75f, 0.68f, 0.45f) },
            new() { asset = "ToolBag", title = "Сумка инструментов", kind = 33, value = 40, width = 1, depth = 1, mass = 7f,
                size = new Vector3(0.45f, 0.2f, 0.24f), color = new Color(0.45f, 0.22f, 0.12f) },
            new() { asset = "Generator", title = "Генератор", kind = 40, value = 400, width = 2, depth = 2, large = true, mass = 90f,
                size = new Vector3(0.9f, 0.6f, 0.7f), color = new Color(0.8f, 0.55f, 0.08f) }
        };

        static readonly (string asset, int value)[] Goods =
        {
            ("Canister", 25), ("SpareWheel", 60), ("RepairKit", 40), ("MedKit", 35),
            ("WaterJug", 10), ("OilCan", 15), ("Wrench", 20), ("Battery", 70)
        };

        [MenuItem("Game/Добавить СТО")]
        public static void Install()
        {
            foreach (string folder in new[] { PartFolder, ItemFolder, DefinitionFolder }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            var config = Asset<StationConfig>(ConfigPath);
            var definitions = new PartDefinition[Parts.Length];
            var partPrefabs = new GameObject[Parts.Length];
            for (int i = 0; i < Parts.Length; i++)
            {
                definitions[i] = BuildPart(Parts[i]);
                partPrefabs[i] = BuildPartItem(Parts[i], definitions[i]);
            }
            var catalog = Asset<PartCatalog>(CatalogPath);
            catalog.parts = definitions;
            EditorUtility.SetDirty(catalog);

            var loot = Loots.ToDictionary(l => l.asset, BuildLoot);
            foreach (var (asset, value) in Goods)
            {
                var definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{DefinitionFolder}/{asset}.asset");
                if (definition.value != 0) continue;
                definition.value = value;
                EditorUtility.SetDirty(definition);
            }
            var storm = AssetDatabase.LoadAssetAtPath<StormConfig>("Assets/_Game/Data/StormConfig.asset");
            if (storm.lineArrived.Contains("под крышей"))
            {
                storm.lineArrived = "«Маяк»: ты на «Северной». Загоняй машину и глуши.";
                EditorUtility.SetDirty(storm);
            }
            AssetDatabase.SaveAssets();
            InstallCar(catalog, definitions);

            var scene = EditorSceneManager.OpenScene(ScenePath);
            var goods = Goods.ToDictionary(g => g.asset,
                g => AssetDatabase.LoadAssetAtPath<GameObject>($"{ItemFolder}/{g.asset}.prefab"));
            Register(goods.Values.Concat(partPrefabs).Concat(loot.Values));

            if (Object.FindAnyObjectByType<Expedition>() == null)
            {
                var route = Route();
                var branch = Spline(new Vector3[]
                {
                    new(0, 0, 150), new(18, 0, 163), new(45, 0, 161), new(75, 0, 143), new(105, 0, 121),
                    new(130, 0, 105), new(150, 0, 100)
                }, 5);
                float from = RouteMath.Progress(route, branch[0], 0f, float.MaxValue);
                float to = RouteMath.Progress(route, branch[^1], 0f, float.MaxValue);
                var stormObject = Object.FindAnyObjectByType<Storm>();
                stormObject.Configure(storm, route);
                stormObject.ConfigureLoop(branch, from, to, true);
                EditorUtility.SetDirty(stormObject);

                var shelter = GameObject.Find("Shelter");
                if (shelter != null) Object.DestroyImmediate(shelter);
                var ground = GameObject.Find("Ground").GetComponent<DriveSurface>();
                ground.dirt = true;
                EditorUtility.SetDirty(ground);
                ClearPosts(branch);

                var offers = new List<Expedition.Offer>();
                var caches = new[] { new Vector3(-10f, 0f, 105f), new Vector3(171f, 0f, 232f) };
                int id = 1;
                BuildHall(goods, partPrefabs, offers, ref id);
                BuildRoadside(branch, loot, caches, ref id);
                BuildRecon(route, branch, caches, to - from);

                var expedition = new GameObject("Expedition", typeof(NetworkObject));
                expedition.AddComponent<Wallet>();
                expedition.AddComponent<Expedition>().Configure(config,
                    Box(-HalfWidth, HalfWidth, GateSouth + 3f, GateNorth + 4f),
                    Box(-HalfWidth, -6f, -28f, -9f),
                    offers.ToArray(), new Vector3(7.5f, 0.1f, -12f),
                    partPrefabs.Select(p => p.GetComponent<WorldItem>()).ToArray(),
                    loot["Generator"].GetComponent<WorldItem>(), caches);
                BuildHud();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Повторное открытие даёт новым NetworkObject в сцене постоянный идентификатор.
            scene = EditorSceneManager.OpenScene(ScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("СТО добавлено.");
        }

        static Bounds Box(float minX, float maxX, float minZ, float maxZ) =>
            new(new Vector3((minX + maxX) * 0.5f, 1.5f, (minZ + maxZ) * 0.5f), new Vector3(maxX - minX, 5f, maxZ - minZ));

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static Material Mat(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static PartDefinition BuildPart(Part part)
        {
            string path = $"{PartFolder}/{part.asset}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<PartDefinition>(path);
            if (definition != null) return definition;
            definition = ScriptableObject.CreateInstance<PartDefinition>();
            definition.id = part.id;
            definition.slot = part.slot;
            definition.title = part.title;
            definition.plus = part.plus;
            definition.minus = part.minus;
            definition.factory = part.factory;
            definition.price = part.price;
            part.effect(definition);
            AssetDatabase.CreateAsset(definition, path);
            return definition;
        }

        static GameObject BuildPartItem(Part part, PartDefinition definition) =>
            BuildItem("Part_" + part.asset, part.size, part.mass, item =>
            {
                item.kind = 20 + part.id;
                item.title = part.title;
                item.large = true;
                item.width = 2;
                item.depth = part.slot is PartSlot.Radiator or PartSlot.Bumper ? 1 : 2;
                item.stack = 1;
                item.use = ItemUse.Part;
                item.part = definition;
            }, model => PartShape(model, part.slot, part.size, part.factory));

        static GameObject BuildLoot(Loot loot) =>
            BuildItem(loot.asset, loot.size, loot.mass, item =>
            {
                item.kind = loot.kind;
                item.title = loot.title;
                item.large = loot.large;
                item.width = loot.width;
                item.depth = loot.depth;
                item.stack = 1;
                item.value = loot.value;
                item.loot = true;
            }, model =>
            {
                var body = Mat("Loot_" + loot.asset, loot.color);
                var metal = Mat("Metal", new Color(0.5f, 0.48f, 0.45f));
                Shape(PrimitiveType.Cube, "Body", model, new Vector3(0f, loot.size.y * 0.45f, 0f),
                    new Vector3(loot.size.x, loot.size.y * 0.9f, loot.size.z), body);
                Shape(PrimitiveType.Cube, "Handle", model, new Vector3(0f, loot.size.y * 0.95f, 0f),
                    new Vector3(loot.size.x * 0.6f, loot.size.y * 0.1f, 0.05f), metal);
                if (!loot.large) return;
                Shape(PrimitiveType.Cylinder, "Drum", model, new Vector3(loot.size.x * 0.5f, loot.size.y * 0.45f, 0f),
                    new Vector3(loot.size.y * 0.7f, 0.04f, loot.size.y * 0.7f), metal, new Vector3(0f, 0f, 90f));
            });

        static void PartShape(Transform model, PartSlot slot, Vector3 size, bool factory)
        {
            var metal = Mat("Metal", new Color(0.5f, 0.48f, 0.45f));
            var dark = Mat("Rubber", new Color(0.04f, 0.04f, 0.04f));
            var paint = factory ? Mat("PartStock", new Color(0.3f, 0.3f, 0.3f)) : Mat("PartNew", new Color(0.55f, 0.18f, 0.1f));
            float x = size.x, y = size.y, z = size.z;

            switch (slot)
            {
                case PartSlot.Engine:
                    Shape(PrimitiveType.Cube, "Block", model, new Vector3(0f, y * 0.35f, 0f), new Vector3(x, y * 0.7f, z * 0.8f), metal);
                    Shape(PrimitiveType.Cube, "Head", model, new Vector3(0f, y * 0.82f, 0f), new Vector3(x * 0.7f, y * 0.3f, z * 0.5f), paint);
                    for (int i = -1; i <= 1; i++)
                        Shape(PrimitiveType.Cylinder, "Pipe", model, new Vector3(i * x * 0.25f, y * 0.45f, z * 0.45f),
                            new Vector3(0.09f, z * 0.1f, 0.09f), dark, new Vector3(90f, 0f, 0f));
                    break;
                case PartSlot.Radiator:
                    Shape(PrimitiveType.Cube, "Core", model, new Vector3(0f, y * 0.5f, 0f), new Vector3(x * 0.9f, y * 0.85f, z * 0.6f), dark);
                    Shape(PrimitiveType.Cube, "Top", model, new Vector3(0f, y * 0.95f, 0f), new Vector3(x, y * 0.1f, z), paint);
                    Shape(PrimitiveType.Cube, "Bottom", model, new Vector3(0f, y * 0.05f, 0f), new Vector3(x, y * 0.1f, z), paint);
                    break;
                case PartSlot.Wheels:
                    for (int i = 0; i < 2; i++)
                    {
                        Shape(PrimitiveType.Cylinder, "Tyre", model, new Vector3(0f, y * (0.25f + 0.5f * i), 0f),
                            new Vector3(x, y * 0.22f, z), dark);
                        Shape(PrimitiveType.Cylinder, "Disc", model, new Vector3(0f, y * (0.25f + 0.5f * i), 0f),
                            new Vector3(x * 0.45f, y * 0.235f, z * 0.45f), paint);
                    }
                    break;
                case PartSlot.Underbody:
                    Shape(PrimitiveType.Cube, "Plate", model, new Vector3(0f, y * 0.4f, 0f), new Vector3(x, y * 0.8f, z), metal);
                    foreach (float side in new[] { -0.3f, 0f, 0.3f })
                        Shape(PrimitiveType.Cube, "Rib", model, new Vector3(side * x, y * 0.9f, 0f), new Vector3(0.07f, y * 0.2f, z), paint);
                    break;
                default:
                    Shape(PrimitiveType.Cube, "Beam", model, new Vector3(0f, y * 0.5f, 0f), new Vector3(x, y * 0.35f, z * 0.5f), paint);
                    foreach (float side in new[] { -0.42f, -0.14f, 0.14f, 0.42f })
                        Shape(PrimitiveType.Cube, "Tooth", model, new Vector3(side * x, y * 0.5f, z * 0.25f),
                            new Vector3(0.09f, y, z * 0.35f), metal);
                    break;
            }
        }

        static GameObject BuildItem(string name, Vector3 size, float mass, Action<ItemDefinition> setup, Action<Transform> model)
        {
            string path = $"{ItemFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var definition = Asset<ItemDefinition>($"{DefinitionFolder}/{name}.asset");
            setup(definition);
            definition.height = size.y;
            definition.mass = mass;
            EditorUtility.SetDirty(definition);

            var item = new GameObject(name);
            var visual = new GameObject("Model").transform;
            visual.SetParent(item.transform, false);
            model(visual);

            var box = item.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size;
            var body = item.AddComponent<Rigidbody>();
            body.mass = mass;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            item.AddComponent<NetworkObject>();
            item.AddComponent<WorldItem>().Configure(definition);

            var prefab = PrefabUtility.SaveAsPrefabAsset(item, path);
            Object.DestroyImmediate(item);
            return prefab;
        }

        // Всё, что появляется во время игры, сеть должна знать заранее.
        static void Register(IEnumerable<GameObject> prefabs)
        {
            var network = Object.FindAnyObjectByType<NetworkManager>();
            var lists = network.NetworkConfig.Prefabs.NetworkPrefabsLists;
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
            foreach (var prefab in prefabs)
                if (!list.Contains(prefab))
                    list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            if (!lists.Contains(list)) lists.Add(list);
            EditorUtility.SetDirty(network);
        }

        // ---------- машина ----------

        static void InstallCar(PartCatalog catalog, PartDefinition[] parts)
        {
            var car = PrefabUtility.LoadPrefabContents(CarPath);
            try
            {
                if (car.GetComponent<PartVisuals>() != null) return;
                car.GetComponent<CarSystems>().ConfigureParts(catalog);

                var metal = Mat("Metal", new Color(0.5f, 0.48f, 0.45f));
                var dark = Mat("Rubber", new Color(0.04f, 0.04f, 0.04f));
                var paint = Mat("PartNew", new Color(0.55f, 0.18f, 0.1f));
                PartDefinition Of(string asset) => parts[Array.FindIndex(Parts, p => p.asset == asset)];
                var visuals = new List<PartVisuals.Visual>();
                Transform Add(string asset, Transform parent, string name)
                {
                    var root = new GameObject(name).transform;
                    root.SetParent(parent, false);
                    visuals.Add(new PartVisuals.Visual { part = Of(asset), model = root.gameObject });
                    return root;
                }

                var scoop = Add("EngineForced", car.transform.Find("Model/Hood"), "Scoop");
                scoop.position = car.transform.TransformPoint(0f, 0.55f, 1.45f);
                Shape(PrimitiveType.Cube, "Intake", scoop, Vector3.zero, new Vector3(0.5f, 0.14f, 0.55f), paint);
                Shape(PrimitiveType.Cube, "Mouth", scoop, new Vector3(0f, 0f, 0.29f), new Vector3(0.42f, 0.08f, 0.02f), dark);

                var grille = Add("RadiatorStrong", car.transform, "Grille");
                for (int i = -3; i <= 3; i++)
                    Shape(PrimitiveType.Cube, "Bar", grille, new Vector3(i * 0.12f, 0.16f, 2.29f), new Vector3(0.035f, 0.28f, 0.03f), metal);

                var guard = Add("Underbody", car.transform, "Guard");
                Shape(PrimitiveType.Cube, "Plate", guard, new Vector3(0f, -0.14f, 0.1f), new Vector3(1.55f, 0.07f, 3.4f), metal);
                foreach (float x in new[] { -0.92f, 0.92f })
                    Shape(PrimitiveType.Cube, "Skirt", guard, new Vector3(x, -0.08f, 0f), new Vector3(0.07f, 0.13f, 1.8f), paint);

                var ram = Add("Ram", car.transform, "RamBumper");
                Shape(PrimitiveType.Cube, "Beam", ram, new Vector3(0f, 0.05f, 2.42f), new Vector3(1.95f, 0.18f, 0.16f), paint);
                foreach (float x in new[] { -0.8f, -0.4f, 0.4f, 0.8f })
                    Shape(PrimitiveType.Cube, "Post", ram, new Vector3(x, 0.18f, 2.47f), new Vector3(0.1f, 0.48f, 0.1f), metal);

                for (int i = 0; i < CarState.WheelCount; i++)
                {
                    var wheel = car.transform.Find($"Wheel{i}");
                    float side = Mathf.Sign(wheel.localPosition.x);

                    var mud = Add("WheelsMud", wheel, "Mud");
                    for (int lug = 0; lug < 10; lug++)
                    {
                        float angle = lug * 36f;
                        Vector3 radial = Quaternion.Euler(angle, 0f, 0f) * Vector3.up;
                        Shape(PrimitiveType.Cube, "Lug", mud, radial * 0.36f, new Vector3(0.3f, 0.07f, 0.09f), dark,
                            new Vector3(angle, 0f, 0f));
                    }

                    var steel = Add("WheelsStrong", wheel, "Steel");
                    Shape(PrimitiveType.Cylinder, "Disc", steel, new Vector3(side * 0.15f, 0f, 0f), new Vector3(0.46f, 0.02f, 0.46f), paint,
                        new Vector3(0f, 0f, 90f));
                }

                car.AddComponent<PartVisuals>().Configure(visuals.ToArray());
                foreach (var child in car.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = CarLayer;
                PrefabUtility.SaveAsPrefabAsset(car, CarPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(car);
            }
        }

        // ---------- дороги ----------

        static readonly Vector3[] Loop =
        {
            new(0, 0, -40), new(0, 0, 120), new(0, 0, 220), new(25, 0, 275), new(80, 0, 300),
            new(140, 0, 280), new(160, 0, 220), new(125, 0, 165), new(150, 0, 100), new(130, 0, 35),
            new(100, 0, -20), new(105, 0, -75), new(70, 0, -110), new(25, 0, -100)
        };

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t) =>
            0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t)
                    + (-p0 + 3f * p1 - 3f * p2 + p3) * (t * t * t));

        // Петля той же формы, что дорога: начинается в зале СТО и приходит в него с юга.
        static Vector3[] Route()
        {
            const int steps = 8;
            var loop = new List<Vector3>();
            int n = Loop.Length;
            for (int i = 0; i < n; i++)
                for (int s = 0; s < steps; s++)
                    loop.Add(CatmullRom(Loop[(i - 1 + n) % n], Loop[i], Loop[(i + 1) % n], Loop[(i + 2) % n], s / (float)steps));

            var first = loop.Take(steps).ToList();
            var route = new List<Vector3> { new(first[0].x, 0f, -4f) };
            route.AddRange(first.Where(p => p.z > -3f));
            route.AddRange(loop.Skip(steps));
            route.AddRange(first.Where(p => p.z < -22f));
            route.Add(new Vector3(0f, 0f, -20f));
            return route.ToArray();
        }

        static Vector3[] Spline(Vector3[] p, int steps)
        {
            var line = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
                for (int s = 0; s < steps; s++)
                    line.Add(CatmullRom(p[Mathf.Max(0, i - 1)], p[i], p[i + 1], p[Mathf.Min(p.Length - 1, i + 2)], s / (float)steps));
            line.Add(p[^1]);
            return line.ToArray();
        }

        // Столбики не должны стоять в зале и поперёк съезда.
        static void ClearPosts(Vector3[] branch)
        {
            var track = GameObject.Find("Track").transform;
            var posts = track.Cast<Transform>().Where(t => t.name == "Post").ToArray();
            float length = RouteMath.Length(branch);
            foreach (var post in posts)
            {
                Vector3 at = post.position;
                bool hall = Mathf.Abs(at.x) < HalfWidth + 1f && at.z > GateSouth - 2f && at.z < GateNorth + 2f;
                float mark = Mathf.Clamp(RouteMath.Progress(branch, at, 0f, float.MaxValue), 0f, length);
                Vector3 off = at - RouteMath.PointAt(branch, mark, out _);
                off.y = 0f;
                if (hall || off.magnitude < 6.5f) Object.DestroyImmediate(post.gameObject);
            }
        }

        // ---------- зал ----------

        static void BuildHall(Dictionary<string, GameObject> goods, GameObject[] partPrefabs, List<Expedition.Offer> offers, ref int id)
        {
            var concrete = Mat("Concrete", new Color(0.55f, 0.53f, 0.5f));
            var rust = Mat("Rust", new Color(0.45f, 0.2f, 0.1f));
            var paint = Mat("RoadPaint", new Color(0.8f, 0.72f, 0.5f));
            var wood = Mat("Wood", new Color(0.36f, 0.24f, 0.13f));
            var metal = Mat("Metal", new Color(0.5f, 0.48f, 0.45f));
            var dark = Mat("Rubber", new Color(0.04f, 0.04f, 0.04f));
            var root = new GameObject("Station").transform;

            float length = GateNorth - GateSouth, middle = (GateNorth + GateSouth) * 0.5f;
            foreach (float x in new[] { -HalfWidth, HalfWidth })
                Shape(PrimitiveType.Cube, "Wall", root, new Vector3(x, 2.5f, middle), new Vector3(0.5f, 5f, length), concrete, default, true);
            foreach (float z in new[] { GateSouth, GateNorth })
            {
                foreach (float x in new[] { -8.5f, 8.5f })
                    Shape(PrimitiveType.Cube, "Front", root, new Vector3(x, 2.5f, z), new Vector3(7f, 5f, 0.5f), concrete, default, true);
                Shape(PrimitiveType.Cube, "Lintel", root, new Vector3(0f, 4.8f, z), new Vector3(10f, 0.6f, 0.5f), concrete, default, true);
            }
            Shape(PrimitiveType.Cube, "Roof", root, new Vector3(0f, 5.1f, middle), new Vector3(HalfWidth * 2f + 1f, 0.3f, length + 0.8f),
                rust, default, true);
            Shape(PrimitiveType.Cube, "SignBoard", root, new Vector3(0f, 6.1f, GateSouth - 0.2f), new Vector3(14f, 1.4f, 0.2f), rust);
            Text(root, "СТО «СЕВЕРНАЯ»", new Vector3(0f, 6.1f, GateSouth - 0.32f), 0f, 11f, 13f);

            var gates = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? GateNorth : GateSouth;
                var gate = Shape(PrimitiveType.Cube, i == 0 ? "GateNorth" : "GateSouth", root, new Vector3(0f, 2.25f, z),
                    new Vector3(10f, 4.5f, 0.3f), metal, default, true);
                gate.AddComponent<Rigidbody>().isKinematic = true;
                gates[i] = gate.transform;
            }
            root.gameObject.AddComponent<StationGates>().Configure(gates[0], gates[1]);

            for (float z = GateSouth + 6f; z < GateNorth; z += 9f)
                foreach (float x in new[] { -6f, 6f })
                {
                    var lamp = new GameObject("Lamp").AddComponent<Light>();
                    lamp.transform.SetParent(root, false);
                    lamp.transform.localPosition = new Vector3(x, 3.9f, z);
                    lamp.type = LightType.Point;
                    lamp.color = new Color(1f, 0.82f, 0.55f);
                    lamp.range = 13f;
                    lamp.intensity = 10f;
                }

            // Лавка за жёлтой чертой.
            Shape(PrimitiveType.Cube, "ShopLine", root, new Vector3(-6f, 0.04f, -18.5f), new Vector3(0.2f, 0.01f, 19f), paint);
            foreach (float z in new[] { -28f, -9f })
                Shape(PrimitiveType.Cube, "ShopLine", root, new Vector3(-8.9f, 0.04f, z), new Vector3(5.8f, 0.01f, 0.2f), paint);
            Text(root, "ПРИПАСЫ\nвынес за черту — оплачено", new Vector3(-11.7f, 2.6f, -18.5f), -90f, 3.5f, 8f);

            string[] shelf = { "Canister", "Canister", "WaterJug", "OilCan", "RepairKit", "MedKit", "SpareWheel", "Battery", "Wrench" };
            for (int i = 0; i < shelf.Length; i++)
            {
                var at = new Vector3(-9.2f, 0f, -26.4f + i * 2f);
                Shape(PrimitiveType.Cube, "Shelf", root, at + Vector3.up * 0.3f, new Vector3(1.1f, 0.6f, 1.3f), wood, default, true);
                var definition = goods[shelf[i]].GetComponent<WorldItem>().Definition;
                Text(root, $"{definition.title}\n{definition.BuyPrice}", at + new Vector3(0.57f, 0.32f, 0f), -90f, 1.5f, 1.3f);
                offers.Add(new Expedition.Offer
                {
                    prefab = goods[shelf[i]].GetComponent<WorldItem>(), position = at + Vector3.up * 0.62f, yaw = 90f
                });
            }

            // Стеллаж деталей: только то, что продаётся.
            Text(root, "ДЕТАЛИ\nплатить после установки", new Vector3(11.7f, 2.8f, -21f), 90f, 3.5f, 8f);
            int place = 0;
            for (int i = 0; i < Parts.Length; i++)
            {
                if (Parts[i].factory) continue;
                var at = new Vector3(10f, 0f, -29f + place++ * 2.4f);
                Shape(PrimitiveType.Cube, "Pallet", root, at + Vector3.up * 0.15f, new Vector3(1.7f, 0.3f, 1.4f), wood, default, true);
                Text(root, $"{Parts[i].title}\n{Parts[i].price}", at + new Vector3(0f, 1.45f, 0f), 90f, 1.6f, 2.2f);
                offers.Add(new Expedition.Offer
                {
                    prefab = partPrefabs[i].GetComponent<WorldItem>(), position = at + Vector3.up * 0.32f, yaw = -90f
                });
            }
            Shape(PrimitiveType.Cube, "Removed", root, new Vector3(7.5f, 0.02f, -12f), new Vector3(2f, 0.03f, 2f), metal);
            Text(root, "СНЯТЫЕ ДЕТАЛИ", new Vector3(11.7f, 1.6f, -12f), 90f, 2f, 4f);

            // Колонки у выезда.
            string[] pumps = { "ТОПЛИВО", "ВОДА", "МАСЛО" };
            for (int i = 0; i < pumps.Length; i++)
            {
                var at = new Vector3(5f, 0f, -4f + i * 3f);
                var pump = Shape(PrimitiveType.Cube, "Pump", root, at + Vector3.up * 0.75f, new Vector3(0.5f, 1.5f, 0.7f),
                    i == 0 ? rust : i == 1 ? metal : dark, default, true);
                var fixture = pump.AddComponent<Pump>();
                fixture.Configure((PumpKind)i);
                fixture.Assign(id++);
                Text(root, pumps[i], at + new Vector3(-0.27f, 1.2f, 0f), 90f, 1.6f, 0.7f);
            }

            Post<RepairPost>(root, "ПОЛНЫЙ\nРЕМОНТ", new Vector3(5.5f, 0f, -8f), 90f, rust, ref id);
            Post<AidPost>(root, "АВАРИЙНАЯ\nПОМОЩЬ", new Vector3(11f, 0f, -6f), 90f, concrete, ref id);
            Post<DepartureLever>(root, "ВЫЕЗД", new Vector3(5.6f, 0f, 6.5f), 90f, paint, ref id);

            var table = Shape(PrimitiveType.Cube, "Intake", root, new Vector3(-8.5f, 0.45f, 3f), new Vector3(1.6f, 0.9f, 2.4f), metal, default, true);
            var intake = table.AddComponent<IntakeTable>();
            intake.Assign(id++);
            Text(root, "ПРИЁМКА", new Vector3(-11.7f, 2.2f, 3f), -90f, 3f, 4f);

            var lift = new GameObject("Lift").transform;
            lift.SetParent(root, false);
            lift.gameObject.AddComponent<PartFitter>().Assign(id++);
            foreach (float x in new[] { -1.6f, 1.6f })
                Shape(PrimitiveType.Cube, "LiftRail", lift, new Vector3(x, 0.04f, -0.5f), new Vector3(0.35f, 0.02f, 5f), paint);
        }

        static void Post<T>(Transform root, string title, Vector3 at, float yaw, Material material, ref int id) where T : Fixture
        {
            var post = Shape(PrimitiveType.Cube, typeof(T).Name, root, at + Vector3.up * 0.65f, new Vector3(0.35f, 1.3f, 0.7f),
                material, default, true);
            post.AddComponent<T>().Assign(id++);
            Text(root, title, at + new Vector3(0f, 1.75f, 0f), yaw, 1.8f, 1.8f);
        }

        // ---------- стол разведки ----------

        static void BuildRecon(Vector3[] route, Vector3[] branch, Vector3[] caches, float mainSection)
        {
            var wood = Mat("Wood", new Color(0.36f, 0.24f, 0.13f));
            var sheet = Mat("MapPaper", new Color(0.72f, 0.64f, 0.46f));
            var road = Mat("Asphalt", new Color(0.13f, 0.13f, 0.14f));
            var rough = Mat("PartNew", new Color(0.55f, 0.18f, 0.1f));
            var prize = Mat("Loot_Generator", new Color(0.8f, 0.55f, 0.08f));
            var cache = Mat("CacheMark", new Color(0.1f, 0.4f, 0.2f));

            var root = new GameObject("ReconTable").transform;
            root.position = new Vector3(-8f, 0f, -4f);
            Shape(PrimitiveType.Cube, "Board", root, new Vector3(0f, 0.45f, 0f), new Vector3(2.4f, 0.9f, 3.2f), wood, default, true);
            Shape(PrimitiveType.Cube, "Sheet", root, new Vector3(0f, 0.91f, 0f), new Vector3(2.2f, 0.01f, 3f), sheet);

            const float scale = 0.0063f;
            Vector3 On(Vector3 world, float height) =>
                new((world.x - 80f) * scale, 0.92f + height, (world.z - 95f) * scale);

            void Line(Vector3[] line, Material material, float height)
            {
                float length = RouteMath.Length(line);
                for (float mark = 0f; mark < length; mark += 7f)
                {
                    Vector3 point = RouteMath.PointAt(line, mark, out _);
                    Shape(PrimitiveType.Cube, "Dot", root, On(point, height), new Vector3(0.045f, 0.01f, 0.045f), material);
                }
            }
            Line(route, road, 0f);
            Line(branch, rough, 0.003f);

            void Mark(string text, Vector3 world, Material material)
            {
                Shape(PrimitiveType.Cylinder, "Pin", root, On(world, 0.03f), new Vector3(0.07f, 0.03f, 0.07f), material);
                // Подписи стоят над булавками лицом к проходу.
                Text(root, text, root.position + On(world, 0.14f), -90f, 0.9f, 0.9f);
            }
            Mark("СТО", new Vector3(0f, 0f, 0f), road);
            Mark("ГЕНЕРАТОР", new Vector3(78f, 0f, 155f), prize);
            Mark("заправка", new Vector3(14f, 0f, 205f), road);
            Mark("ферма", new Vector3(145f, 0f, 235f), road);
            Mark("пост", new Vector3(115f, 0f, 35f), road);
            Mark("тайник?", caches[1], cache);

            float shortLength = RouteMath.Length(branch);
            // Сводка висит на стене за столом: читают глазами, без меню.
            Text(root, $"Чёрная дорога — асфальт, ровная, длиннее на {mainSection - shortLength:0} м.\n" +
                "Красная — камни, грязевой брод и завал: пригодятся защита днища, грязевые колёса, таран.\n" +
                "На складе у красной дороги генератор: дадут 400 монет, 90 кг, четыре места в багажнике.\n" +
                "Угрозы на асфальте: обломки перед развилкой, за ней бетонные блоки.\n" +
                "Слух «Маяка»: за дальним поворотом асфальта кто-то прятал деньги.",
                new Vector3(-11.7f, 1.9f, -4f), -90f, 1.5f, 6.5f);
            Text(root, "РАЗВЕДКА", new Vector3(-11.7f, 3.3f, -4f), -90f, 3.5f, 5f);
        }

        // ---------- дорога ----------

        static void BuildRoadside(Vector3[] branch, Dictionary<string, GameObject> loot, Vector3[] caches, ref int id)
        {
            var dirt = Mat("DirtRoad", new Color(0.56f, 0.43f, 0.28f));
            var mud = Mat("Mud", new Color(0.12f, 0.09f, 0.06f));
            var stone = Mat("Stone", new Color(0.36f, 0.34f, 0.32f));
            var wood = Mat("Wood", new Color(0.36f, 0.24f, 0.13f));
            var rust = Mat("Rust", new Color(0.45f, 0.2f, 0.1f));
            var concrete = Mat("Concrete", new Color(0.55f, 0.53f, 0.5f));
            var root = new GameObject("ShortRoad").transform;

            for (int i = 1; i < branch.Length; i++)
            {
                Vector3 a = branch[i - 1], b = branch[i], step = b - a;
                var piece = Shape(PrimitiveType.Cube, "DirtRoad", root, (a + b) * 0.5f + Vector3.up * (-0.04f + (i % 2) * 0.002f),
                    new Vector3(8f, 0.1f, step.magnitude + 1f), dirt, new Vector3(0f, Quaternion.LookRotation(step).eulerAngles.y, 0f), true);
                Surface(piece, 0.65f, 3f, 0f);
            }

            var random = new System.Random(11);
            float Random01() => (float)random.NextDouble();
            float length = RouteMath.Length(branch);

            // Полоса поверхности лежит чуть выше дороги и перекрывает её свойства.
            void Zone(string name, float from, float to, Material material, float grip, float rolling, float rocks)
            {
                for (float mark = from; mark < to; mark += 4f)
                {
                    Vector3 at = RouteMath.PointAt(branch, mark + 2f, out Vector3 direction);
                    var strip = Shape(PrimitiveType.Cube, name, root, at + Vector3.up * (0.012f + (mark % 8f < 4f ? 0.002f : 0f)),
                        new Vector3(8f, 0.02f, 4.4f), material, new Vector3(0f, Quaternion.LookRotation(direction).eulerAngles.y, 0f), true);
                    Surface(strip, grip, rolling, rocks);
                }
            }
            // Указатель перед съездом: его видно с асфальта.
            Shape(PrimitiveType.Cube, "SignPost", root, new Vector3(7f, 1.1f, 143f), new Vector3(0.2f, 2.2f, 0.2f), wood, default, true);
            Shape(PrimitiveType.Cube, "SignPlate", root, new Vector3(7f, 2.5f, 143f), new Vector3(3.6f, 1f, 0.12f), rust);
            Text(root, "СКЛАД →\nкороткая, плохая", new Vector3(7f, 2.5f, 142.9f), 0f, 3f, 3.5f);

            Zone("Rocks", length * 0.22f, length * 0.42f, stone, 0.6f, 3.5f, 0.007f);
            Zone("Ford", length * 0.58f, length * 0.7f, mud, 0.42f, 5.5f, 0f);

            for (int i = 0; i < 90; i++)
            {
                Vector3 at = RouteMath.PointAt(branch, length * Mathf.Lerp(0.22f, 0.42f, Random01()), out Vector3 direction);
                at += Vector3.Cross(Vector3.up, direction) * Mathf.Lerp(-3.8f, 3.8f, Random01());
                Shape(PrimitiveType.Cube, "Pebble", root, at + Vector3.up * 0.04f,
                    Vector3.one * Mathf.Lerp(0.12f, 0.38f, Random01()), stone,
                    new Vector3(Random01() * 50f, Random01() * 360f, Random01() * 50f));
            }

            // Лёгкий завал: тяжёлые ящики поперёк дороги, их расталкивают машиной.
            Vector3 block = RouteMath.PointAt(branch, length * 0.84f, out Vector3 along);
            var facing = Quaternion.LookRotation(along);
            for (int i = 0; i < 4; i++)
            {
                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "Blockage";
                crate.transform.SetPositionAndRotation(block + facing * new Vector3(-2.4f + i * 1.6f, 0.65f, 0f), facing);
                crate.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
                crate.GetComponent<Renderer>().sharedMaterial = wood;
                crate.AddComponent<Rigidbody>().mass = 130f;
                crate.AddComponent<NetworkObject>();
                crate.AddComponent<NetworkTransform>();
                crate.AddComponent<NetworkRigidbody>();
            }

            // Склад с ценным грузом у короткой дороги, остальные стоянки — у длинной.
            Shed(root, "СКЛАД", new Vector3(80f, 0f, 156f), 20f, concrete, rust);
            Shed(root, "ЗАПРАВКА", new Vector3(14f, 0f, 205f), 90f, concrete, rust);
            Shed(root, "ФЕРМА", new Vector3(145f, 0f, 236f), -60f, wood, rust);
            Shed(root, "ПОСТ", new Vector3(116f, 0f, 36f), -70f, concrete, rust);

            Place(loot["Generator"], new Vector3(80f, 0.1f, 155f));
            Place(loot["RadioParts"], new Vector3(81.8f, 0.1f, 154f));
            Place(loot["AirFilter"], new Vector3(13f, 0.1f, 204f));
            Place(loot["ToolBag"], new Vector3(13.5f, 0.1f, 206.5f));
            Place(loot["RadioParts"], new Vector3(144.5f, 0.1f, 235f));
            Place(loot["AirFilter"], new Vector3(146f, 0.1f, 237.5f));
            Place(loot["ToolBag"], new Vector3(116f, 0.1f, 35f));

            int[] coins = { 30, 45 };
            for (int i = 0; i < caches.Length; i++)
            {
                var box = Shape(PrimitiveType.Cube, "Cache", root, caches[i] + Vector3.up * 0.25f, new Vector3(0.8f, 0.5f, 0.55f),
                    rust, default, true);
                var lid = Shape(PrimitiveType.Cube, "Lid", root, caches[i] + Vector3.up * 0.54f, new Vector3(0.86f, 0.09f, 0.6f),
                    Mat("CacheMark", new Color(0.1f, 0.4f, 0.2f)));
                var cache = box.AddComponent<CashCache>();
                cache.Configure(i, coins[i], lid);
                cache.Assign(id++);
            }
        }

        static void Surface(GameObject piece, float grip, float rolling, float rocks)
        {
            var surface = piece.AddComponent<DriveSurface>();
            surface.grip = grip;
            surface.rollingResistanceMultiplier = rolling;
            surface.dirt = true;
            surface.rockWear = rocks;
        }

        // Навес с вывеской, открытой стороной к дороге.
        static void Shed(Transform parent, string title, Vector3 at, float yaw, Material wall, Material roof)
        {
            var shed = new GameObject(title).transform;
            shed.SetParent(parent, false);
            shed.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Shape(PrimitiveType.Cube, "Back", shed, new Vector3(0f, 1.5f, 2.6f), new Vector3(6f, 3f, 0.3f), wall, default, true);
            foreach (float x in new[] { -2.9f, 2.9f })
                Shape(PrimitiveType.Cube, "Side", shed, new Vector3(x, 1.5f, 1.2f), new Vector3(0.3f, 3f, 3f), wall, default, true);
            Shape(PrimitiveType.Cube, "Roof", shed, new Vector3(0f, 3.15f, 0.9f), new Vector3(6.6f, 0.2f, 3.9f), roof, default, true);
            Shape(PrimitiveType.Cube, "Sign", shed, new Vector3(0f, 3.7f, -1f), new Vector3(4f, 0.8f, 0.15f), roof);
            var label = Text(shed, title, Vector3.zero, 0f, 6f, 4f);
            label.transform.SetLocalPositionAndRotation(new Vector3(0f, 3.7f, -1.1f), Quaternion.identity);
        }

        static void Place(GameObject prefab, Vector3 spot)
        {
            var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            item.transform.position = spot;
            var world = item.GetComponent<WorldItem>();
            world.AssignId(Guid.NewGuid().ToString("N"));
            PrefabUtility.RecordPrefabInstancePropertyModifications(world);
        }

        // ---------- простые формы и надписи ----------

        static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material,
            Vector3 euler = default, bool solid = false)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localEulerAngles = euler;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(shape.GetComponent<Collider>());
            return shape;
        }

        static TextMeshPro Text(Transform parent, string text, Vector3 position, float yaw, float size, float width)
        {
            var label = new GameObject("Text").AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, true);
            label.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            label.rectTransform.sizeDelta = new Vector2(width, 2f);
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = size;
            label.color = Cream;
            label.text = text;
            return label;
        }

        // ---------- экран ----------

        static void BuildHud()
        {
            if (Object.FindAnyObjectByType<StationHud>() != null) return;
            var canvas = Object.FindAnyObjectByType<DriveHud>().transform;
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);

            var prompt = (RectTransform)canvas.Find("Prompt");
            prompt.sizeDelta = new Vector2(1200f, 240f);
            prompt.anchoredPosition = new Vector2(0f, -175f);
            prompt.GetComponent<TMP_Text>().alignment = TextAlignmentOptions.Top;
            prompt.GetComponent<TMP_Text>().fontSize = 27f;

            var wallet = Label(canvas, "Wallet", new Vector2(1f, 1f), new Vector2(-180f, -50f), new Vector2(320f, 45f), 32);
            var work = Label(canvas, "StationWork", new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(900f, 45f), 30);
            var card = Label(canvas, "PartCard", new Vector2(1f, 0.5f), new Vector2(-300f, 120f), new Vector2(540f, 260f), 26);
            card.alignment = TextAlignmentOptions.TopLeft;

            var panel = Rect("ReportPanel", canvas, Vector2.zero, new Vector2(1400f, 820f), new Color(0.12f, 0.1f, 0.08f, 0.95f));
            var title = Label(panel.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 360f), new Vector2(900f, 60f), 40);
            title.text = "Разбор поездки";
            var hint = Label(panel.transform, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0f, -375f), new Vector2(900f, 40f), 24);
            hint.text = "[Tab] закрыть и открыть снова";

            var map = Rect("Map", panel.transform, new Vector2(-330f, -10f), new Vector2(660f, 660f), new Color(0.72f, 0.64f, 0.46f));
            var notes = Label(panel.transform, "Notes", new Vector2(0.5f, 0.5f), new Vector2(350f, -10f), new Vector2(620f, 660f), 28);
            notes.alignment = TextAlignmentOptions.TopLeft;

            // Точки заготовлены заранее: в игре их только расставляют.
            Image[] Dots(string name, int count, float size, Color color)
            {
                var dots = new Image[count];
                for (int i = 0; i < count; i++)
                {
                    dots[i] = Rect(name, map.transform, Vector2.zero, new Vector2(size, size), color);
                    dots[i].gameObject.SetActive(false);
                }
                return dots;
            }
            var roads = Dots("Road", 340, 6f, new Color(0.38f, 0.33f, 0.25f, 0.8f));
            var path = Dots("Path", 300, 7f, new Color(0.65f, 0.12f, 0.06f));
            var marks = Dots("Mark", 12, 30f, Color.white);
            foreach (var mark in marks)
            {
                var number = Label(mark.transform, "Number", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), 22);
                number.color = new Color(0.1f, 0.08f, 0.05f);
            }

            canvas.Find("EndPanel").SetAsLastSibling();
            canvas.Find("MenuPanel").SetAsLastSibling();
            canvas.gameObject.AddComponent<StationHud>().Configure(actions, wallet, work, card, panel.gameObject,
                map.rectTransform, notes, roads, path, marks);
        }

        static Image Rect(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TMP_Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float fontSize)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = size;
            label.fontSize = fontSize;
            label.color = Cream;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = "";
            return label;
        }
    }
}
