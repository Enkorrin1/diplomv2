using Game.Items;
using Game.Vehicle;

namespace Game.Station
{
    /// <summary>Аварийная помощь раз за визит, когда денег не осталось.</summary>
    public class AidPost : Fixture
    {
        public override string Describe(in UseContext context, out float holdTime)
        {
            holdTime = 0f;
            var station = Expedition.Current;
            var car = CarSystems.Current;
            if (station == null || car == null || Wallet.Current == null) return "";

            const string name = "Аварийная помощь";
            if (!station.IsHome || !station.CarInBay) return $"{name}: загоните машину в зал";
            if (station.AidUsed) return $"{name}: уже получали в этот заезд";
            if (Wallet.Current.Coins >= station.Config.aidBelow)
                return $"{name}: только когда монет меньше {station.Config.aidBelow}";
            if (!StationRules.NeedsAid(car.State, station.Config)) return $"{name}: машина и так поедет";
            holdTime = station.Config.leverTime;
            return $"{name}: топливо и ремонт «лишь бы ехало»";
        }

        public override void Use(in UseContext context)
        {
            var station = Expedition.Current;
            var car = CarSystems.Current;
            car.Change((ref CarState s) => StationRules.Aid(ref s, station.Config, car.Config));
            station.UseAid();
        }
    }
}
