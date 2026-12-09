using System;
using Game.Items;
using Game.Net;
using Game.Vehicle;
using Unity.Netcode;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Ремонт руками. Игрок держит клавишу, хост отсчитывает время и каждый кадр проверяет
    /// условия. Прерванная работа ничего не тратит.
    /// </summary>
    [RequireComponent(typeof(PlayerAvatar), typeof(PlayerHealth))]
    public class PlayerWork : NetworkBehaviour
    {
        public const ulong NoItem = ulong.MaxValue;

        [SerializeField] float carReach = 4.5f;
        [Tooltip("Вещи, которые появляются, когда деталь сняли с машины.")]
        [SerializeField] WorldItem wheelItem;
        [SerializeField] WorldItem batteryItem;

        readonly NetworkVariable<WorkKind> current = new();
        readonly NetworkVariable<float> progress = new();

        CarZoneKind zone;
        int wheel;
        ulong itemId;
        float elapsed;

        public WorkKind Current => current.Value;
        public float Progress => progress.Value;

        public bool IsConfigured => wheelItem != null && batteryItem != null;

        public void Configure(WorldItem newWheel, WorldItem newBattery)
        {
            wheelItem = newWheel;
            batteryItem = newBattery;
        }

        public void ToggleHood() => ToggleHoodRpc();
        public void Begin(CarZoneKind targetZone, int targetWheel, ulong item) => BeginRpc(targetZone, targetWheel, item);
        public void BeginFlip() => BeginFlipRpc();
        public void BeginHeal(ulong item) => BeginHealRpc(item);
        public void BeginUse(int fixture, ulong item) => BeginUseRpc(fixture, item);
        public void Stop() => StopRpc();

        PlayerHealth health;

        void Awake() => health = GetComponent<PlayerHealth>();

        bool CanHeal => health.IsAlive && health.IsHurt && CarCrew.Current != null
            && CarCrew.Current.Seats.SeatOf(OwnerClientId) == Seat.None
            && WorldItem.Find(itemId) is { } kit && kit.Definition.use == ItemUse.MedKit && !kit.Unpaid && kit.Slot.IsHeldBy(OwnerClientId);

        public static bool HasWrench(ulong player)
        {
            foreach (var item in WorldItem.All)
                if (item.Definition.use == ItemUse.Wrench && item.Slot.IsHeldBy(player))
                    return true;
            return false;
        }

        static CarSystems Car => CarSystems.Current;

        bool AtCar => health.IsAlive && Car != null && CarCrew.Current != null
            && CarCrew.Current.Seats.SeatOf(OwnerClientId) == Seat.None
            && CarCrew.Current.IsStopped
            && Vector3.Distance(transform.position, Car.transform.position) <= carReach;

        bool FromOwner(RpcParams rpc) => rpc.Receive.SenderClientId == OwnerClientId;

        [Rpc(SendTo.Server)]
        void ToggleHoodRpc(RpcParams rpc = default)
        {
            if (!FromOwner(rpc) || !AtCar) return;
            Car.Change((ref CarState s) => s.hoodOpen = !s.hoodOpen);
        }

        [Rpc(SendTo.Server)]
        void BeginRpc(CarZoneKind targetZone, int targetWheel, ulong item, RpcParams rpc = default)
        {
            Cancel();
            if (!FromOwner(rpc) || !AtCar || targetWheel < 0 || targetWheel >= CarState.WheelCount) return;
            zone = targetZone;
            wheel = targetWheel;
            itemId = item;
            current.Value = Find(out _).kind;
        }

        [Rpc(SendTo.Server)]
        void BeginFlipRpc(RpcParams rpc = default)
        {
            Cancel();
            if (FromOwner(rpc) && AtCar && Car.IsFlipped) current.Value = WorkKind.Flip;
        }

        [Rpc(SendTo.Server)]
        void BeginHealRpc(ulong item, RpcParams rpc = default)
        {
            Cancel();
            if (!FromOwner(rpc)) return;
            itemId = item;
            if (CanHeal) current.Value = WorkKind.Heal;
        }

        int fixtureId;

        [Rpc(SendTo.Server)]
        void BeginUseRpc(int fixture, ulong item, RpcParams rpc = default)
        {
            Cancel();
            if (!FromOwner(rpc)) return;
            fixtureId = fixture;
            itemId = item;
            if (UseTime(out _, out _) > 0f) current.Value = WorkKind.Use;
        }

        // Сколько держать клавишу у приспособления; 0 — сейчас нельзя.
        float UseTime(out Fixture fixture, out UseContext context)
        {
            fixture = Fixture.Find(fixtureId);
            WorldItem item = itemId == NoItem ? null : WorldItem.Find(itemId);
            if (item != null && !item.Slot.IsHeldBy(OwnerClientId)) item = null;
            context = new UseContext(OwnerClientId, item);

            if (fixture == null || !health.IsAlive || CarCrew.Current == null
                || CarCrew.Current.Seats.SeatOf(OwnerClientId) != Seat.None
                || Vector3.Distance(transform.position, fixture.Spot) > carReach) return 0f;
            fixture.Describe(context, out float time);
            return time;
        }

        [Rpc(SendTo.Server)]
        void StopRpc(RpcParams rpc = default)
        {
            if (FromOwner(rpc)) Cancel();
        }

        void Cancel()
        {
            current.Value = WorkKind.None;
            progress.Value = 0f;
            elapsed = 0f;
        }

        // Что сейчас можно сделать выбранной вещью; пусто, если вещь уже не в руках.
        Work Find(out WorldItem item)
        {
            item = null;
            var use = ItemUse.None;
            if (itemId != NoItem)
            {
                item = WorldItem.Find(itemId);
                if (item == null || !item.Slot.IsHeldBy(OwnerClientId)) return default;
                use = item.Definition.use;
            }

            var state = Car.State;
            bool underHood = zone is CarZoneKind.CoolantCap or CarZoneKind.OilCap or CarZoneKind.Radiator
                or CarZoneKind.Battery or CarZoneKind.Engine;
            if (underHood && !state.hoodOpen) return default;

            var work = CarWork.Find(state, Car.Config, zone, wheel, use, HasWrench(OwnerClientId));
            // Пустую канистру переливать нечем.
            if (work.IsContinuous && (item == null || item.Amount <= 0f)) return default;
            return work;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || current.Value == WorkKind.None) return;
            // Перевязаться можно и вдали от машины.
            if (current.Value == WorkKind.Heal)
            {
                if (!CanHeal) Cancel();
                else if (Advance(health.MedKitTime))
                {
                    health.UseMedKit();
                    WorldItem.Find(itemId).Consume();
                    Finish();
                }
                return;
            }
            if (current.Value == WorkKind.Use)
            {
                float time = UseTime(out var fixture, out var context);
                if (time <= 0f) Cancel();
                else if (Advance(time))
                {
                    fixture.Use(context);
                    Finish();
                }
                return;
            }
            if (!AtCar)
            {
                Cancel();
                return;
            }

            if (current.Value == WorkKind.Flip)
            {
                if (!Car.IsFlipped) Cancel();
                else if (Advance(Car.Config.flipTime))
                {
                    Car.SetUpright();
                    Finish();
                }
                return;
            }

            var work = Find(out var item);
            if (work.kind != current.Value)
            {
                Cancel();
                return;
            }

            if (work.IsContinuous) Pour(work.kind, item);
            else if (Advance(work.duration))
            {
                Complete(work.kind, item);
                Finish();
            }
        }

        bool Advance(float duration)
        {
            elapsed += Time.deltaTime;
            progress.Value = Mathf.Clamp01(elapsed / duration);
            return elapsed >= duration;
        }

        void Finish()
        {
            Debug.Log($"[Ремонт] игрок {OwnerClientId}: {current.Value} сделано");
            Cancel();
        }

        void Pour(WorkKind kind, WorldItem item)
        {
            var config = Car.Config;
            var state = Car.State;
            float level = kind == WorkKind.PourFuel ? state.fuel : kind == WorkKind.PourCoolant ? state.coolant : state.oil;
            float capacity = kind == WorkKind.PourFuel ? config.tankCapacity
                : kind == WorkKind.PourCoolant ? config.coolantCapacity : config.oilCapacity;

            float volume = Mathf.Min(config.pourRate * Time.deltaTime, item.Amount, capacity - level);
            if (volume <= 0f)
            {
                Cancel();
                return;
            }

            item.SetAmount(item.Amount - volume);
            Car.Change((ref CarState s) =>
            {
                if (kind == WorkKind.PourFuel) s.fuel += volume;
                else if (kind == WorkKind.PourCoolant) s.coolant += volume;
                else s.oil += volume;
            });
            progress.Value = Mathf.Clamp01((level + volume) / capacity);
        }

        void Complete(WorkKind kind, WorldItem item)
        {
            var config = Car.Config;
            int target = wheel;
            switch (kind)
            {
                case WorkKind.RemoveWheel:
                    var anchor = Car.Car.WheelAnchor(target);
                    float side = Mathf.Sign(anchor.localPosition.x);
                    Spawn(wheelItem, anchor.position + Car.transform.right * (side * 0.7f), Car.State.tyres[target]);
                    Car.Change((ref CarState s) => s.SetMissing(target, true));
                    break;
                case WorkKind.InstallWheel:
                    float condition = item.Amount;
                    Car.Change((ref CarState s) =>
                    {
                        var tyres = s.tyres;
                        tyres[target] = condition;
                        s.tyres = tyres;
                        s.SetMissing(target, false);
                    });
                    item.Consume();
                    break;
                case WorkKind.RemoveBattery:
                    // Аккумулятор ставится на землю перед машиной.
                    Spawn(batteryItem, Car.transform.TransformPoint(-0.4f, 0.8f, 2.9f), Car.State.battery);
                    Car.Change((ref CarState s) => s.batteryRemoved = true);
                    break;
                case WorkKind.InstallBattery:
                    float charge = item.Amount;
                    Car.Change((ref CarState s) =>
                    {
                        s.battery = charge;
                        s.batteryRemoved = false;
                    });
                    item.Consume();
                    break;
                case WorkKind.PatchRadiator:
                    Car.Change((ref CarState s) => s.radiator = Mathf.Min(1f, s.radiator + config.radiatorPatch));
                    item.Consume();
                    break;
                case WorkKind.RepairFrame:
                    Car.Change((ref CarState s) => CarRules.RepairFrame(ref s, config));
                    item.Consume();
                    break;
            }
        }

        static void Spawn(WorldItem prefab, Vector3 position, float amount)
        {
            var item = Instantiate(prefab, position, Quaternion.Euler(0f, Car.transform.eulerAngles.y, 0f));
            item.Prepare(Guid.NewGuid().ToString("N"), amount);
            item.NetworkObject.Spawn(true);
        }
    }
}
