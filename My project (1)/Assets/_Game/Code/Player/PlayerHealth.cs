using Game.Journey;
using Game.Net;
using Game.Vehicle;
using Unity.Netcode;
using UnityEngine;

namespace Game.Player
{
    /// <summary>Здоровье участника. Меняет только хост: буря отнимает, аптечка возвращает.</summary>
    [RequireComponent(typeof(PlayerAvatar))]
    public class PlayerHealth : NetworkBehaviour
    {
        [SerializeField] float maximum = 100f;
        [SerializeField] float medKitHeal = 50f;
        [SerializeField] float medKitTime = 4f;

        readonly NetworkVariable<float> health = new(100f);

        public float Value => health.Value;
        public float Maximum => maximum;
        public float MedKitTime => medKitTime;
        public bool IsAlive => health.Value > 0f;
        public bool IsHurt => health.Value < maximum - 0.5f;

        public override void OnNetworkSpawn()
        {
            if (IsServer) health.Value = maximum;
        }

        /// <summary>Только хост.</summary>
        public void UseMedKit() => health.Value = Mathf.Min(maximum, health.Value + medKitHeal);

        /// <summary>Только хост.</summary>
        public void Damage(float amount)
        {
            if (!IsAlive) return;
            health.Value = Mathf.Max(0f, health.Value - amount);
            if (!IsAlive && Storm.Current != null && EveryoneDead()) Storm.Current.Fail(RunPhase.Died);
        }

        // Выезд проигран, только когда не осталось никого из экипажа.
        bool EveryoneDead()
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
                if (client.PlayerObject != null && client.PlayerObject.TryGetComponent(out PlayerHealth other) && other.IsAlive)
                    return false;
            return true;
        }

        void Update()
        {
            var storm = Storm.Current;
            var crew = CarCrew.Current;
            if (!IsSpawned || !IsServer || storm == null || crew == null || storm.Phase != RunPhase.Running) return;

            bool inCar = crew.Seats.SeatOf(OwnerClientId) != Seat.None;
            Vector3 position = inCar ? crew.transform.position : transform.position;
            float strength = StormRules.Strength(storm.Gap(position), storm.Config);
            if (strength > 0f) Damage(StormRules.HealthLoss(inCar, strength, storm.Config) * Time.deltaTime);
        }
    }
}
