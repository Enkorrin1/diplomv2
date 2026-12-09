using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>
    /// «Живая машина»: капот, аккумулятор в гнезде, пар, фары. Только показывает состояние.
    /// </summary>
    [RequireComponent(typeof(CarSystems))]
    public class CarEffects : MonoBehaviour
    {
        [SerializeField] Transform hood;
        [SerializeField] float hoodOpenAngle = 55f;
        [SerializeField] GameObject batteryVisual;
        [SerializeField] ParticleSystem steam;
        [SerializeField] Light[] headlights;
        [SerializeField] float lowRange = 28f;
        [SerializeField] float highRange = 60f;
        [SerializeField] float lowIntensity = 40f;
        [SerializeField] float highIntensity = 90f;

        CarSystems systems;
        Quaternion hoodClosed;
        float hoodAngle;

        /// <summary>Помехи от близкой бури, 0..1: фары мигают.</summary>
        public float Interference { get; set; }

        public void Configure(Transform newHood, GameObject newBattery, ParticleSystem newSteam, Light[] newHeadlights)
        {
            hood = newHood;
            batteryVisual = newBattery;
            steam = newSteam;
            headlights = newHeadlights;
        }

        void Awake()
        {
            systems = GetComponent<CarSystems>();
            hoodClosed = hood.localRotation;
        }

        void Update()
        {
            var state = systems.IsSpawned ? systems.State : CarRules.Initial(systems.Config);

            hoodAngle = Mathf.MoveTowards(hoodAngle, state.hoodOpen ? hoodOpenAngle : 0f, 150f * Time.deltaTime);
            // Петля капота у лобового стекла: передний край поднимается вверх.
            hood.localRotation = hoodClosed * Quaternion.AngleAxis(-hoodAngle, Vector3.right);
            batteryVisual.SetActive(!state.batteryRemoved);

            Steam(state);
            Headlights(state);
        }

        void Steam(in CarState state)
        {
            var config = systems.Config;
            float heat = Mathf.InverseLerp(config.warningTemperature, config.criticalTemperature, state.temperature);
            // Разбитый радиатор парит и до перегрева.
            if (state.radiator < config.radiatorLeakBelow && state.temperature > 60f && state.coolant > 0f)
                heat = Mathf.Max(heat, 0.35f);

            var emission = steam.emission;
            emission.rateOverTime = heat * 70f;
            if (heat > 0f && !steam.isPlaying) steam.Play();
            else if (heat <= 0f && steam.isPlaying) steam.Stop();
        }

        void Headlights(in CarState state)
        {
            bool high = state.lights == Lights.High;
            bool on = state.lights != Lights.Off && !state.batteryRemoved && state.battery > 0f;

            // Слабый аккумулятор и разбитый кузов — свет мигает.
            float flicker = 1f;
            if (state.battery < 0.2f || state.frame < 0.3f)
                flicker = Mathf.PerlinNoise(Time.time * 14f, 0f) > 0.42f ? 1f : 0.15f;
            else if (Interference > 0f && Mathf.PerlinNoise(Time.time * 9f, 2f) < Interference * 0.55f)
                flicker = 0.1f;

            for (int i = 0; i < headlights.Length; i++)
            {
                // Сначала гаснет левая фара, потом правая.
                bool broken = state.lamps < (i == 0 ? 0.55f : 0.15f);
                var lamp = headlights[i];
                lamp.enabled = on && !broken;
                lamp.range = high ? highRange : lowRange;
                lamp.intensity = (high ? highIntensity : lowIntensity) * flicker;
            }
        }
    }
}
