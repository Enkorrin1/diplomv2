using Game.Items;

namespace Game.Station
{
    /// <summary>Приёмка: продаёт вещь, которую игрок держит выбранной.</summary>
    public class IntakeTable : Fixture
    {
        public override string Describe(in UseContext context, out float holdTime)
        {
            holdTime = 0f;
            var station = Expedition.Current;
            if (station == null) return "";

            var item = context.active;
            if (item == null) return "Приёмка: возьмите в руки то, что продаёте";
            if (item.Unpaid) return "Это товар из лавки";
            int price = Price(item);
            if (price <= 0) return $"{item.Title}: за это ничего не дадут";
            holdTime = station.Config.sellTime;
            return $"Продать: {item.Title} — {price} монет";
        }

        static int Price(WorldItem item)
        {
            var definition = item.Definition;
            bool liquid = definition.use is Game.Vehicle.ItemUse.Fuel or Game.Vehicle.ItemUse.Coolant or Game.Vehicle.ItemUse.Oil;
            float share = liquid && definition.capacity > 0f ? item.Amount / definition.capacity : 1f;
            return StationRules.SellPrice(definition.BuyPrice, definition.loot, share);
        }

        public override void Use(in UseContext context)
        {
            var item = context.active;
            if (item == null || item.Unpaid || Wallet.Current == null) return;
            Wallet.Current.Earn(Price(item));
            item.Consume();
        }
    }
}
