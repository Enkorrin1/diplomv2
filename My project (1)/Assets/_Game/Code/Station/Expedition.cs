using System;
using System.Collections.Generic;
using Game.Items;
using Game.Journey;
using Game.Net;
using Game.Vehicle;
using Unity.Netcode;
using UnityEngine;

namespace Game.Station
{
    public enum StationStage : byte { Home, Filtering, Away }

    /// <summary>
    /// Круг экспедиции: стоянка на СТО, выезд, возвращение и разбор. Здесь же лавка,
    /// пост ремонта и тайники. Всё меняет только хост.
    /// </summary>
    public class Expedition : NetworkBehaviour
    {
        /// <summary>Место на полке или стеллаже: что там продаётся.</summary>
        [Serializable]
        public struct Offer
        {
            public WorldItem prefab;
            public Vector3 position;
            public float yaw;
        }

        [SerializeField] StationConfig config;
        [Tooltip("Где должна стоять машина, чтобы считаться в зале.")]
        [SerializeField] Bounds bay;
        [Tooltip("Лавка: припас, вынесенный за черту, оплачивается.")]
        [SerializeField] Bounds shop;
        [SerializeField] Offer[] offers;
        [Tooltip("Куда кладут снятые с машины детали.")]
        [SerializeField] Vector3 removedSpot;
        [Tooltip("Вещи всех деталей, в том числе заводских.")]
        [SerializeField] WorldItem[] partItems;
        [SerializeField] WorldItem prize;
        [SerializeField] Vector3[] caches;

        readonly NetworkVariable<StationStage> stage = new();
        readonly NetworkVariable<float> filtering = new();
        readonly NetworkVariable<float> repairing = new();
        readonly NetworkVariable<bool> aidUsed = new();
        readonly NetworkVariable<int> emptyCaches = new();

        readonly Dictionary<int, WorldItem> shelf = new();
        TripLog log;
        float nextStock;

        public static Expedition Current { get; private set; }

        public StationConfig Config => config;
        public StationStage Stage => stage.Value;
        public bool IsHome => stage.Value == StationStage.Home;
        public float FilteringLeft => filtering.Value;
        public float RepairLeft => repairing.Value;
        public bool AidUsed => aidUsed.Value;
        public Vector3[] Caches => caches;
        public bool IsEmpty(int cache) => (emptyCaches.Value & (1 << cache)) != 0;

        /// <summary>Разбор последней поездки у этого игрока.</summary>
        public Debrief Report { get; private set; }
        public int Reports { get; private set; }

        public void Configure(StationConfig newConfig, Bounds newBay, Bounds newShop, Offer[] newOffers, Vector3 newRemovedSpot,
            WorldItem[] newPartItems, WorldItem newPrize, Vector3[] newCaches)
        {
            config = newConfig;
            bay = newBay;
            shop = newShop;
            offers = newOffers;
            removedSpot = newRemovedSpot;
            partItems = newPartItems;
            prize = newPrize;
            caches = newCaches;
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            shelf.Clear();
            Report = null;
            log = new TripLog(config);
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        public bool CarInBay
        {
            get
            {
                var car = CarSystems.Current;
                return car != null && bay.Contains(car.transform.position);
            }
        }

        /// <summary>Выездные ворота открыты, пока машина покидает зал.</summary>
        public bool NorthOpen => stage.Value == StationStage.Away && Storm.Current != null && CarInBay
            && Storm.Current.CarProgress < RouteLength * 0.5f;

        /// <summary>Въездные ворота ждут машину с дороги.</summary>
        public bool SouthOpen => stage.Value == StationStage.Away && Storm.Current != null
            && Storm.Current.CarProgress > RouteLength * 0.5f;

        float RouteLength => RouteMath.Length(Storm.Current.Route);

        /// <summary>Только хост: ворота открываются, начинается выезд.</summary>
        public void Depart()
        {
            var car = CarSystems.Current;
            if (!IsServer || !IsHome || repairing.Value > 0f || !CarInBay || Storm.Current == null) return;
            ReturnUnpaid();
            log.Start(car.transform.position, car.State);
            stage.Value = StationStage.Away;
            Storm.Current.Arm();
        }

        /// <summary>Только хост: деньги уже списаны, пост работает сам.</summary>
        public void StartRepair() => repairing.Value = config.repairTime;

        /// <summary>Только хост.</summary>
        public void UseAid() => aidUsed.Value = true;

        /// <summary>Только хост.</summary>
        public void EmptyCache(int cache) => emptyCaches.Value |= 1 << cache;

        /// <summary>Только хост: снятая деталь ложится в зале и принадлежит игрокам.</summary>
        public void SpawnRemoved(PartDefinition part)
        {
            foreach (var prefab in partItems)
                if (prefab.Definition.part == part)
                {
                    Spawn(prefab, removedSpot + Vector3.up * 0.2f, 0f, false);
                    return;
                }
        }

        static WorldItem Spawn(WorldItem prefab, Vector3 position, float yaw, bool forSale)
        {
            var item = Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f));
            item.Prepare(Guid.NewGuid().ToString("N"), item.Definition.capacity, forSale);
            item.NetworkObject.Spawn(true);
            return item;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            var car = CarSystems.Current;
            var storm = Storm.Current;
            if (car == null || !car.IsSpawned || storm == null || CarCrew.Current == null) return;

            if (Time.time >= nextStock)
            {
                nextStock = Time.time + 1f;
                if (IsHome) Restock(car);
            }
            Checkout();
            Repair(car);

            switch (stage.Value)
            {
                case StationStage.Away:
                    Follow(car, storm);
                    if (storm.Phase == RunPhase.Arrived && CarInBay && CarCrew.Current.IsStopped) Arrive();
                    break;
                case StationStage.Filtering:
                    filtering.Value = Mathf.Max(0f, filtering.Value - Time.deltaTime);
                    if (filtering.Value <= 0f) FinishArrival();
                    break;
            }
        }

        void Repair(CarSystems car)
        {
            if (repairing.Value <= 0f) return;
            repairing.Value = Mathf.Max(0f, repairing.Value - Time.deltaTime);
            if (repairing.Value <= 0f) car.Change((ref CarState s) => StationRules.FullRepair(ref s));
        }

        void Follow(CarSystems car, Storm storm)
        {
            if (storm.Phase != RunPhase.Running) return;
            Vector3 position = car.transform.position;
            log.Tick(position, CarCrew.Current.IsStopped, car.State, car.Config, storm.CarGap, Time.deltaTime);

            for (int i = 0; i < caches.Length; i++)
                if (!IsEmpty(i) && Vector3.Distance(position, caches[i]) < config.cacheNear)
                    log.PassCache(i, caches[i]);
        }

        void Arrive()
        {
            stage.Value = StationStage.Filtering;
            filtering.Value = config.filtrationTime;
        }

        void FinishArrival()
        {
            var item = PrizeInWorld();
            bool taken = item != null && item.Slot.place == ItemPlace.Trunk;
            var report = log.Finish(item, taken, IsEmpty);
            stage.Value = StationStage.Home;
            aidUsed.Value = false;
            Storm.Current.Dock();
            ReportRpc(report.path, report.marks, report.kinds, report.notes);
        }

        // Ценный груз ещё не продан.
        WorldItem PrizeInWorld()
        {
            if (prize == null) return null;
            foreach (var item in WorldItem.All)
                if (item.IsSpawned && item.Definition == prize.Definition)
                    return item;
            return null;
        }

        [Rpc(SendTo.Everyone)]
        void ReportRpc(Vector2[] path, Vector2[] marks, byte[] kinds, string notes)
        {
            Report = new Debrief { path = path, marks = marks, kinds = kinds, notes = notes };
            Reports++;
        }

        // На полке всегда есть что купить; деталь, которая уже у игроков, второй раз не выставляется.
        void Restock(CarSystems car)
        {
            for (int i = 0; i < offers.Length; i++)
            {
                if (shelf.TryGetValue(i, out var item) && item != null && item.IsSpawned && item.Unpaid) continue;
                var offer = offers[i];
                var definition = offer.prefab.Definition;
                if (definition.part != null && Owned(definition.part, car)) continue;
                // Пока купленное лежит на прежнем месте, новое туда не ставится.
                if (item != null && item.IsSpawned && item.Slot.place == ItemPlace.World
                    && Vector3.Distance(item.transform.position, offer.position) < 0.8f) continue;
                shelf[i] = Spawn(offer.prefab, offer.position, offer.yaw, true);
            }
        }

        static bool Owned(PartDefinition part, CarSystems car)
        {
            if (car.Installed(part.slot) == part) return true;
            foreach (var item in WorldItem.All)
                if (item.IsSpawned && item.Definition.part == part)
                    return true;
            return false;
        }

        // Припас за чертой лавки оплачивается; не хватает денег или деталь унесли из зала — назад на место.
        void Checkout()
        {
            foreach (var pair in shelf)
            {
                var item = pair.Value;
                if (item == null || !item.IsSpawned || !item.Unpaid) continue;
                Vector3 at = Whereabouts(item);
                bool part = item.Definition.part != null;
                if (part ? bay.Contains(at) : shop.Contains(at)) continue;

                if (!part && Wallet.Current != null && Wallet.Current.TrySpend(item.Definition.BuyPrice)) item.SetPaid();
                else Return(pair.Key, item);
            }
        }

        void ReturnUnpaid()
        {
            foreach (var pair in shelf)
                if (pair.Value != null && pair.Value.IsSpawned && pair.Value.Unpaid)
                    Return(pair.Key, pair.Value);
        }

        void Return(int index, WorldItem item) =>
            item.Release(offers[index].position, Quaternion.Euler(0f, offers[index].yaw, 0f), Vector3.zero);

        static Vector3 Whereabouts(WorldItem item)
        {
            var slot = item.Slot;
            if (slot.place == ItemPlace.Trunk) return CarSystems.Current.transform.position;
            if (slot.place == ItemPlace.World) return item.transform.position;
            var hand = ItemHolders.Hand(slot.holder);
            return hand != null ? hand.position : item.transform.position;
        }
    }
}
