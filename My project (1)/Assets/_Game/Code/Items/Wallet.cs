using Unity.Netcode;
using UnityEngine;

namespace Game.Items
{
    /// <summary>Один кошелёк экспедиции. Меняет только хост.</summary>
    public class Wallet : NetworkBehaviour
    {
        [SerializeField] int startCoins = 150;

        readonly NetworkVariable<int> coins = new();

        public static Wallet Current { get; private set; }

        public int Coins => coins.Value;

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (IsServer) coins.Value = startCoins;
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        public bool CanPay(int price) => price <= coins.Value;

        /// <summary>Только хост: списывает, если хватает.</summary>
        public bool TrySpend(int price)
        {
            if (!IsServer || price < 0 || !CanPay(price)) return false;
            coins.Value -= price;
            return true;
        }

        /// <summary>Только хост.</summary>
        public void Earn(int amount)
        {
            if (IsServer && amount > 0) coins.Value += amount;
        }
    }
}
