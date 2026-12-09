using Game.Vehicle;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Разово заменяет временный кузов префаба моделью «Скитальца».
    /// Если модель уже стоит, ничего не трогает.
    /// </summary>
    public static class CarModelInstaller
    {
        const string CarPath = "Assets/_Game/Prefabs/Car.prefab";
        const string BodyPath = "Assets/_Game/Art/Models/Wanderer.fbx";
        const string WheelPath = "Assets/_Game/Art/Models/WandererWheel.fbx";
        const int CarLayer = 2;

        [MenuItem("Game/Поставить модель «Скитальца» на машину")]
        public static void Install()
        {
            var bodyModel = AssetDatabase.LoadAssetAtPath<GameObject>(BodyPath);
            var wheelModel = AssetDatabase.LoadAssetAtPath<GameObject>(WheelPath);
            if (bodyModel == null || wheelModel == null)
            {
                Debug.LogError("Не найдены FBX модели машины.");
                return;
            }

            var car = PrefabUtility.LoadPrefabContents(CarPath);
            try
            {
                var placeholder = car.transform.Find("PlaceholderBody");
                if (placeholder == null)
                {
                    Debug.LogWarning("Временного кузова нет: модель уже установлена.");
                    return;
                }
                Object.DestroyImmediate(placeholder.gameObject);

                var body = (GameObject)PrefabUtility.InstantiatePrefab(bodyModel, car.transform);
                body.name = "Model";

                for (int i = 0; i < 4; i++)
                {
                    var pivot = car.transform.Find($"Wheel{i}");
                    for (int c = pivot.childCount - 1; c >= 0; c--)
                        Object.DestroyImmediate(pivot.GetChild(c).gameObject);
                    var wheel = (GameObject)PrefabUtility.InstantiatePrefab(wheelModel, pivot);
                    wheel.transform.localPosition = Vector3.zero;
                }

                car.AddComponent<CarDashboard>().Configure(Find(body, "SteeringWheel"), Find(body, "Needle_Speed"));

                foreach (var child in car.GetComponentsInChildren<Transform>()) child.gameObject.layer = CarLayer;
                PrefabUtility.SaveAsPrefabAsset(car, CarPath);
                Debug.Log("Модель «Скитальца» установлена.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(car);
            }
        }

        static Transform Find(GameObject root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>())
                if (child.name == name)
                    return child;
            throw new System.InvalidOperationException($"В модели нет объекта {name}");
        }
    }
}
