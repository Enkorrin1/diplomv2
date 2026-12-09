using System;
using System.Collections;
using System.IO;
using Game.Items;
using Game.Journey;
using Game.Net;
using Game.Player;
using Game.Vehicle;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// Прогон бури в оконной сборке: -host -autostorm папка. Выезд, ступени тревоги, буря
    /// изнутри, аптечка, доезд до укрытия, повтор, поражение и выход в меню.
    /// </summary>
    public class StormRunScript : MonoBehaviour
    {
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-autostorm");
            if (index < 0 || index + 1 >= args.Length) return;
            Application.targetFrameRate = 60;
            var run = new GameObject(nameof(StormRunScript)).AddComponent<StormRunScript>();
            run.folder = args[index + 1];
            DontDestroyOnLoad(run.gameObject);
        }

        static PlayerAvatar Me => PlayerAvatar.Local;
        static PlayerHealth Health => Me.GetComponent<PlayerHealth>();
        static CarSystems Car => CarSystems.Current;
        static CarCrew Crew => CarCrew.Current;
        static Storm Front => Storm.Current;

        static bool Ready => Crew != null && Car != null && Me != null && Front != null && Crew.LocalSeat == Seat.Driver;

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            yield return Prepare();
            var view = FindAnyObjectByType<VehicleCamera>();
            view.SetCockpit(true);
            yield return new WaitForSeconds(1f);
            Report("до выезда");
            yield return Capture("1_cockpit_waiting");

            // Взять аптечку, пока буря не тронулась.
            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            var kit = Find(ItemUse.MedKit);
            Stand(kit.transform.position + Vector3.right * 1.2f, kit.transform.position);
            yield return new WaitForSeconds(0.7f);
            Me.GetComponent<PlayerCommands>().Take(kit);
            yield return new WaitForSeconds(0.5f);
            Stand(Car.transform.TransformPoint(-2.3f, 0f, 0f), Car.transform.position);
            yield return new WaitForSeconds(0.7f);
            Me.GetComponent<PlayerCommands>().Enter(Seat.Driver);
            yield return new WaitForSeconds(1f);

            while (!Car.State.engineOn)
            {
                Ignition.Ensure();
                yield return null;
            }
            yield return DriveTo(60f);
            Front.Held = true;
            Report("выезд начался");

            view.SetCockpit(false);
            Front.SetGap(650f);
            yield return new WaitForSeconds(1.5f);
            Report("650 м");
            yield return Capture("2_chase_650");

            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            Front.SetGap(350f);
            LookBack();
            yield return new WaitForSeconds(3f);
            Report("350 м");
            yield return Capture("3_wall_350");
            Front.SetGap(130f);
            yield return new WaitForSeconds(3f);
            Report("130 м");
            yield return Capture("4_wall_130");

            Stand(Car.transform.TransformPoint(-2.3f, 0f, 0f), Car.transform.position);
            yield return new WaitForSeconds(0.7f);
            Me.GetComponent<PlayerCommands>().Enter(Seat.Driver);
            yield return new WaitForSeconds(1f);
            view.SetCockpit(true);
            yield return new WaitForSeconds(1f);
            yield return Capture("5_mirror_130");

            Front.SetGap(-100f);
            yield return new WaitForSeconds(4f);
            Report("внутри, в салоне");
            yield return Capture("6_inside_cabin");
            Crew.RequestExit();
            yield return new WaitForSeconds(6f);
            Report("внутри, пешком");
            yield return Capture("7_inside_foot");

            // Выйти из бури и перевязаться.
            Front.SetGap(500f);
            var work = Me.GetComponent<PlayerWork>();
            work.BeginHeal(Find(ItemUse.MedKit).NetworkObjectId);
            yield return new WaitForSeconds(Health.MedKitTime + 1f);
            Report("после аптечки");

            Stand(Car.transform.TransformPoint(-2.3f, 0f, 0f), Car.transform.position);
            yield return new WaitForSeconds(0.7f);
            Me.GetComponent<PlayerCommands>().Enter(Seat.Driver);
            yield return new WaitForSeconds(1f);
            view.SetCockpit(false);
            Front.SetGap(600f);
            Front.Held = false;
            yield return DriveTo(float.MaxValue);
            yield return new WaitForSeconds(1.5f);
            Report("конец трассы");
            yield return Capture("8_arrived");

            Front.Restart();
            yield return new WaitForSeconds(3f);
            yield return Prepare();
            Report("после повтора");
            yield return Capture("9_restarted");

            yield return DriveTo(40f);
            Front.Held = true;
            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            Front.SetGap(-200f);
            while (!Front.IsOver) yield return null;
            yield return new WaitForSeconds(1f);
            Report("поражение");
            yield return Capture("10_defeat");

            GameSession.Current.ReturnToMenu();
            yield return new WaitForSeconds(3f);
            Debug.Log($"[Прогон бури] меню: сессия идёт={GameSession.Current.IsRunning}");
            yield return Capture("11_menu");
            Application.Quit();
        }

        static IEnumerator Prepare()
        {
            while (!Ready) yield return null;
            var input = FindAnyObjectByType<DriverInput>();
            if (input != null) input.enabled = false;
            yield return new WaitForSeconds(1.5f);
            // Открыть ворота СТО.
            Game.Station.Expedition.Current.Depart();
            yield return new WaitForSeconds(2.5f);
        }

        // Простой водитель: держит середину дороги и объезжает обломки и блоки.
        static IEnumerator DriveTo(float travelled)
        {
            while (!Car.State.engineOn)
            {
                Ignition.Ensure();
                yield return null;
            }
            float start = RouteMath.Progress(Front.Route, Car.transform.position, 0f, float.MaxValue);
            float mark = start;
            float length = RouteMath.Length(Front.Route);
            float limit = Time.time + 150f;
            float nextReport = Time.time + 10f;

            while (mark - start < travelled && mark < length - 3f && !Front.IsOver && Time.time < limit)
            {
                mark = RouteMath.Progress(Front.Route, Car.transform.position, mark, 40f);
                Vector3 target = RouteMath.PointAt(Front.Route, mark + 12f, out Vector3 direction);
                float z = Car.transform.position.z;
                if (mark < 260f)
                {
                    float shift = z > 125f && z < 178f ? 2.2f : z >= 178f && z < 205f ? -2.4f : 0f;
                    target += Vector3.right * shift;
                }

                Vector3 local = Car.transform.InverseTransformPoint(target);
                float steer = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.5f, -1f, 1f);
                float wanted = Mathf.Abs(steer) > 0.35f ? 9f : 15f;
                Crew.SendDriveInput(new VehicleInput { steer = steer, pedal = Car.Car.ForwardSpeed < wanted ? 0.8f : 0f });

                if (Time.time > nextReport)
                {
                    nextReport += 10f;
                    Report($"еду, отметка {mark:0} из {length:0}");
                }
                yield return null;
            }

            while (Mathf.Abs(Car.Car.ForwardSpeed) > 0.4f)
            {
                Crew.SendDriveInput(new VehicleInput { pedal = Car.Car.ForwardSpeed > 0f ? -1f : 1f });
                yield return null;
            }
            Crew.SendDriveInput(VehicleInput.Parked);
            yield return new WaitForSeconds(1f);
        }

        static void LookBack()
        {
            Vector3 feet = Car.transform.TransformPoint(3f, 0f, 3f);
            Stand(feet, feet - Car.transform.forward * 30f + Vector3.up * 8f);
        }

        static WorldItem Find(ItemUse use)
        {
            foreach (var item in WorldItem.All)
                if (item.Definition.use == use)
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
            var radio = FindAnyObjectByType<Radio>();
            Debug.Log($"[Прогон бури] «{stage}» фаза={Front.Phase} отрыв={Front.CarGap:0} здоровье={Health.Value:0} " +
                      $"каркас={s.frame:0.00} фары={s.lamps:0.00} шины={s.tyres} позиция={Car.transform.position} " +
                      $"рация=«{radio.Line}»");
        }

        IEnumerator Capture(string name)
        {
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
