using UnityEngine;

namespace Game.Station
{
    /// <summary>Цены и времена СТО. Все числа — стартовые.</summary>
    [CreateAssetMenu(menuName = "Game/Station Config")]
    public class StationConfig : ScriptableObject
    {
        [Header("Колонки: монет за литр и порция в литрах")]
        public float fuelPrice = 2f;
        public float fuelPortion = 5f;
        public float coolantPrice = 1f;
        public float coolantPortion = 2f;
        public float oilPrice = 5f;
        public float oilPortion = 1f;
        public float pumpTime = 1.5f;
        [Tooltip("Как далеко машина может стоять от колонки, м.")]
        public float pumpReach = 8f;

        [Header("Полный ремонт: монет за полностью разбитый узел")]
        public float framePrice = 100f;
        public float radiatorPrice = 40f;
        public float lampPrice = 15f;
        public float tyrePrice = 15f;
        public float repairTime = 30f;

        [Header("Прочее, с")]
        public float filtrationTime = 12f;
        public float fitTime = 6f;
        public float sellTime = 1f;
        public float leverTime = 2f;

        [Header("Аварийная помощь")]
        [Tooltip("Помощь доступна, если монет меньше этого.")]
        public int aidBelow = 30;
        public float aidFuel = 8f;
        public float aidFrame = 0.3f;
        public float aidTyre = 0.3f;

        [Header("Перед выездом предупреждать")]
        public float lowFuel = 15f;

        [Header("Разбор поездки")]
        public float longStop = 5f;
        public float pathStep = 5f;
        public float cacheNear = 30f;
    }
}
