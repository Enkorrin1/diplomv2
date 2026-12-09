using Game.Items;
using Game.Net;
using Unity.Netcode;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Команды участника миру. Хост проверяет каждую по своему состоянию и только потом
    /// что-то меняет, поэтому двое не получат одну вещь или одно место.
    /// </summary>
    [RequireComponent(typeof(PlayerAvatar))]
    public class PlayerCommands : NetworkBehaviour
    {
        [SerializeField] float itemReach = 3.5f;
        [SerializeField] float carReach = 4.5f;
        [SerializeField] float throwSpeed = 9f;
        [SerializeField] float heavyThrowSpeed = 4f;

        public void Take(WorldItem item) => TakeRpc(item.NetworkObjectId);
        public void Stow(WorldItem item) => StowRpc(item.NetworkObjectId);
        public void Release(WorldItem item, Vector3 origin, Vector3 direction, bool thrown) =>
            ReleaseRpc(item.NetworkObjectId, origin, direction, thrown);
        public void ToggleTrunk() => ToggleTrunkRpc();
        public void Enter(Seat seat) => EnterRpc(seat);
        public void TakeFromCabin() => TakeFromCabinRpc();

        bool FromOwner(RpcParams rpc) => rpc.Receive.SenderClientId == OwnerClientId;

        static CarCrew Crew => CarCrew.Current;

        bool OnFoot => Crew != null && Crew.Seats.SeatOf(OwnerClientId) == Seat.None
            && (!TryGetComponent(out PlayerHealth health) || health.IsAlive);

        bool NearCar => Crew != null && Vector3.Distance(transform.position, Crew.transform.position) <= carReach;

        [Rpc(SendTo.Server)]
        void TakeRpc(ulong itemId, RpcParams rpc = default)
        {
            var item = WorldItem.Find(itemId);
            if (!FromOwner(rpc) || !OnFoot || item == null) return;
            if (Vector3.Distance(transform.position, item.transform.position) > itemReach) return;
            if (item.Slot.place == ItemPlace.Trunk && (CargoHold.Current == null || !CargoHold.Current.IsOpen)) return;
            if (ItemRules.TryTake(WorldItem.Records(), item.Record, OwnerClientId, out var slot)) item.MoveTo(slot);
        }

        [Rpc(SendTo.Server)]
        void StowRpc(ulong itemId, RpcParams rpc = default)
        {
            var item = WorldItem.Find(itemId);
            var cargo = CargoHold.Current;
            if (!FromOwner(rpc) || !OnFoot || !NearCar || item == null || cargo == null || !cargo.IsOpen) return;
            if (ItemRules.TryStow(WorldItem.Records(), item.Record, OwnerClientId, cargo.Columns, cargo.Rows, out var slot))
                item.MoveTo(slot);
        }

        [Rpc(SendTo.Server)]
        void ReleaseRpc(ulong itemId, Vector3 origin, Vector3 direction, bool thrown, RpcParams rpc = default)
        {
            var item = WorldItem.Find(itemId);
            if (!FromOwner(rpc) || !OnFoot || item == null || !item.Slot.IsHeldBy(OwnerClientId)) return;
            if (Vector3.Distance(transform.position, origin) > 3f) return;

            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
            // Вещь не должна оказаться за стеной: укорачиваем вынос до препятствия.
            float distance = 0.9f;
            foreach (var hit in Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && hit.transform != item.transform)
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.25f));

            float speed = thrown ? (item.Definition.large ? heavyThrowSpeed : throwSpeed) : 0.5f;
            Vector3 velocity = direction * speed + (thrown ? Vector3.up * 1.5f : Vector3.zero);
            item.Release(origin + direction * distance - Vector3.up * (item.Definition.height * 0.5f),
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f), velocity);
        }

        [Rpc(SendTo.Server)]
        void ToggleTrunkRpc(RpcParams rpc = default)
        {
            var cargo = CargoHold.Current;
            if (!FromOwner(rpc) || !OnFoot || !NearCar || cargo == null || !Crew.IsStopped) return;
            cargo.SetOpen(!cargo.IsOpen);
        }

        [Rpc(SendTo.Server)]
        void EnterRpc(Seat seat, RpcParams rpc = default)
        {
            if (!FromOwner(rpc) || !OnFoot || !NearCar) return;
            // С крупной вещью в руках в салон не сесть.
            if (ItemRules.HandsBusy(WorldItem.Records(), OwnerClientId)) return;
            Crew.TryEnter(OwnerClientId, seat);
        }

        // Штурман достаёт мелкую вещь из багажника через салон, даже на ходу.
        // Одиночный водитель — только на стоянке.
        [Rpc(SendTo.Server)]
        void TakeFromCabinRpc(RpcParams rpc = default)
        {
            if (!FromOwner(rpc) || Crew == null) return;
            Seat seat = Crew.Seats.SeatOf(OwnerClientId);
            bool solo = NetworkManager.ConnectedClientsIds.Count == 1;
            if (seat != Seat.Navigator && !(seat == Seat.Driver && solo && Crew.IsStopped)) return;

            var records = WorldItem.Records();
            records.Sort((a, b) => a.id.CompareTo(b.id));
            foreach (var record in records)
            {
                if (record.slot.place != ItemPlace.Trunk || record.large) continue;
                if (!ItemRules.TryTake(records, record, OwnerClientId, out var slot)) continue;
                WorldItem.Find(record.id).MoveTo(slot);
                return;
            }
        }

        public override void OnNetworkDespawn()
        {
            // Ушедший игрок не уносит вещи с собой.
            if (!IsServer || NetworkManager.ShutdownInProgress) return;
            int dropped = 0;
            foreach (var item in WorldItem.All)
            {
                if (!item.IsSpawned || !item.Slot.IsHeldBy(OwnerClientId)) continue;
                Vector3 at = transform.position + Vector3.up * (1.2f + 0.4f * dropped++);
                item.Release(at, Quaternion.identity, Vector3.zero);
            }
        }
    }
}
