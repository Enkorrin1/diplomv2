using System;
using System.Collections.Generic;
using System.Text;
using Game.Items;
using Game.Net;
using Game.Player;
using Game.Vehicle;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// Прогон пешего режима вдвоём: ключ -autocargo. Оба выходят, одновременно берут одну
    /// канистру, укладывают груз, спорят за руль, уезжают; клиент отключается с вещью.
    /// </summary>
    public class CargoRunScript : MonoBehaviour
    {
        readonly List<(float at, Action run)> steps = new();
        float clock;
        int next;
        bool host;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autocargo") < 0) return;
            Application.targetFrameRate = 60;
            new GameObject(nameof(CargoRunScript)).AddComponent<CargoRunScript>();
        }

        void Start()
        {
            var input = FindAnyObjectByType<DriverInput>();
            if (input != null) input.enabled = false;
        }

        static CarCrew Crew => CarCrew.Current;
        static PlayerAvatar Me => PlayerAvatar.Local;
        static PlayerCommands Commands => Me.GetComponent<PlayerCommands>();

        void Plan()
        {
            float side = host ? -0.6f : 0.6f;
            Step(1f, () => Crew.RequestExit());
            Step(2.5f, () => Stand(Item(1).transform.position + new Vector3(host ? -1f : 1f, 0f, 0f)));
            Step(3.5f, () => Commands.Take(Item(1)));
            Step(4.5f, () => Report("оба взяли одну канистру"));
            Step(4.6f, () => { if (!host) Stand(Item(4).transform.position + new Vector3(0f, 0f, -1f)); });
            Step(5.5f, () => { if (!host) Commands.Take(Item(4)); });
            Step(6.5f, () => Stand(Crew.transform.TransformPoint(side, 0f, -3.1f)));
            Step(7.5f, () => { if (host) Commands.ToggleTrunk(); });
            Step(8.5f, StowAll);
            Step(9.5f, () => Report("уложено"));
            Step(10f, () => { if (host) Commands.ToggleTrunk(); });
            Step(10.5f, () => Stand(Crew.transform.TransformPoint(host ? -1.6f : 1.6f, 0f, 0f)));
            Step(11.5f, () => Commands.Enter(Seat.Driver));
            Step(12.5f, () => { if (Crew.LocalSeat == Seat.None) Commands.Enter(Seat.Navigator); });
            Step(13.5f, () => Report("сели"));
            Step(17f, () => { if (Crew.LocalSeat == Seat.Navigator) Commands.TakeFromCabin(); });
            Step(22f, () => Report("приехали"));
            Step(23f, () => { if (!host) Application.Quit(); });
            Step(26f, () => Report("клиент ушёл"));
        }

        void Step(float at, Action run) => steps.Add((at, run));

        void Update()
        {
            if (Crew == null || !Crew.IsSpawned || Me == null) return;
            if (clock == 0f)
            {
                if (Crew.Seats.driver == SeatMap.Empty || Crew.Seats.navigator == SeatMap.Empty) return;
                host = Crew.IsServer;
                Plan();
            }
            clock += Time.deltaTime;

            if (clock > 13f) Ignition.Ensure();
            if (Crew.LocalSeat == Seat.Driver && clock > 14f)
                Crew.SendDriveInput(clock < 19f ? new VehicleInput { pedal = 1f } : VehicleInput.Parked);

            while (next < steps.Count && clock >= steps[next].at) steps[next++].run();
        }

        // Первая по постоянному ID вещь вида — одна и та же у обоих.
        static WorldItem Item(int kind)
        {
            WorldItem best = null;
            foreach (var item in WorldItem.All)
                if (item.Definition.kind == kind &&
                    (best == null || string.CompareOrdinal(item.PersistentId, best.PersistentId) < 0))
                    best = item;
            return best;
        }

        static void Stand(Vector3 position)
        {
            position.y = 0.15f;
            Vector3 toCar = Crew.transform.position - position;
            Me.Place(position, Mathf.Atan2(toCar.x, toCar.z) * Mathf.Rad2Deg);
        }

        static void StowAll()
        {
            foreach (var item in WorldItem.All)
                if (item.Slot.IsHeldBy(Me.OwnerClientId))
                    Commands.Stow(item);
        }

        void Report(string stage)
        {
            var text = new StringBuilder();
            var ids = new HashSet<string>();
            foreach (var item in WorldItem.All)
            {
                ids.Add(item.PersistentId);
                var slot = item.Slot;
                if (slot.place != ItemPlace.World)
                    text.Append($" {item.Definition.title}:{slot.place}:игрок={slot.holder}:место={slot.index}");
            }
            Vector3 car = Crew.transform.position;
            Debug.Log($"[Груз] {(host ? "хост" : "клиент")} «{stage}» вещей={WorldItem.All.Count} разныхID={ids.Count} " +
                      $"крышка={(CargoHold.Current.IsOpen ? "открыта" : "закрыта")} моё место={Crew.LocalSeat} " +
                      $"машина z={car.z:F1} |{text}");
        }
    }
}
