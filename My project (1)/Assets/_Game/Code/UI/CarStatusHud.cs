using System.Collections.Generic;
using Game.Net;
using Game.Vehicle;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Минимум о машине: топливо и температура в поездке и только те неисправности,
    /// которые есть. Остальное видно по самой машине.
    /// </summary>
    public class CarStatusHud : MonoBehaviour
    {
        [SerializeField] TMP_Text gauges;
        [SerializeField] TMP_Text warnings;

        readonly List<string> problems = new();

        public void Configure(TMP_Text gaugeText, TMP_Text warningText)
        {
            gauges = gaugeText;
            warnings = warningText;
        }

        void Update()
        {
            var car = CarSystems.Current;
            var crew = CarCrew.Current;
            if (car == null || crew == null || !car.IsSpawned || crew.LocalSeat == Seat.None)
            {
                gauges.text = warnings.text = "";
                return;
            }

            var state = car.State;
            var config = car.Config;
            gauges.text = $"Топливо {state.fuel:0} л   Мотор {state.temperature:0}°";

            problems.Clear();
            if (!state.engineOn) problems.Add(Silent(state));
            if (state.fuel > 0f && state.fuel < config.tankCapacity * 0.15f) problems.Add("Топливо на исходе");
            if (state.temperature > config.hotTemperature) problems.Add("ПЕРЕГРЕВ");
            else if (state.temperature > config.warningTemperature) problems.Add("Мотор греется");
            if (state.oil < config.oilLow) problems.Add("Мало масла");
            if (state.coolant < config.coolantCapacity * 0.3f) problems.Add("Мало воды");
            if (state.radiator < config.radiatorLeakBelow) problems.Add("Радиатор течёт");
            if (state.frame < config.oilLeakBelow) problems.Add($"Каркас {Mathf.CeilToInt(state.frame * 100f)}%");
            if (state.battery < 0.2f && !state.batteryRemoved) problems.Add("Аккумулятор садится");
            for (int i = 0; i < CarState.WheelCount; i++)
            {
                if (state.IsMissing(i)) problems.Add($"Нет колеса: {CarWork.WheelName(i)}");
                else if (state.IsFlat(i)) problems.Add($"Пробито: {CarWork.WheelName(i)}");
            }
            warnings.text = string.Join("\n", problems);
        }

        static string Silent(in CarState state)
        {
            if (state.frame <= 0f) return "Машина разбита: нужен ремкомплект";
            if (state.fuel <= 0f) return "Бак пуст";
            if (state.batteryRemoved) return "Нет аккумулятора";
            if (state.battery <= 0.05f) return "Аккумулятор разряжен";
            return "[I] завести мотор";
        }
    }
}
