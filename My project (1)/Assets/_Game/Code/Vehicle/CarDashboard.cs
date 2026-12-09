using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Живые приборы в кабине: руль и стрелка спидометра. Только показывает состояние машины.</summary>
    [RequireComponent(typeof(CarController))]
    public class CarDashboard : MonoBehaviour
    {
        [SerializeField] Transform steeringWheel;
        [SerializeField] Transform speedNeedle;
        [SerializeField] float wheelTurnDegrees = 120f;
        [SerializeField] float needleSweepDegrees = 120f;
        [SerializeField] float speedometerMaxKmh = 160f;

        [SerializeField] Transform fuelNeedle;
        [SerializeField] Transform temperatureNeedle;

        CarController car;
        CarSystems systems;
        Quaternion wheelRest, needleRest, fuelRest, temperatureRest;
        float wheelAngle, fuelShown, temperatureShown;

        /// <summary>Помехи от близкой бури, 0..1: стрелки дрожат.</summary>
        public float Interference { get; set; }

        public void Configure(Transform wheel, Transform needle)
        {
            steeringWheel = wheel;
            speedNeedle = needle;
        }

        public void ConfigureGauges(Transform fuel, Transform temperature)
        {
            fuelNeedle = fuel;
            temperatureNeedle = temperature;
        }

        void Awake()
        {
            car = GetComponent<CarController>();
            wheelRest = steeringWheel.localRotation;
            needleRest = speedNeedle.localRotation;
            systems = GetComponent<CarSystems>();
            if (fuelNeedle != null) fuelRest = fuelNeedle.localRotation;
            if (temperatureNeedle != null) temperatureRest = temperatureNeedle.localRotation;
        }

        void Update()
        {
            wheelAngle = Mathf.MoveTowards(wheelAngle, -car.Input.steer * wheelTurnDegrees, 360f * Time.deltaTime);
            steeringWheel.localRotation = wheelRest * Quaternion.AngleAxis(wheelAngle, Vector3.forward);

            float ratio = Mathf.Clamp01(Mathf.Abs(car.ForwardSpeed) * 3.6f / speedometerMaxKmh);
            float needle = Mathf.Lerp(needleSweepDegrees, -needleSweepDegrees, ratio);
            speedNeedle.localRotation = needleRest * Quaternion.AngleAxis(needle, Vector3.forward);

            if (systems == null || !systems.IsSpawned) return;
            var state = systems.State;
            var config = systems.Config;
            Gauge(fuelNeedle, fuelRest, ref fuelShown, state.fuel / config.tankCapacity);
            Gauge(temperatureNeedle, temperatureRest, ref temperatureShown,
                Mathf.InverseLerp(config.ambient, config.criticalTemperature, state.temperature));
        }

        void Gauge(Transform needle, Quaternion rest, ref float shown, float value)
        {
            if (needle == null) return;
            shown = Mathf.MoveTowards(shown, Mathf.Clamp01(value), Time.deltaTime);
            float jitter = (Mathf.PerlinNoise(Time.time * 13f, needle.GetSiblingIndex()) - 0.5f) * 40f * Interference;
            needle.localRotation = rest * Quaternion.AngleAxis(Mathf.Lerp(70f, -70f, shown) + jitter, Vector3.forward);
        }
    }
}
