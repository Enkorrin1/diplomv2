using System;
using System.IO;
using Game.Items;
using Game.Net;
using Game.Player;
using Game.UI;
using Game.Vehicle;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Разово добавляет пеший режим, багажник и предметы на тестовую трассу.
    /// Всё, что уже есть, не пересоздаёт, поэтому ручные правки сохраняются.
    /// </summary>
    public static class FootModeInstaller
    {
        const string ScenePath = "Assets/_Game/Scenes/TestTrack.unity";
        const string CarPath = "Assets/_Game/Prefabs/Car.prefab";
        const string PlayerPath = "Assets/_Game/Prefabs/Player.prefab";
        const string ActionsPath = "Assets/_Game/Data/GameControls.inputactions";
        const string DefinitionFolder = "Assets/_Game/Data/Items";
        const string ItemFolder = "Assets/_Game/Prefabs/Items";
        const string ModelFolder = "Assets/_Game/Art/Models";
        const string MaterialFolder = "Assets/_Game/Art/Materials";
        const int CarLayer = 2;

        internal struct Spec
        {
            public string name, title, model;
            public int kind, width, depth, stack;
            public bool large;
            public float height, mass;
            public Vector3[] spots;
        }

        static readonly Spec[] Items =
        {
            new() { name = "Canister", title = "Канистра", model = "Item_Canister", kind = 1, large = true, width = 1, depth = 2, stack = 1,
                height = 0.42f, mass = 18f, spots = new[] { new Vector3(-3.2f, 0.1f, 3f), new Vector3(-3.2f, 0.1f, 4f) } },
            new() { name = "SpareWheel", title = "Запасное колесо", model = "WandererWheel", kind = 2, large = true, width = 2, depth = 2, stack = 1,
                height = 0.24f, mass = 22f, spots = new[] { new Vector3(3.4f, 0.1f, -3f) } },
            new() { name = "RepairKit", title = "Ремкомплект", model = "Item_RepairKit", kind = 3, width = 1, depth = 1, stack = 2,
                height = 0.19f, mass = 4f, spots = new[] { new Vector3(-3.2f, 0.1f, 1f), new Vector3(-3.7f, 0.1f, 1f), new Vector3(-4.2f, 0.1f, 1f) } },
            new() { name = "MedKit", title = "Аптечка", model = "Item_MedKit", kind = 4, width = 1, depth = 1, stack = 3,
                height = 0.14f, mass = 1f, spots = new[] { new Vector3(-3.2f, 0.1f, 0f), new Vector3(-3.7f, 0.1f, 0f), new Vector3(-4.2f, 0.1f, 0f), new Vector3(-4.7f, 0.1f, 0f) } },
            new() { name = "WaterJug", title = "Вода", model = "Item_WaterJug", kind = 5, large = true, width = 1, depth = 2, stack = 1,
                height = 0.41f, mass = 12f, spots = new[] { new Vector3(-3.2f, 0.1f, 5.2f) } },
            new() { name = "OilCan", title = "Масло", model = "Item_OilCan", kind = 6, width = 1, depth = 1, stack = 1,
                height = 0.26f, mass = 4f, spots = new[] { new Vector3(-3.2f, 0.1f, -1f), new Vector3(-3.7f, 0.1f, -1f) } }
        };

        [MenuItem("Game/Добавить пеший режим и предметы")]
        public static void Install()
        {
            foreach (string folder in new[] { DefinitionFolder, ItemFolder }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            if (player == null) player = BuildPlayer(actions);
            InstallCargo();

            var prefabs = new GameObject[Items.Length];
            for (int i = 0; i < Items.Length; i++) prefabs[i] = BuildItem(Items[i]);

            var scene = EditorSceneManager.OpenScene(ScenePath);
            var network = Object.FindAnyObjectByType<NetworkManager>();
            network.NetworkConfig.PlayerPrefab = player;
            EditorUtility.SetDirty(network);
            PlaceItems(prefabs);
            InstallHud();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Повторное открытие даёт новым NetworkObject в сцене постоянный идентификатор.
            scene = EditorSceneManager.OpenScene(ScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Пеший режим и предметы добавлены.");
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

        static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        static void Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var shape = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
        }

        static GameObject BuildPlayer(InputActionAsset actions)
        {
            var coat = Mat("PlayerCoat", new Color(0.55f, 0.36f, 0.14f));
            var skin = Mat("PlayerHead", new Color(0.62f, 0.45f, 0.33f));
            var dark = Mat("Rubber", new Color(0.04f, 0.04f, 0.04f));

            var player = new GameObject("Player");
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.32f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            player.AddComponent<NetworkObject>();
            var sync = player.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;

            var head = Child(player.transform, "Head", new Vector3(0f, 1.65f, 0f));
            var hand = Child(head, "Hand", new Vector3(0.22f, -0.55f, 0.75f));

            // Временная фигура второго игрока; своя не видна.
            var body = Child(player.transform, "Body", Vector3.zero);
            Shape(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.74f, 0f), new Vector3(0.55f, 0.72f, 0.4f), coat);
            Shape(PrimitiveType.Sphere, "Face", body, new Vector3(0f, 1.62f, 0f), Vector3.one * 0.3f, skin);
            Shape(PrimitiveType.Cube, "Goggles", body, new Vector3(0f, 1.66f, 0.13f), new Vector3(0.24f, 0.07f, 0.06f), dark);

            var avatar = player.AddComponent<PlayerAvatar>();
            avatar.Configure(actions, head, hand, body.gameObject);
            player.AddComponent<PlayerCommands>();
            player.AddComponent<FootInteractor>().Configure(actions);

            // Колёса машины не должны «ехать» по игроку.
            foreach (var child in player.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = CarLayer;

            var prefab = PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            Object.DestroyImmediate(player);
            return prefab;
        }

        static void InstallCargo()
        {
            var car = PrefabUtility.LoadPrefabContents(CarPath);
            try
            {
                if (car.GetComponent<CargoHold>() != null) return;

                Transform lid = null;
                foreach (var child in car.GetComponentsInChildren<Transform>())
                    if (child.name == "TrunkLid")
                        lid = child;
                if (lid == null) throw new InvalidOperationException("В модели машины нет объекта TrunkLid.");

                var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(marker.GetComponent<Collider>());
                marker.name = "CargoMarker";
                marker.transform.SetParent(car.transform, false);
                var glow = Mat("CargoMarker", new Color(1f, 0.75f, 0.2f));
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", new Color(0.9f, 0.6f, 0.1f));
                marker.GetComponent<Renderer>().sharedMaterial = glow;
                marker.SetActive(false);

                Zone(car.transform, "ZoneDriverDoor", CarZoneKind.DriverDoor, new Vector3(-0.95f, 0.45f, -0.05f), new Vector3(0.1f, 0.9f, 1.1f));
                Zone(car.transform, "ZoneNavigatorDoor", CarZoneKind.NavigatorDoor, new Vector3(0.95f, 0.45f, -0.05f), new Vector3(0.1f, 0.9f, 1.1f));
                Zone(car.transform, "ZoneTrunk", CarZoneKind.Trunk, new Vector3(0f, 0.25f, -1.75f), new Vector3(1.7f, 0.6f, 1.1f));

                car.AddComponent<CargoHold>().Configure(lid, marker.transform);
                foreach (var child in car.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = CarLayer;
                PrefabUtility.SaveAsPrefabAsset(car, CarPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(car);
            }
        }

        static void Zone(Transform car, string name, CarZoneKind kind, Vector3 position, Vector3 size)
        {
            var zone = Child(car, name, position).gameObject;
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            zone.AddComponent<CarZone>().kind = kind;
        }

        internal static GameObject BuildItem(Spec spec)
        {
            string path = $"{ItemFolder}/{spec.name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            string definitionPath = $"{DefinitionFolder}/{spec.name}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(definitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ItemDefinition>();
                definition.kind = spec.kind;
                definition.title = spec.title;
                definition.large = spec.large;
                definition.width = spec.width;
                definition.depth = spec.depth;
                definition.stack = spec.stack;
                definition.height = spec.height;
                definition.mass = spec.mass;
                AssetDatabase.CreateAsset(definition, definitionPath);
            }

            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{spec.model}.fbx");
            if (source == null) throw new InvalidOperationException($"Нет модели {spec.model}.fbx");

            var item = new GameObject(spec.name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, item.transform);
            // Колесо в запас лежит плашмя.
            if (spec.name == "SpareWheel") model.transform.localRotation = Quaternion.Euler(0f, 0f, 90f) * model.transform.localRotation;

            // Начало координат вещи — середина её дна.
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            model.transform.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);

            var box = item.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, bounds.size.y * 0.5f, 0f);
            box.size = bounds.size;
            var body = item.AddComponent<Rigidbody>();
            body.mass = spec.mass;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            item.AddComponent<NetworkObject>();
            item.AddComponent<WorldItem>().Configure(definition);

            var prefab = PrefabUtility.SaveAsPrefabAsset(item, path);
            Object.DestroyImmediate(item);
            return prefab;
        }

        static void PlaceItems(GameObject[] prefabs)
        {
            if (Object.FindAnyObjectByType<WorldItem>() != null) return;

            var root = new GameObject("Items").transform;
            for (int i = 0; i < Items.Length; i++)
            foreach (Vector3 spot in Items[i].spots)
            {
                var item = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], root.gameObject.scene);
                item.transform.position = spot;
                var world = item.GetComponent<WorldItem>();
                world.AssignId(Guid.NewGuid().ToString("N"));
                PrefabUtility.RecordPrefabInstancePropertyModifications(world);
                // NetworkObject в сцене не должен быть дочерним обычного объекта.
                item.transform.SetParent(null);
            }
            Object.DestroyImmediate(root.gameObject);
        }

        static void InstallHud()
        {
            if (Object.FindAnyObjectByType<FootHud>() != null) return;

            var hud = Object.FindAnyObjectByType<DriveHud>();
            var canvas = hud.transform;
            var cream = new Color(0.93f, 0.88f, 0.74f);

            var seat = (RectTransform)canvas.Find("Seat");
            seat.sizeDelta = new Vector2(1100f, 50f);
            seat.anchoredPosition = new Vector2(570f, 45f);

            var crosshair = Label(canvas, "Crosshair", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f), 48, cream);
            var prompt = Label(canvas, "Prompt", new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(900f, 50f), 30, cream);
            var inventory = Label(canvas, "Inventory", new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(1300f, 150f), 26, cream);
            inventory.alignment = TextAlignmentOptions.Bottom;
            // Меню должно оставаться поверх подсказок.
            canvas.Find("MenuPanel").SetAsLastSibling();
            canvas.gameObject.AddComponent<FootHud>().Configure(crosshair, prompt, inventory);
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
