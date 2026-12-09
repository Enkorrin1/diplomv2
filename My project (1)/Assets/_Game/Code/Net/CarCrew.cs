using System;
using Game.Vehicle;
using Unity.Netcode;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Экипаж общей машины. Клиенты присылают команды, хост проверяет их и меняет состояние.
    /// Одиночная игра — та же сессия с одним участником.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarCrew : NetworkBehaviour
    {
        [SerializeField] float seatSwapMaxSpeed = 0.5f;

        readonly NetworkVariable<ulong> driver = new(SeatMap.Empty);
        readonly NetworkVariable<ulong> navigator = new(SeatMap.Empty);
        readonly NetworkVariable<float> steerShown = new();
        readonly NetworkVariable<float> pedalShown = new();

        CarController car;

        public event Action SeatsChanged;

        public static CarCrew Current { get; private set; }

        public SeatMap Seats => new() { driver = driver.Value, navigator = navigator.Value };

        public Seat LocalSeat => IsSpawned ? Seats.SeatOf(NetworkManager.LocalClientId) : Seat.None;

        public CarController Car => car;

        void Awake() => car = GetComponent<CarController>();

        public override void OnNetworkSpawn()
        {
            Current = this;
            driver.OnValueChanged += OnSeatChanged;
            navigator.OnValueChanged += OnSeatChanged;

            if (!IsServer) return;
            NetworkManager.OnClientConnectedCallback += Join;
            NetworkManager.OnClientDisconnectCallback += Leave;
            // Места от прошлой сессии не должны остаться занятыми.
            Apply(SeatMap.Vacant);
            foreach (ulong client in NetworkManager.ConnectedClientsIds) Join(client);
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
            driver.OnValueChanged -= OnSeatChanged;
            navigator.OnValueChanged -= OnSeatChanged;
            car.Input = VehicleInput.Parked;

            if (!IsServer) return;
            NetworkManager.OnClientConnectedCallback -= Join;
            NetworkManager.OnClientDisconnectCallback -= Leave;
        }

        void OnSeatChanged(ulong previous, ulong current)
        {
            Debug.Log($"[Экипаж] моё место: {LocalSeat}");
            SeatsChanged?.Invoke();
        }

        void Join(ulong client) => Apply(Seats.Join(client));

        void Leave(ulong client)
        {
            // Ушедший водитель не должен оставить педаль нажатой.
            if (Seats.driver == client) Park();
            Apply(Seats.Leave(client));
        }

        void Park()
        {
            car.Input = VehicleInput.Parked;
            steerShown.Value = 0f;
            pedalShown.Value = 0f;
        }

        public bool IsStopped => Mathf.Abs(car.ForwardSpeed) <= seatSwapMaxSpeed;

        public void RequestExit()
        {
            if (IsSpawned) ExitRpc();
        }

        /// <summary>Только хост. Расстояние и занятые руки проверяет тот, кто принял команду.</summary>
        public void TryEnter(ulong client, Seat seat) => Apply(Seats.Enter(client, seat));

        [Rpc(SendTo.Server)]
        void ExitRpc(RpcParams rpc = default)
        {
            // Выйти можно только из стоящей машины.
            ulong client = rpc.Receive.SenderClientId;
            if (IsStopped && Seats.SeatOf(client) != Seat.None) Leave(client);
        }

        void Apply(SeatMap seats)
        {
            driver.Value = seats.driver;
            navigator.Value = seats.navigator;
        }

        public void SendDriveInput(VehicleInput input)
        {
            if (LocalSeat != Seat.Driver) return;
            if (IsServer) Accept(input);
            else DriveRpc(input.pedal, input.steer, input.handbrake);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        void DriveRpc(float pedal, float steer, bool handbrake, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != driver.Value) return;
            Accept(new VehicleInput { pedal = pedal, steer = steer, handbrake = handbrake });
        }

        void Accept(VehicleInput input)
        {
            car.Input = input;
            steerShown.Value = input.steer;
            pedalShown.Value = input.pedal;
        }

        public void RequestSeatSwap()
        {
            if (IsSpawned) SwapSeatRpc();
        }

        [Rpc(SendTo.Server)]
        void SwapSeatRpc(RpcParams rpc = default)
        {
            // Пересадка только на стоящей машине.
            if (!IsStopped) return;
            Park();
            Apply(Seats.Swap(rpc.Receive.SenderClientId));
        }

        /// <summary>Зажигание и фары: только водитель.</summary>
        public void RequestIgnition()
        {
            if (IsSpawned) IgnitionRpc();
        }

        public void RequestLights(Lights mode)
        {
            if (IsSpawned) LightsRpc(mode);
        }

        [Rpc(SendTo.Server)]
        void IgnitionRpc(RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != driver.Value || !TryGetComponent(out CarSystems systems)) return;
            systems.Change((ref CarState s) => CarRules.ToggleEngine(ref s, systems.Config));
        }

        // Повторное нажатие той же клавиши гасит фары.
        [Rpc(SendTo.Server)]
        void LightsRpc(Lights mode, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != driver.Value || !TryGetComponent(out CarSystems systems)) return;
            systems.Change((ref CarState s) => s.lights = s.lights == mode ? Lights.Off : mode);
        }

        void Update()
        {
            // На клиенте руль, колёса и звук берутся из состояния хоста.
            if (IsSpawned && !IsServer) car.Input = new VehicleInput { steer = steerShown.Value, pedal = pedalShown.Value };
        }
    }
}
