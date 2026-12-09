using System;
using Game.Net;
using Game.Player;
using Game.Vehicle;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// Прогон вдвоём без рук: ключ -autodrive. Хост везёт, останавливается,
    /// клиент пересаживается за руль и везёт сам. Оба пишут положение машины в лог.
    /// </summary>
    public class CrewDriveScript : MonoBehaviour
    {
        CarCrew crew;
        float clock;
        float nextLog;
        bool swapRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autodrive") < 0) return;
            Application.targetFrameRate = 60;
            new GameObject(nameof(CrewDriveScript)).AddComponent<CrewDriveScript>();
        }

        void Start()
        {
            crew = FindAnyObjectByType<CarCrew>();
            // Клавиатурный ввод не должен перебивать команды прогона.
            var input = FindAnyObjectByType<DriverInput>();
            if (input != null) input.enabled = false;
        }

        void Update()
        {
            if (crew == null || !crew.IsSpawned) return;
            // Отсчёт идёт с момента, когда в машине двое.
            if (clock == 0f && (crew.Seats.driver == SeatMap.Empty || crew.Seats.navigator == SeatMap.Empty)) return;
            clock += Time.deltaTime;

            if (crew.IsServer) Drive(0f, 4f, 0f);
            else Passenger();

            if (clock < nextLog) return;
            nextLog = clock + 1f;
            Vector3 p = crew.transform.position;
            Debug.Log($"[Прогон] {(crew.IsServer ? "хост" : "клиент")} t={clock:F0} место={crew.LocalSeat} " +
                      $"x={p.x:F1} z={p.z:F1} км/ч={crew.Car.ForwardSpeed * 3.6f:F0}");
        }

        // Клиент: после стоянки забирает руль и едет с поворотом.
        void Passenger()
        {
            if (clock > 11f && !swapRequested)
            {
                swapRequested = true;
                crew.RequestSeatSwap();
            }
            Drive(13f, 17f, 0.3f);
        }

        void Drive(float from, float to, float steer)
        {
            if (crew.LocalSeat != Seat.Driver) return;
            Ignition.Ensure();
            bool go = clock >= from && clock < to;
            crew.SendDriveInput(go
                ? new VehicleInput { pedal = 1f, steer = steer }
                : VehicleInput.Parked);
        }
    }
}
