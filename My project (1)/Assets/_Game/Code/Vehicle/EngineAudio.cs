using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Звук мотора: высота по скорости и передаче, громкость по нагрузке.</summary>
    [RequireComponent(typeof(CarController), typeof(AudioSource))]
    public class EngineAudio : MonoBehaviour
    {
        [SerializeField] VehicleConfig config;
        [SerializeField] int gears = 4;
        [SerializeField] float idlePitch = 0.7f;
        [SerializeField] float maxPitch = 2.1f;
        [SerializeField] float idleVolume = 0.18f;
        [SerializeField] float loadVolume = 0.5f;
        [SerializeField] float response = 6f;

        CarController car;
        AudioSource source;
        CarSystems systems;

        public void Configure(VehicleConfig newConfig) => config = newConfig;

        void Awake()
        {
            car = GetComponent<CarController>();
            source = GetComponent<AudioSource>();
            systems = GetComponent<CarSystems>();
            source.pitch = idlePitch;
            source.volume = idleVolume;
        }

        void Update()
        {
            float load = Mathf.Clamp01(Mathf.Abs(car.Input.pedal));
            float revs = VehicleMath.EngineRevs(car.ForwardSpeed, config.maxSpeed, gears);
            // На месте газ всё равно слышен.
            revs = Mathf.Max(revs, load * 0.25f);

            float blend = response * Time.deltaTime;
            float pitch = Mathf.Lerp(idlePitch, maxPitch, revs);
            float volume = Mathf.Lerp(idleVolume, loadVolume, load);

            if (systems != null && systems.IsSpawned)
            {
                var state = systems.State;
                if (!state.engineOn)
                {
                    pitch = idlePitch * 0.5f;
                    volume = 0f;
                }
                // Больной мотор неровно стучит.
                else if (state.oil < systems.Config.oilLow || state.temperature > systems.Config.hotTemperature)
                {
                    float knock = Mathf.PerlinNoise(Time.time * 11f, 3f) - 0.5f;
                    pitch += knock * 0.5f;
                    volume += Mathf.Max(0f, knock) * 0.6f;
                }
            }

            source.pitch = Mathf.Lerp(source.pitch, pitch, blend);
            source.volume = Mathf.Lerp(source.volume, volume, blend);
        }
    }
}
