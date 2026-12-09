using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Настройки ходовой части. Все числа — стартовые, правятся в Inspector.</summary>
    [CreateAssetMenu(menuName = "Game/Vehicle Config")]
    public class VehicleConfig : ScriptableObject
    {
        [Header("Кузов")]
        public float mass = 1300f;
        public Vector3 centerOfMass = new(0f, -0.25f, 0.1f);

        [Header("Двигатель и тормоза (суммарная сила, Н)")]
        public float engineForce = 7200f;
        public float reverseForce = 3500f;
        public float brakeForce = 12000f;
        public float handbrakeForce = 5000f;
        public float maxSpeed = 36f;
        public float maxReverseSpeed = 8f;

        [Header("Руль")]
        public float steerAngleLowSpeed = 34f;
        public float steerAngleHighSpeed = 9f;
        public float steerFadeSpeed = 30f;
        public float steerResponse = 4f;

        [Tooltip("Насколько быстро гасится лишнее вращение без ручника. 0 — без помощи.")]
        public float stability = 4f;

        [Header("Подвеска")]
        public float suspensionRest = 0.35f;
        public float springStrength = 32000f;
        public float damperStrength = 3600f;

        [Header("Шины")]
        public float wheelRadius = 0.33f;
        public float tireFriction = 1.25f;
        [Range(0f, 1f)] public float lateralStiffness = 0.55f;
        [Range(0f, 1f)] public float handbrakeRearGrip = 0.35f;
        public float rollingResistance = 0.015f;
        [Tooltip("Насколько боковая сила приложена выше пятна контакта: меньше крена.")]
        [Range(0f, 1f)] public float antiRoll = 0.7f;
    }
}
