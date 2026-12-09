using Game.Vehicle;
using Unity.Netcode;
using UnityEngine;

namespace Game.Items
{
    /// <summary>Багажник: сетка мест, крышка и масса груза.</summary>
    [RequireComponent(typeof(CarController))]
    public class CargoHold : NetworkBehaviour
    {
        [SerializeField] int columns = 4;
        [SerializeField] int rows = 2;
        [SerializeField] Vector2 cellSize = new(0.38f, 0.48f);
        [Tooltip("Передний левый угол пола багажника в координатах машины.")]
        [SerializeField] Vector3 floorCorner = new(-0.76f, -0.085f, -1.16f);
        [SerializeField] Transform lid;
        [SerializeField] float lidOpenAngle = 75f;
        [Tooltip("Подсветка мест, куда ляжет вещь.")]
        [SerializeField] Transform marker;
        [Tooltip("На ходу крышка захлопывается, м/с.")]
        [SerializeField] float lidSlamSpeed = 3f;
        [Tooltip("Во сколько раз груз «тяжелее» для физики и расхода.")]
        [SerializeField] float feltWeight = 4f;

        readonly NetworkVariable<bool> open = new();

        CarController car;
        Quaternion lidClosed;
        float lidAngle;

        public static CargoHold Current { get; private set; }

        public int Columns => columns;
        public int Rows => rows;
        public bool IsOpen => open.Value;

        public void Configure(Transform newLid, Transform newMarker)
        {
            lid = newLid;
            marker = newMarker;
        }

        public void Mark(ItemDefinition item, int cell)
        {
            if (marker == null) return;
            Pose(item, cell, 0, out Vector3 position, out Quaternion rotation);
            marker.SetPositionAndRotation(position + rotation * Vector3.up * 0.01f, rotation);
            marker.localScale = new Vector3(item.width * cellSize.x, 0.01f, item.depth * cellSize.y);
            marker.gameObject.SetActive(true);
        }

        public void ClearMark()
        {
            if (marker != null) marker.gameObject.SetActive(false);
        }

        void Awake()
        {
            car = GetComponent<CarController>();
            if (lid != null) lidClosed = lid.localRotation;
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (IsServer) open.Value = false;
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Только хост.</summary>
        public void SetOpen(bool value) => open.Value = value;

        public void Pose(ItemDefinition item, int cell, int level, out Vector3 position, out Quaternion rotation)
        {
            int column = cell % columns;
            int row = cell / columns;
            var local = floorCorner + new Vector3(
                (column + item.width * 0.5f) * cellSize.x,
                level * item.height,
                -(row + item.depth * 0.5f) * cellSize.y);
            position = transform.TransformPoint(local);
            rotation = transform.rotation;
        }

        void Update()
        {
            if (lid != null)
            {
                lidAngle = Mathf.MoveTowards(lidAngle, open.Value ? lidOpenAngle : 0f, 180f * Time.deltaTime);
                lid.localRotation = lidClosed * Quaternion.AngleAxis(lidAngle, Vector3.right);
            }

            if (!IsSpawned || !IsServer) return;

            if (open.Value && Mathf.Abs(car.ForwardSpeed) > lidSlamSpeed) open.Value = false;

            float mass = 0f;
            foreach (var item in WorldItem.All)
                if (item.Slot.place == ItemPlace.Trunk)
                    mass += item.Definition.mass;
            // Груз ощущается сильнее своего веса: от укладки должно что-то зависеть.
            car.CargoMass = mass * feltWeight;
            if (TryGetComponent(out CarSystems systems)) systems.SetCargo(mass * feltWeight);
        }
    }
}
