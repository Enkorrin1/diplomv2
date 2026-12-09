using Game.Items;
using Game.Net;
using Game.Vehicle;
using UnityEngine;

namespace Game.Station
{
    /// <summary>Подъёмник: ставит на машину деталь из рук. Деньги — по окончании работы.</summary>
    public class PartFitter : Fixture
    {
        protected override void OnEnable()
        {
            base.OnEnable();
            ForParts = this;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (ForParts == this) ForParts = null;
        }

        // Работают у самой машины, где бы она ни стояла в зале.
        public override Vector3 Spot => CarSystems.Current != null ? CarSystems.Current.transform.position : transform.position;

        public override string Describe(in UseContext context, out float holdTime)
        {
            holdTime = 0f;
            var station = Expedition.Current;
            var car = CarSystems.Current;
            if (station == null || car == null) return "";

            var item = context.active;
            var part = item != null ? item.Definition.part : null;
            if (part == null) return "Подъёмник: принесите деталь к машине";
            if (!station.IsHome || !station.CarInBay || CarCrew.Current == null || !CarCrew.Current.IsStopped)
                return "Деталь ставят только на СТО, на стоящую машину";
            if (station.RepairLeft > 0f) return "Дождитесь конца ремонта";

            var installed = car.Installed(part.slot);
            if (installed == part) return $"{part.title} уже стоит";
            string text = installed != null ? $"Поставить: {part.title} вместо «{installed.title}»" : $"Поставить: {part.title}";
            if (item.Unpaid)
            {
                if (Wallet.Current == null || !Wallet.Current.CanPay(part.price))
                    return $"{part.title}: {part.price} монет, не хватает";
                text += $" — {part.price} монет";
            }
            holdTime = station.Config.fitTime;
            return text;
        }

        public override void Use(in UseContext context)
        {
            var item = context.active;
            var car = CarSystems.Current;
            var part = item.Definition.part;
            if (item.Unpaid && !Wallet.Current.TrySpend(part.price)) return;

            var removed = car.Installed(part.slot);
            car.Install(part);
            item.SetPaid();
            item.Consume();
            if (removed != null) Expedition.Current.SpawnRemoved(removed);
        }
    }
}
