using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Свойства покрытия. Вешается на объект с коллайдером; без него — асфальт.</summary>
    public class DriveSurface : MonoBehaviour
    {
        [Range(0.1f, 1.5f)] public float grip = 1f;
        public float rollingResistanceMultiplier = 1f;
        [Tooltip("Износ шины на метр пути: обломки и шипы пробивают колесо.")]
        public float tyreWear;
        [Tooltip("Грунт или грязь: здесь работают грязевые колёса.")]
        public bool dirt;
        [Tooltip("Урон днищу на метр пути.")]
        public float rockWear;
    }
}
