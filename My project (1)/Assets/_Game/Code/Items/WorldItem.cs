using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Game.Items
{
    /// <summary>
    /// Физическая вещь с постоянным ID. Место хранит хост; каждый экземпляр игры сам
    /// ставит вещь в мир, в руки или в багажник по этому состоянию.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class WorldItem : NetworkBehaviour
    {
        static readonly List<WorldItem> all = new();

        [SerializeField] string persistentId;
        [SerializeField] ItemDefinition definition;

        readonly NetworkVariable<ItemSlot> slot = new();
        readonly NetworkVariable<float> amount = new();
        readonly NetworkVariable<bool> unpaid = new();
        readonly NetworkVariable<FixedString64Bytes> id = new();
        readonly NetworkVariable<Vector3> position = new();
        readonly NetworkVariable<Quaternion> rotation = new(Quaternion.identity);

        Rigidbody body;
        Collider[] colliders;
        Renderer[] renderers;

        public static IReadOnlyList<WorldItem> All => all;
        public string PersistentId => IsSpawned ? id.Value.ToString() : persistentId;
        public ItemDefinition Definition => definition;
        public ItemSlot Slot => slot.Value;

        /// <summary>Сколько в вещи осталось: литры, заряд или целость.</summary>
        public float Amount => amount.Value;

        /// <summary>Название вместе с тем, что осталось внутри.</summary>
        public string Title => definition.Describe(amount.Value);

        /// <summary>Только хост.</summary>
        public void SetAmount(float value) => amount.Value = Mathf.Clamp(value, 0f, definition.capacity);

        // Для вещи, созданной во время игры: задаётся до Spawn.
        float? spawnAmount;
        bool spawnUnpaid;

        public void Prepare(string newId, float startAmount, bool forSale = false)
        {
            persistentId = newId;
            spawnAmount = startAmount;
            spawnUnpaid = forSale;
        }

        /// <summary>Лежит в лавке и ещё не оплачено.</summary>
        public bool Unpaid => unpaid.Value;

        /// <summary>Только хост.</summary>
        public void SetPaid() => unpaid.Value = false;

        /// <summary>
        /// Только хост: вещь потрачена. Расставленную в сцене Netcode просит не уничтожать — только убрать.
        /// </summary>
        public void Consume() => NetworkObject.Despawn(NetworkObject.IsSceneObject != true);

        public void Configure(ItemDefinition newDefinition) => definition = newDefinition;

        public void AssignId(string id) => persistentId = id;

        public ItemRecord Record => new()
        {
            id = NetworkObjectId,
            kind = definition.kind,
            large = definition.large,
            width = definition.width,
            depth = definition.depth,
            stack = definition.stack,
            slot = slot.Value
        };

        public static List<ItemRecord> Records()
        {
            var records = new List<ItemRecord>(all.Count);
            foreach (var item in all) records.Add(item.Record);
            return records;
        }

        public static WorldItem Find(ulong networkId)
        {
            foreach (var item in all)
                if (item.NetworkObjectId == networkId)
                    return item;
            return null;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>();
            renderers = GetComponentsInChildren<Renderer>();
        }

        public override void OnNetworkSpawn()
        {
            all.Add(this);
            slot.OnValueChanged += OnSlotChanged;
            if (IsServer)
            {
                slot.Value = ItemSlot.World;
                id.Value = persistentId;
                amount.Value = spawnAmount ?? definition.capacity;
                unpaid.Value = spawnUnpaid;
                position.Value = transform.position;
                rotation.Value = transform.rotation;
            }
            Apply();
        }

        public override void OnNetworkDespawn()
        {
            all.Remove(this);
            slot.OnValueChanged -= OnSlotChanged;
            // Израсходованная вещь исчезает у всех.
            if (!NetworkManager.ShutdownInProgress) gameObject.SetActive(false);
        }

        /// <summary>Только хост: переносит вещь в руки, карман или багажник.</summary>
        public void MoveTo(ItemSlot newSlot) => slot.Value = newSlot;

        /// <summary>Только хост: кладёт вещь в мир с заданной скоростью.</summary>
        public void Release(Vector3 at, Quaternion facing, Vector3 velocity)
        {
            transform.SetPositionAndRotation(at, facing);
            position.Value = at;
            rotation.Value = facing;
            slot.Value = ItemSlot.World;
            body.position = at;
            body.rotation = facing;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.zero;
        }

        void OnSlotChanged(ItemSlot previous, ItemSlot current) => Apply();

        void Apply()
        {
            var place = slot.Value.place;
            bool free = place == ItemPlace.World && IsServer;

            if (!free && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = !free;
            body.interpolation = free ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;

            foreach (var itemCollider in colliders)
            {
                itemCollider.enabled = place == ItemPlace.World || place == ItemPlace.Trunk;
                // В багажнике вещь только видна лучу взгляда и никого не толкает.
                itemCollider.isTrigger = place == ItemPlace.Trunk;
            }
            foreach (var itemRenderer in renderers) itemRenderer.enabled = place != ItemPlace.Pocket;
        }

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || slot.Value.place != ItemPlace.World) return;
            if ((body.position - position.Value).sqrMagnitude > 0.0004f || Quaternion.Angle(body.rotation, rotation.Value) > 1f)
            {
                position.Value = body.position;
                rotation.Value = body.rotation;
            }
        }

        void LateUpdate()
        {
            if (!IsSpawned) return;

            switch (slot.Value.place)
            {
                case ItemPlace.World when !IsServer:
                    float blend = 15f * Time.deltaTime;
                    transform.SetPositionAndRotation(
                        Vector3.Lerp(transform.position, position.Value, blend),
                        Quaternion.Slerp(transform.rotation, rotation.Value, blend));
                    break;
                case ItemPlace.Hands:
                    var hand = ItemHolders.Hand(slot.Value.holder);
                    if (hand != null) transform.SetPositionAndRotation(hand.position, hand.rotation);
                    break;
                case ItemPlace.Trunk:
                    var cargo = CargoHold.Current;
                    if (cargo == null) break;
                    cargo.Pose(definition, slot.Value.index, StackLevel(), out Vector3 at, out Quaternion facing);
                    transform.SetPositionAndRotation(at, facing);
                    break;
            }
        }

        // Номер в стопке: сколько вещей той же ячейки лежит ниже.
        int StackLevel()
        {
            int level = 0;
            foreach (var other in all)
                if (other != this && other.Slot.place == ItemPlace.Trunk && other.Slot.index == slot.Value.index
                    && other.NetworkObjectId < NetworkObjectId)
                    level++;
            return level;
        }
    }
}
