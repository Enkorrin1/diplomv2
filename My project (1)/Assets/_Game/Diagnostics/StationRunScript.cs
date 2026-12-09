using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Items;
using Game.Journey;
using Game.Net;
using Game.Player;
using Game.Station;
using Game.Vehicle;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// Круг СТО в оконной сборке: -host -autostation папка. Покупка, установка деталей, продажа,
    /// колонка, выезд по короткой дороге за генератором, возвращение и разбор.
    /// </summary>
    public class StationRunScript : MonoBehaviour
    {
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-autostation");
            if (index < 0 || index + 1 >= args.Length) return;
            Application.targetFrameRate = 60;
            var run = new GameObject(nameof(StationRunScript)).AddComponent<StationRunScript>();
            run.folder = args[index + 1];
            DontDestroyOnLoad(run.gameObject);
        }

        static PlayerAvatar Me => PlayerAvatar.Local;
        static PlayerCommands Commands => Me.GetComponent<PlayerCommands>();
        static PlayerWork Work => Me.GetComponent<PlayerWork>();
        static CarSystems Car => CarSystems.Current;
        static CarCrew Crew => CarCrew.Current;
        static Expedition Station => Expedition.Current;
        static Storm Front => Storm.Current;
        static Wallet Money => Wallet.Current;

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            while (Crew == null || Car == null || Me == null || Station == null || Crew.LocalSeat != Seat.Driver) yield return null;
            var input = FindAnyObjectByType<DriverInput>();
            if (input != null) input.enabled = false;
            var view = FindAnyObjectByType<VehicleCamera>();
            view.SetCockpit(false);
            yield return new WaitForSeconds(2f);
            Report("старт");
            yield return Capture("1_start");

            Crew.RequestExit();
            yield return new WaitForSeconds(1f);

            Stand(new Vector3(-3.5f, 0f, -26f), new Vector3(-10f, 0.6f, -17f));
            yield return new WaitForSeconds(1f);
            yield return Capture("2_shop");
            Stand(new Vector3(3.5f, 0f, -28f), new Vector3(10f, 0.6f, -19f));
            yield return new WaitForSeconds(1f);
            yield return Capture("3_parts");
            Stand(new Vector3(-5.8f, 0f, -4f), new Vector3(-8f, 0.9f, -4f));
            yield return new WaitForSeconds(1f);
            yield return Capture("4_recon");

            // Купить канистру воды: оплата за чертой.
            var water = Offered(ItemUse.Coolant);
            Stand(water.transform.position + new Vector3(1.8f, 0f, 0f), water.transform.position);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("5_price");
            int before = Money.Coins;
            Commands.Take(water);
            yield return new WaitForSeconds(0.5f);
            Report($"взял воду, не оплачена={water.Unpaid}");
            Stand(new Vector3(-4f, 0f, -18f), new Vector3(0f, 0f, 0f));
            yield return new WaitForSeconds(1f);
            Report($"вынес за черту, не оплачена={water.Unpaid}, списано {before - Money.Coins}");
            yield return Stow(water);

            // Деньги на детали для проверки.
            Money.Earn(600);
            yield return Fit("Защита днища", null);
            yield return Fit("Двигатель экономный", "6_card");
            yield return Capture("7_fitted");

            // Продать снятый заводской двигатель.
            var old = Named("Двигатель заводской");
            if (old == null) Debug.LogError("[Прогон СТО] снятый двигатель не появился");
            else
            {
                yield return Take(old);
                var intake = FindAnyObjectByType<IntakeTable>();
                Stand(intake.transform.position + new Vector3(2f, 0f, 0f), intake.transform.position);
                yield return new WaitForSeconds(0.8f);
                yield return Capture("8_intake");
                before = Money.Coins;
                yield return Use(intake, old);
                Report($"продал снятый двигатель, получено {Money.Coins - before}");
            }

            // Колонка топлива.
            Pump fuel = null;
            foreach (var pump in FindObjectsByType<Pump>())
                if (fuel == null || pump.transform.position.z < fuel.transform.position.z)
                    fuel = pump;
            Stand(fuel.transform.position + new Vector3(-1.8f, 0f, 0f), fuel.transform.position);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("9_pump");
            float litres = Car.State.fuel;
            yield return Use(fuel, null);
            Report($"колонка залила {Car.State.fuel - litres:0.0} л");

            var lever = FindAnyObjectByType<DepartureLever>();
            Stand(lever.transform.position + new Vector3(-1.8f, 0f, 0f), lever.transform.position);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("10_lever");
            yield return Use(lever, null);
            yield return new WaitForSeconds(2.5f);
            Report("рычаг");

            yield return Enter();
            view.SetCockpit(false);
            Vector3[] line = ShortWay(out float forkMark, out float exitMark);
            float warehouse = RouteMath.Progress(line, new Vector3(78f, 0f, 142f), 0f, float.MaxValue);
            yield return Autopilot.Drive(line, forkMark - 10f);
            yield return Capture("11_fork");
            float frame = Car.State.frame, oil = Car.State.oil;
            yield return Autopilot.Drive(line, warehouse, 11f);
            Report($"камни пройдены: каркас {frame:0.00}→{Car.State.frame:0.00}, масло {oil:0.00}→{Car.State.oil:0.00}");

            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            var prize = Named("Генератор");
            Stand(prize.transform.position + new Vector3(-0.3f, 0f, -2.8f), prize.transform.position);
            yield return new WaitForSeconds(1f);
            yield return Capture("12_warehouse");
            yield return Take(prize);
            yield return Stow(prize);
            Report($"генератор в багажнике={prize.Slot.place == ItemPlace.Trunk}");
            yield return Enter();
            yield return Capture("13_loaded");

            yield return Autopilot.Drive(line, exitMark, 11f);
            Report("короткая дорога пройдена");
            yield return Capture("14_after_ford");
            yield return Autopilot.Drive(line, RouteMath.Length(line) - 12f);
            Report("подъезд к СТО");
            // Въехать в зал.
            while (Front.Phase == RunPhase.Running && Car.transform.position.z < -22f)
            {
                Crew.SendDriveInput(new VehicleInput { pedal = Car.Car.ForwardSpeed < 4f ? 0.6f : 0f });
                yield return null;
            }
            yield return Autopilot.Stop();
            yield return new WaitForSeconds(2f);
            Report("в зале");
            yield return Capture("15_filtering");
            yield return new WaitForSeconds(Station.Config.filtrationTime);
            Report($"разбор: {(Station.Report != null ? Station.Report.notes.Replace('\n', ';') : "нет")}");
            yield return Capture("16_report");

            // Все внешние детали на одной машине — для снимка.
            var panel = GameObject.Find("ReportPanel");
            if (panel != null) panel.SetActive(false);
            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            Money.Earn(900);
            yield return Fit("Бампер-таран", null);
            yield return Fit("Двигатель форсированный", null);
            yield return Fit("Колёса грязевые", null);
            yield return Fit("Радиатор усиленный", null);
            Stand(Car.transform.TransformPoint(-3.2f, 0f, 5f), Car.transform.TransformPoint(0f, 0f, 0.8f));
            yield return new WaitForSeconds(1f);
            yield return Capture("17_all_parts");
            Application.Quit();
        }

        // Путь до развилки по основной трассе, затем объезд и снова трасса.
        static Vector3[] ShortWay(out float fork, out float exit)
        {
            var route = Front.Route;
            var branch = Front.Branch;
            float from = RouteMath.Progress(route, branch[0], 0f, float.MaxValue);
            float to = RouteMath.Progress(route, branch[^1], 0f, float.MaxValue);
            var line = new List<Vector3>();
            float passed = 0f;
            for (int i = 0; i < route.Length; i++)
            {
                if (i > 0) passed += Vector3.Distance(route[i - 1], route[i]);
                if (passed < from - 1f) line.Add(route[i]);
            }
            fork = RouteMath.Length(line.ToArray());
            line.AddRange(branch);
            exit = RouteMath.Length(line.ToArray()) + 5f;
            passed = 0f;
            for (int i = 0; i < route.Length; i++)
            {
                if (i > 0) passed += Vector3.Distance(route[i - 1], route[i]);
                if (passed > to + 1f) line.Add(route[i]);
            }
            return line.ToArray();
        }

        IEnumerator Fit(string title, string shot)
        {
            var part = Named(title);
            if (part == null)
            {
                Debug.LogError($"[Прогон СТО] нет детали «{title}»");
                yield break;
            }
            yield return Take(part);
            Stand(Car.transform.TransformPoint(-2.4f, 0f, 1.2f), Car.transform.TransformPoint(0f, 0.3f, 1.2f));
            yield return new WaitForSeconds(0.8f);
            if (shot != null) yield return Capture(shot);
            int before = Money.Coins;
            yield return Use(FindAnyObjectByType<PartFitter>(), part);
            var installed = Car.Installed(part.IsSpawned ? part.Definition.part.slot : part.Definition.part.slot);
            Report($"установка «{title}»: стоит «{(installed != null ? installed.title : "-")}», списано {before - Money.Coins}");
        }

        static IEnumerator Use(Fixture fixture, WorldItem item)
        {
            Work.BeginUse(fixture.Id, item != null ? item.NetworkObjectId : PlayerWork.NoItem);
            yield return new WaitForSeconds(0.3f);
            float limit = Time.time + 12f;
            if (Work.Current != WorkKind.Use) Debug.LogError($"[Прогон СТО] хост не начал работу у {fixture.name}");
            while (Work.Current == WorkKind.Use && Time.time < limit) yield return null;
            yield return new WaitForSeconds(0.7f);
        }

        static IEnumerator Take(WorldItem item)
        {
            Vector3 at = item.transform.position;
            if (Vector3.Distance(Me.transform.position, at) > 3f)
                Stand(at + (at.x < 0f ? Vector3.right : Vector3.left) * 1.8f, at);
            yield return new WaitForSeconds(0.8f);
            Commands.Take(item);
            yield return new WaitForSeconds(0.5f);
            if (item.Slot.place == ItemPlace.World) Debug.LogError($"[Прогон СТО] не взял {item.Definition.title}");
        }

        static IEnumerator Stow(WorldItem item)
        {
            Stand(Car.transform.TransformPoint(0f, 0f, -3.2f), Car.transform.TransformPoint(0f, 0.3f, -1.8f));
            yield return new WaitForSeconds(0.8f);
            if (!CargoHold.Current.IsOpen) Commands.ToggleTrunk();
            yield return new WaitForSeconds(0.5f);
            Commands.Stow(item);
            yield return new WaitForSeconds(0.5f);
            Commands.ToggleTrunk();
            yield return new WaitForSeconds(0.5f);
            if (item.Slot.place != ItemPlace.Trunk) Debug.LogError($"[Прогон СТО] не уложил {item.Definition.title}");
        }

        static IEnumerator Enter()
        {
            Stand(Car.transform.TransformPoint(-2.3f, 0f, 0f), Car.transform.position);
            yield return new WaitForSeconds(0.8f);
            Commands.Enter(Seat.Driver);
            yield return new WaitForSeconds(1f);
            if (Crew.LocalSeat != Seat.Driver) Debug.LogError("[Прогон СТО] не сел за руль");
        }

        static WorldItem Offered(ItemUse use)
        {
            foreach (var item in WorldItem.All)
                if (item.IsSpawned && item.Unpaid && item.Definition.use == use)
                    return item;
            return null;
        }

        static WorldItem Named(string title)
        {
            foreach (var item in WorldItem.All)
                if (item.IsSpawned && item.Definition.title == title)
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

        static void Report(string stage)
        {
            var s = Car.State;
            Debug.Log($"[Прогон СТО] «{stage}» этап={Station.Stage} буря={Front.Phase} отрыв={Front.CarGap:0} монеты={Money.Coins} " +
                      $"топливо={s.fuel:0.0} каркас={s.frame:0.00} позиция={Car.transform.position} масса={Car.GetComponent<Rigidbody>().mass:0}");
        }

        IEnumerator Capture(string name)
        {
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
