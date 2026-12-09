using Game.Items;
using Game.Vehicle;
using UnityEngine;

namespace Game.Station
{
    /// <summary>Пост полного ремонта: цена известна заранее, работа идёт сама.</summary>
    public class RepairPost : Fixture
    {
        public override string Describe(in UseContext context, out float holdTime)
        {
            holdTime = 0f;
            var station = Expedition.Current;
            var car = CarSystems.Current;
            if (station == null || car == null || Wallet.Current == null) return "";

            if (station.RepairLeft > 0f) return $"Идёт ремонт: {Mathf.CeilToInt(station.RepairLeft)} с";
            if (!station.IsHome || !station.CarInBay) return "Пост ремонта: загоните машину в зал";

            int price = StationRules.RepairPrice(car.State, station.Config);
            if (price == 0) return "Пост ремонта: чинить нечего";
            if (!Wallet.Current.CanPay(price)) return $"Полный ремонт — {price} монет, не хватает";
            holdTime = station.Config.leverTime;
            return $"Полный ремонт — {price} монет, {station.Config.repairTime:0} с";
        }

        public override void Use(in UseContext context)
        {
            var station = Expedition.Current;
            int price = StationRules.RepairPrice(CarSystems.Current.State, station.Config);
            if (price > 0 && Wallet.Current.TrySpend(price)) station.StartRepair();
        }
    }
}
