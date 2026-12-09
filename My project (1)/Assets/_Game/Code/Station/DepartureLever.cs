using Game.Items;
using Game.Vehicle;
using UnityEngine;

namespace Game.Station
{
    /// <summary>Рычаг у ворот: говорит, чего не хватает, и открывает выезд.</summary>
    public class DepartureLever : Fixture
    {
        public override string Describe(in UseContext context, out float holdTime)
        {
            holdTime = 0f;
            var station = Expedition.Current;
            var car = CarSystems.Current;
            if (station == null || car == null) return "";

            if (station.Stage == StationStage.Filtering) return "Идёт фильтрация воздуха";
            if (station.Stage == StationStage.Away) return "Ворота открыты";
            if (station.RepairLeft > 0f) return "Дождитесь конца ремонта";
            if (!station.CarInBay) return "Сначала загоните машину в зал";

            bool spare = false, water = false;
            foreach (var item in WorldItem.All)
            {
                if (!item.IsSpawned || item.Unpaid || item.Slot.place != ItemPlace.Trunk) continue;
                spare |= item.Definition.use == ItemUse.Wheel;
                water |= item.Definition.use == ItemUse.Coolant && item.Amount > 0f;
            }
            var missing = StationRules.Missing(car.State, station.Config, spare, water);
            holdTime = station.Config.leverTime;
            return missing.Count == 0
                ? "Открыть ворота и выехать"
                : $"Выехать, хотя {string.Join(", ", missing)}";
        }

        public override void Use(in UseContext context) => Expedition.Current.Depart();
    }
}
