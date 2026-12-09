using Game.Net;
using Game.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>Читает действия из карты Drive и отправляет команды экипажу.</summary>
    public class DriverInput : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] CarCrew crew;

        InputActionMap map;
        InputAction pedal, steer, handbrake, swapSeat, exit, takeFromTrunk, ignition, lowBeam, highBeam;
        Seat lastSeat;
        float seatedSince;

        public void Configure(InputActionAsset newActions, CarCrew newCrew)
        {
            actions = newActions;
            crew = newCrew;
        }

        void Awake()
        {
            map = actions.FindActionMap("Drive", true);
            pedal = map.FindAction("Pedal", true);
            steer = map.FindAction("Steer", true);
            handbrake = map.FindAction("Handbrake", true);
            swapSeat = map.FindAction("SwapSeat", true);
            exit = map.FindAction("Exit", true);
            takeFromTrunk = map.FindAction("TakeFromTrunk", true);
            ignition = map.FindAction("Ignition", true);
            lowBeam = map.FindAction("LowBeam", true);
            highBeam = map.FindAction("HighBeam", true);
        }

        void OnEnable() => map.Enable();

        void OnDisable() => map.Disable();

        void Update()
        {
            if (!crew.IsSpawned) return;
            Seat seat = crew.LocalSeat;
            if (seat != lastSeat)
            {
                lastSeat = seat;
                seatedSince = Time.time;
            }
            if (seat == Seat.None) return;
            // Без сознания машину не ведут.
            var avatar = PlayerAvatar.Local;
            if (avatar != null && avatar.TryGetComponent(out PlayerHealth health) && !health.IsAlive)
            {
                crew.SendDriveInput(VehicleInput.Parked);
                return;
            }

            if (swapSeat.WasPressedThisFrame()) crew.RequestSeatSwap();
            // Нажатие, которым сели в машину, не должно тут же высадить.
            if (exit.WasPressedThisFrame() && Time.time - seatedSince > 0.3f) crew.RequestExit();
            if (takeFromTrunk.WasPressedThisFrame() && PlayerAvatar.Local != null)
                PlayerAvatar.Local.GetComponent<PlayerCommands>().TakeFromCabin();
            if (ignition.WasPressedThisFrame()) crew.RequestIgnition();
            if (lowBeam.WasPressedThisFrame()) crew.RequestLights(Lights.Low);
            if (highBeam.WasPressedThisFrame()) crew.RequestLights(Lights.High);

            crew.SendDriveInput(new VehicleInput
            {
                pedal = pedal.ReadValue<float>(),
                steer = steer.ReadValue<float>(),
                handbrake = handbrake.IsPressed()
            });
        }
    }
}
