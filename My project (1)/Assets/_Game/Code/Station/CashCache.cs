using Game.Items;
using UnityEngine;

namespace Game.Station
{
    /// <summary>Тайник с деньгами у дороги. Берётся один раз.</summary>
    public class CashCache : Fixture
    {
        [SerializeField] int index;
        [SerializeField] int coins = 30;
        [SerializeField] float takeTime = 2f;
        [Tooltip("Крышка: пропадает, когда тайник пуст.")]
        [SerializeField] GameObject lid;

        public void Configure(int newIndex, int newCoins, GameObject newLid)
        {
            index = newIndex;
            coins = newCoins;
            lid = newLid;
        }

        public override string Describe(in UseContext context, out float holdTime)
        {
            holdTime = 0f;
            var station = Expedition.Current;
            if (station == null) return "";
            if (station.IsEmpty(index)) return "Тайник пуст";
            holdTime = takeTime;
            return $"Забрать {coins} монет";
        }

        public override void Use(in UseContext context)
        {
            var station = Expedition.Current;
            if (station.IsEmpty(index) || Wallet.Current == null) return;
            station.EmptyCache(index);
            Wallet.Current.Earn(coins);
        }

        void Update()
        {
            var station = Expedition.Current;
            if (lid != null && station != null && station.IsSpawned) lid.SetActive(!station.IsEmpty(index));
        }
    }
}
