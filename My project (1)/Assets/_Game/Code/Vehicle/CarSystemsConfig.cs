using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Расход, нагрев, износ и ремонт. Все числа — стартовые, правятся в Inspector.</summary>
    [CreateAssetMenu(menuName = "Game/Car Systems Config")]
    public class CarSystemsConfig : ScriptableObject
    {
        [Header("Ёмкости, л")]
        public float tankCapacity = 45f;
        public float oilCapacity = 4f;
        public float coolantCapacity = 6f;

        [Header("С чем машина стартует")]
        public float startFuel = 30f;
        public float startBattery = 0.9f;

        [Header("Расход топлива, л/с")]
        public float idleFuel = 0.008f;
        public float loadFuel = 0.045f;
        [Tooltip("Груз в кг, при котором расход на газу удваивается.")]
        public float massForDoubleFuel = 600f;

        [Header("Температура")]
        public float ambient = 20f;
        public float idleHeat = 0.6f;
        public float loadHeat = 2.2f;
        public float baseCooling = 0.02f;
        [Tooltip("Скорость, м/с, при которой обдув удваивает охлаждение.")]
        public float airSpeed = 20f;
        [Tooltip("Доля охлаждения без жидкости или с разбитым радиатором.")]
        public float dryCooling = 0.2f;
        public float warningTemperature = 105f;
        public float hotTemperature = 115f;
        public float criticalTemperature = 130f;
        public float criticalPower = 0.3f;

        [Header("Жидкости")]
        [Tooltip("Ниже этой целости радиатор течёт.")]
        public float radiatorLeakBelow = 0.7f;
        public float coolantLeak = 0.05f;
        [Tooltip("Ниже этой прочности каркаса подтекает масло.")]
        public float oilLeakBelow = 0.5f;
        public float oilLeak = 0.01f;
        public float oilLow = 1f;
        public float oilLowPower = 0.6f;
        public float oilLowHeat = 1f;
        public float pourRate = 1.5f;

        [Header("Аккумулятор, доля в секунду")]
        public float charge = 0.01f;
        public float lowBeamDrain = 0.003f;
        public float highBeamDrain = 0.006f;
        public float startCost = 0.05f;

        [Header("Удары")]
        [Tooltip("Удар слабее этой скорости, м/с, не повреждает.")]
        public float impactThreshold = 5f;
        public float frameDamage = 0.025f;
        public float radiatorDamage = 2f;
        public float lampDamage = 1.5f;

        [Header("Пробитая шина")]
        public float flatGrip = 0.55f;
        public float flatDrag = 8f;
        public float flatRadius = 0.8f;

        [Header("Ремонт, с")]
        public float removeWheelTime = 5f;
        public float installWheelTime = 5f;
        public float batteryTime = 4f;
        public float repairKitTime = 8f;
        public float flipTime = 6f;

        [Header("Ремкомплект")]
        public float radiatorPatch = 0.6f;
        public float frameRepair = 0.25f;
        [Tooltip("До какой прочности ремкомплект поднимает обездвиженную машину.")]
        public float immobileRepair = 0.2f;

        [Header("Камни")]
        [Tooltip("Литры масла на единицу урона каркасу от камней.")]
        public float rockOilLoss = 6f;

        [Header("Уничтожение")]
        [Tooltip("Сколько урона сверх нулевого каркаса выдерживает машина.")]
        public float wreckLimit = 0.6f;
    }
}
