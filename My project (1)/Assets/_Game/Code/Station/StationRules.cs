using System.Collections.Generic;
using Game.Vehicle;
using UnityEngine;

namespace Game.Station
{
    /// <summary>Расчёты СТО, покрытые EditMode-тестами. Монеты всегда целые.</summary>
    public static class StationRules
    {
        /// <summary>Сколько литров зальёт колонка: не больше порции, свободного места и кошелька.</summary>
        public static float PumpVolume(float level, float capacity, float portion, float price, int coins)
        {
            float volume = Mathf.Min(portion, capacity - level);
            if (price > 0f) volume = Mathf.Min(volume, coins / price);
            return volume < 0.05f ? 0f : volume;
        }

        public static int PumpCost(float volume, float price) => Mathf.CeilToInt(volume * price - 0.001f);

        public static int RepairPrice(in CarState s, StationConfig c)
        {
            float price = (1f - s.frame) * c.framePrice + (1f - s.radiator) * c.radiatorPrice + (1f - s.lamps) * c.lampPrice;
            for (int i = 0; i < CarState.WheelCount; i++)
                if (!s.IsMissing(i))
                    price += (1f - s.tyres[i]) * c.tyrePrice;
            return price < 0.5f ? 0 : Mathf.CeilToInt(price - 0.001f);
        }

        /// <summary>Пост чинит всё, что стоит на машине; снятые колёса сами не появятся.</summary>
        public static void FullRepair(ref CarState s)
        {
            s.frame = s.radiator = s.lamps = 1f;
            s.wreck = 0f;
            var tyres = s.tyres;
            for (int i = 0; i < CarState.WheelCount; i++)
                if (!s.IsMissing(i))
                    tyres[i] = 1f;
            s.tyres = tyres;
        }

        /// <param name="share">Сколько осталось в канистре, 0..1; у цельных вещей 1.</param>
        public static int SellPrice(int basePrice, bool loot, float share) =>
            loot ? basePrice : Mathf.FloorToInt(basePrice * 0.5f * Mathf.Clamp01(share));

        public static bool NeedsAid(in CarState s, StationConfig c)
        {
            if (s.fuel < c.aidFuel || s.frame < c.aidFrame || s.missingWheels != 0 || s.batteryRemoved || s.battery < 0.2f)
                return true;
            for (int i = 0; i < CarState.WheelCount; i++)
                if (s.tyres[i] <= 0f)
                    return true;
            return false;
        }

        /// <summary>Помощь «лишь бы ехало»: поднимает только то, без чего не выехать.</summary>
        public static void Aid(ref CarState s, StationConfig c, CarSystemsConfig car)
        {
            s.fuel = Mathf.Max(s.fuel, c.aidFuel);
            s.frame = Mathf.Max(s.frame, c.aidFrame);
            s.wreck = 0f;
            s.oil = Mathf.Max(s.oil, car.oilLow + 0.5f);
            s.coolant = Mathf.Max(s.coolant, car.coolantCapacity * 0.5f);
            s.radiator = Mathf.Max(s.radiator, car.radiatorLeakBelow);
            s.battery = Mathf.Max(s.battery, 0.5f);
            s.batteryRemoved = false;
            s.missingWheels = 0;
            var tyres = s.tyres;
            for (int i = 0; i < CarState.WheelCount; i++) tyres[i] = Mathf.Max(tyres[i], c.aidTyre);
            s.tyres = tyres;
        }

        /// <summary>Чего не хватает перед выездом.</summary>
        public static List<string> Missing(in CarState s, StationConfig c, bool spare, bool water)
        {
            var missing = new List<string>();
            if (s.fuel < c.lowFuel) missing.Add("мало топлива");
            if (!spare) missing.Add("нет запаски");
            if (!water) missing.Add("нет воды");
            if (s.missingWheels != 0) missing.Add("снято колесо");
            if (s.batteryRemoved) missing.Add("снят аккумулятор");
            return missing;
        }
    }
}
