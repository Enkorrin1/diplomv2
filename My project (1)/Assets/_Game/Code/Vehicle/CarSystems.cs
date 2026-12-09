using System;
using Unity.Netcode;
using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>
    /// Живое состояние машины: хост считает расход, нагрев и удары и сообщает всем.
    /// Ходовая получает отсюда тягу и состояние каждой шины.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarSystems : NetworkBehaviour
    {
        [SerializeField] CarSystemsConfig config;
        [SerializeField] PartCatalog catalog;

        readonly NetworkVariable<CarState> state = new();
        readonly NetworkVariable<Loadout> loadout = new();

        CarController car;
        Rigidbody body;
        float cargoMass;

        public static CarSystems Current { get; private set; }

        public CarSystemsConfig Config => config;
        public CarState State => state.Value;
        public CarController Car => car;

        public void Configure(CarSystemsConfig newConfig) => config = newConfig;
        public void ConfigureParts(PartCatalog newCatalog) => catalog = newCatalog;

        public PartCatalog Catalog => catalog;
        public Loadout Parts => loadout.Value;
        public CarTuning Tuning => CarTuning.From(catalog, loadout.Value);

        public PartDefinition Installed(PartSlot slot) => catalog != null ? catalog.Find(loadout.Value.Get(slot)) : null;

        /// <summary>Только хост: поставить деталь на её место.</summary>
        public void Install(PartDefinition part)
        {
            var next = loadout.Value;
            next.Set(part.slot, part.id);
            loadout.Value = next;
        }

        void Awake()
        {
            car = GetComponent<CarController>();
            body = GetComponent<Rigidbody>();
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (!IsServer) return;
            state.Value = CarRules.Initial(config);
            if (catalog != null) loadout.Value = catalog.Factory();
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Только хост: изменить состояние одной операцией.</summary>
        public void Change(RefAction change)
        {
            var next = state.Value;
            change(ref next);
            state.Value = next;
        }

        public delegate void RefAction(ref CarState state);

        /// <summary>Только хост: масса груза влияет на расход.</summary>
        public void SetCargo(float mass) => cargoMass = mass;

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;

            var next = state.Value;
            float speed = Mathf.Abs(car.ForwardSpeed);
            VehicleMath.ResolvePedals(car.Input.pedal, car.ForwardSpeed, out float drive, out _);
            var tuning = Tuning;
            CarRules.Tick(ref next, config, tuning, Mathf.Abs(drive), speed, cargoMass, Time.fixedDeltaTime);

            for (int i = 0; i < car.WheelTotal; i++)
            {
                float wear = car.TyreHazard(i) * tuning.tyreWear;
                if (wear > 0f) CarRules.WearTyre(ref next, i, wear * speed * Time.fixedDeltaTime);
                float rocks = car.RockHazard(i);
                if (rocks > 0f) CarRules.Rocks(ref next, config, tuning, rocks * speed * Time.fixedDeltaTime / car.WheelTotal);
            }
            // На ходу капот захлопывается.
            if (next.hoodOpen && speed > 3f) next.hoodOpen = false;
            state.Value = next;
        }

        void Update()
        {
            if (!IsSpawned) return;

            var s = state.Value;
            var tuning = Tuning;
            car.Power = CarRules.Power(s, config) * tuning.power;
            car.RoadGrip = tuning.roadGrip;
            car.DirtGrip = tuning.dirtGrip;
            car.PartMass = tuning.mass;
            for (int i = 0; i < car.WheelTotal; i++)
            {
                bool flat = s.IsFlat(i);
                car.SetTyre(i, flat ? config.flatGrip : 1f, flat ? config.flatDrag : 1f,
                    flat ? config.flatRadius : 1f, !s.IsMissing(i));
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!IsSpawned || !IsServer) return;
            // Мелкие предметы машину не повреждают.
            if (collision.rigidbody != null && collision.rigidbody.mass < 100f) return;

            var contact = collision.GetContact(0);
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            if (speed <= config.impactThreshold) return;

            bool front = transform.InverseTransformPoint(contact.point).z > 1.5f;
            var tuning = Tuning;
            Change((ref CarState s) => CarRules.ApplyImpact(ref s, config, tuning, speed, front));
            Debug.Log($"[Машина] удар {speed:F1} м/с, каркас {state.Value.frame:P0}, радиатор {state.Value.radiator:P0}");
        }

        public bool IsFlipped => transform.up.y < 0.4f;

        /// <summary>Только хост: ставит машину на колёса.</summary>
        public void SetUpright()
        {
            var position = body.position + Vector3.up * 1f;
            var rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            body.position = position;
            body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }
}
