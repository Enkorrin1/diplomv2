using Game.Items;
using Game.Vehicle;
using UnityEngine;

namespace Game.Station
{
    public enum PumpKind { Fuel, Coolant, Oil }

    /// <summary>Колонка: за одно удержание заливает порцию и берёт плату за литры.</summary>
    public class Pump : Fixture
    {
        [SerializeField] PumpKind kind;

        public void Configure(PumpKind newKind) => kind = newKind;

        public override string Describe(in UseContext context, out float holdTime)
        {
            holdTime = 0f;
            var station = Expedition.Current;
            var car = CarSystems.Current;
            if (station == null || car == null || Wallet.Current == null) return "";

            string name = kind == PumpKind.Fuel ? "Топливо" : kind == PumpKind.Coolant ? "Вода" : "Масло";
            Read(station.Config, car, out float level, out float capacity, out float portion, out float price);
            string status = $"{name}: {level:0.#} из {capacity:0.#} л, {price:0.#} монет за литр";

            if (!station.IsHome || Vector3.Distance(car.transform.position, transform.position) > station.Config.pumpReach)
                return $"{status}\nПодгоните машину";
            if (level >= capacity - 0.05f) return $"{status}\nПолный";

            float volume = StationRules.PumpVolume(level, capacity, portion, price, Wallet.Current.Coins);
            if (volume <= 0f) return $"{status}\nНе хватает монет";
            holdTime = station.Config.pumpTime;
            return $"Залить {volume:0.#} л — {StationRules.PumpCost(volume, price)} монет ({status})";
        }

        void Read(StationConfig c, CarSystems car, out float level, out float capacity, out float portion, out float price)
        {
            var state = car.State;
            var tank = car.Config;
            switch (kind)
            {
                case PumpKind.Fuel:
                    level = state.fuel;
                    capacity = tank.tankCapacity;
                    portion = c.fuelPortion;
                    price = c.fuelPrice;
                    break;
                case PumpKind.Coolant:
                    level = state.coolant;
                    capacity = tank.coolantCapacity;
                    portion = c.coolantPortion;
                    price = c.coolantPrice;
                    break;
                default:
                    level = state.oil;
                    capacity = tank.oilCapacity;
                    portion = c.oilPortion;
                    price = c.oilPrice;
                    break;
            }
        }

        public override void Use(in UseContext context)
        {
            var car = CarSystems.Current;
            Read(Expedition.Current.Config, car, out float level, out float capacity, out float portion, out float price);
            float volume = StationRules.PumpVolume(level, capacity, portion, price, Wallet.Current.Coins);
            if (volume <= 0f || !Wallet.Current.TrySpend(StationRules.PumpCost(volume, price))) return;
            car.Change((ref CarState s) =>
            {
                if (kind == PumpKind.Fuel) s.fuel += volume;
                else if (kind == PumpKind.Coolant) s.coolant += volume;
                else s.oil += volume;
            });
        }
    }
}
