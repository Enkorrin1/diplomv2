using UnityEngine;

namespace Game.Items
{
    [CreateAssetMenu(menuName = "Game/Item")]
    public class ItemDefinition : ScriptableObject
    {
        public int kind;
        public string title;
        [Tooltip("Крупная вещь несётся в руках, мелкая кладётся в карман.")]
        public bool large;
        [Min(1)] public int width = 1;
        [Min(1)] public int depth = 1;
        [Tooltip("Сколько одинаковых вещей помещается в одно место багажника.")]
        [Min(1)] public int stack = 1;
        public float height = 0.2f;
        public float mass = 1f;
        [Header("Обслуживание машины")]
        public Game.Vehicle.ItemUse use;
        [Tooltip("Литры для жидкостей, 1 — заряд или целость. 0 — нечего расходовать.")]
        public float capacity;
        [Tooltip("Если вещь — деталь машины.")]
        public Game.Vehicle.PartDefinition part;

        [Header("Торговля, монет")]
        [Tooltip("Цена в лавке; у добычи — сколько за неё дают.")]
        public int value;
        [Tooltip("Добыча продаётся за полную цену, купленное — за половину.")]
        public bool loot;

        public int BuyPrice => part != null ? part.price : value;
        public int SellPrice => loot ? value : BuyPrice / 2;

        public string Describe(float amount)
        {
            switch (use)
            {
                case Game.Vehicle.ItemUse.Fuel:
                case Game.Vehicle.ItemUse.Coolant:
                case Game.Vehicle.ItemUse.Oil:
                    return amount > 0.01f ? $"{title} ({amount:0.#} л)" : $"{title} (пусто)";
                case Game.Vehicle.ItemUse.Wheel:
                    return amount > 0f ? title : $"{title} (пробитое)";
                case Game.Vehicle.ItemUse.Battery:
                    return $"{title} ({Mathf.CeilToInt(amount * 100f)}%)";
                default:
                    return title;
            }
        }
    }
}
