using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Деталь машины: место, цена и компромиссы.</summary>
    [CreateAssetMenu(menuName = "Game/Car Part")]
    public class PartDefinition : ScriptableObject
    {
        [Tooltip("Постоянный номер детали, с единицы.")]
        public byte id;
        public PartSlot slot;
        public string title;
        public string plus;
        public string minus;
        [Tooltip("Стоит на машине с самого начала.")]
        public bool factory;
        public int price;

        [Header("Влияние, 1 — без изменений")]
        public float power = 1f;
        public float fuel = 1f;
        public float heat = 1f;
        public float cooling = 1f;
        public float mass;
        public float roadGrip = 1f;
        public float dirtGrip = 1f;
        public float tyreWear = 1f;
        [Range(0f, 1f)] public float rockProtection;
        public float frontDamage = 1f;
    }
}
