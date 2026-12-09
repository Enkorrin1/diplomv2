using System;
using System.Collections;
using Game.Items;
using Game.Journey;
using Game.Net;
using Game.Player;
using Game.Station;
using Game.Vehicle;
using Unity.Netcode;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// СТО вдвоём: -host -autopair и -join адрес -autopair. Второй покупает, ставит деталь и
    /// открывает ворота, хост проезжает длинную дорогу, оба получают разбор.
    /// </summary>
    public class StationPairScript : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autopair") < 0) return;
            Application.targetFrameRate = 60;
            DontDestroyOnLoad(new GameObject(nameof(StationPairScript)).AddComponent<StationPairScript>().gameObject);
        }

        static PlayerAvatar Me => PlayerAvatar.Local;
        static CarSystems Car => CarSystems.Current;
        static CarCrew Crew => CarCrew.Current;
        static Expedition Station => Expedition.Current;
        static bool Host => NetworkManager.Singleton.IsServer;

        IEnumerator Start()
        {
            while (Crew == null || Car == null || Me == null || Station == null || Crew.LocalSeat == Seat.None) yield return null;
            var input = FindAnyObjectByType<DriverInput>();
            if (input != null) input.enabled = false;
            yield return Host ? Drive() : Prepare();
            Application.Quit();
        }

        IEnumerator Drive()
        {
            while (NetworkManager.Singleton.ConnectedClientsIds.Count < 2) yield return null;
            yield return new WaitForSeconds(2f);
            Wallet.Current.Earn(200);
            Report("двое в сборе");
            while (Station.IsHome) yield return null;
            Report("ворота открыл напарник");
            yield return new WaitForSeconds(2.5f);

            var route = Storm.Current.Route;
            yield return Autopilot.Drive(route, RouteMath.Length(route) - 12f);
            while (Storm.Current.Phase == RunPhase.Running && Car.transform.position.z < -22f)
            {
                Crew.SendDriveInput(new VehicleInput { pedal = Car.Car.ForwardSpeed < 4f ? 0.6f : 0f });
                yield return null;
            }
            yield return Autopilot.Stop();
            while (Station.Reports == 0) yield return null;
            Report("разбор получен");
            yield return new WaitForSeconds(4f);
        }

        IEnumerator Prepare()
        {
            yield return new WaitForSeconds(4f);
            Report("напарник в машине");
            Crew.RequestExit();
            yield return new WaitForSeconds(1.5f);
            var commands = Me.GetComponent<PlayerCommands>();
            var work = Me.GetComponent<PlayerWork>();

            var water = Find(i => i.Unpaid && i.Definition.use == ItemUse.Coolant);
            Stand(water.transform.position + new Vector3(1.8f, 0f, 0f), water.transform.position);
            yield return new WaitForSeconds(1.5f);
            commands.Take(water);
            yield return new WaitForSeconds(1f);
            Stand(new Vector3(-4f, 0f, -18f), Vector3.zero);
            yield return new WaitForSeconds(1.5f);
            Report($"купил воду, оплачена={!water.Unpaid}");
            commands.Release(water, Me.Head.position, Me.transform.forward, false);
            yield return new WaitForSeconds(1f);

            var guard = Find(i => i.Definition.title == "Защита днища");
            Stand(guard.transform.position + new Vector3(-1.8f, 0f, 0f), guard.transform.position);
            yield return new WaitForSeconds(1.5f);
            commands.Take(guard);
            yield return new WaitForSeconds(1f);
            Stand(Car.transform.TransformPoint(2.4f, 0f, 0.5f), Car.transform.position);
            yield return new WaitForSeconds(1.5f);
            work.BeginUse(Fixture.ForParts.Id, guard.NetworkObjectId);
            yield return new WaitForSeconds(Station.Config.fitTime + 2f);
            Report($"установка у напарника: «{Car.Installed(PartSlot.Underbody)?.title}»");

            var lever = FindAnyObjectByType<DepartureLever>();
            Stand(lever.transform.position + new Vector3(-1.8f, 0f, 0f), lever.transform.position);
            yield return new WaitForSeconds(1.5f);
            work.BeginUse(lever.Id, PlayerWork.NoItem);
            yield return new WaitForSeconds(Station.Config.leverTime + 2f);
            Report("рычаг у напарника");

            while (Station.Reports == 0) yield return null;
            Report($"разбор у напарника: {Station.Report.notes.Replace('\n', ';')}; точек пути {Station.Report.path.Length}");
        }

        static WorldItem Find(Predicate<WorldItem> match)
        {
            foreach (var item in WorldItem.All)
                if (item.IsSpawned && match(item))
                    return item;
            return null;
        }

        static void Stand(Vector3 feet, Vector3 target)
        {
            feet.y = 0.12f;
            Vector3 aim = target - (feet + Vector3.up * 1.65f);
            Me.Place(feet, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg);
        }

        static void Report(string stage) =>
            Debug.Log($"[СТО вдвоём] {(Host ? "хост" : "напарник")}: «{stage}» этап={Station.Stage} буря={Storm.Current.Phase} " +
                      $"монеты={Wallet.Current.Coins} днище=«{Car.Installed(PartSlot.Underbody)?.title}» каркас={Car.State.frame:0.00}");
    }
}
