using System;
using System.Collections;
using System.IO;
using Game.Items;
using Game.Net;
using Game.Player;
using Game.Vehicle;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// Прогон поломок и ремонта в оконной сборке: -host -autorepair папка. Завести, наехать
    /// на обломки, сменить колесо, разбить передок, залатать радиатор, долить воду и топливо.
    /// </summary>
    public class RepairRunScript : MonoBehaviour
    {
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-autorepair");
            if (index < 0 || index + 1 >= args.Length) return;
            Application.targetFrameRate = 60;
            new GameObject(nameof(RepairRunScript)).AddComponent<RepairRunScript>().folder = args[index + 1];
        }

        static PlayerAvatar Me => PlayerAvatar.Local;
        static PlayerCommands Commands => Me.GetComponent<PlayerCommands>();
        static PlayerWork Work => Me.GetComponent<PlayerWork>();
        static CarSystems Car => CarSystems.Current;
        static CarCrew Crew => CarCrew.Current;

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            var input = FindAnyObjectByType<DriverInput>();
            if (input != null) input.enabled = false;
            while (Crew == null || Car == null || Me == null || Crew.LocalSeat != Seat.Driver) yield return null;
            yield return new WaitForSeconds(2f);
            yield return Capture("1_engine_off");

            while (!Car.State.engineOn)
            {
                Ignition.Ensure();
                yield return null;
            }
            Report("мотор заведён");

            // Правые колёса идут по обломкам на отметке 140 м.
            while (Car.transform.position.z < 147f)
            {
                Drive(Car.Car.ForwardSpeed < 14f ? 0.7f : 0f);
                yield return null;
            }
            yield return Stop();
            Report("после обломков");
            yield return Capture("2_flat");

            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            yield return Fetch(7);

            int wheel = Car.State.IsFlat(1) ? 1 : 3;
            yield return Look(CarZoneKind.Wheel, wheel, new Vector3(2.3f, 0f, WheelZ(wheel)));
            yield return Capture("3_wheel_prompt");
            yield return Do(CarZoneKind.Wheel, wheel, null);
            Report("колесо снято");
            yield return Capture("4_wheel_removed");

            yield return Fetch(2, spare: true);
            var spare = Held(2);
            yield return Look(CarZoneKind.Wheel, wheel, new Vector3(2.3f, 0f, WheelZ(wheel)));
            yield return Do(CarZoneKind.Wheel, wheel, spare);
            Report("запаска стоит");

            // Разгон назад и удар передком о бетонный блок.
            yield return Look(CarZoneKind.DriverDoor, 0, new Vector3(-2.3f, 0f, 0f));
            Commands.Enter(Seat.Driver);
            yield return new WaitForSeconds(1f);
            yield return Hold(-1f, 6f);
            yield return Stop();
            yield return Hold(1f, 6f);
            // Отъехать от блока, чтобы перед капотом можно было встать.
            yield return Hold(-1f, 3f);
            yield return Stop();
            Report("после удара");
            yield return new WaitForSeconds(3f);
            yield return Capture("5_damage");

            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            yield return Look(CarZoneKind.Hood, 0, new Vector3(0f, 0f, 3.4f));
            Work.ToggleHood();
            yield return new WaitForSeconds(1f);
            yield return Look(CarZoneKind.Engine, 0, new Vector3(-0.2f, 0f, 3.1f));
            yield return Capture("6_engine_bay");

            yield return Fetch(3);
            var kit = Held(3);
            yield return Look(CarZoneKind.Radiator, 0, new Vector3(0f, 0f, 3.1f));
            yield return Do(CarZoneKind.Radiator, 0, kit);
            Report("радиатор залатан");

            yield return Fetch(5);
            var water = Held(5);
            yield return Look(CarZoneKind.CoolantCap, 0, new Vector3(0.5f, 0f, 3.0f));
            yield return Capture("7_water_prompt");
            yield return Do(CarZoneKind.CoolantCap, 0, water);
            Report($"вода долита, в бутыли {water.Amount:0.0} л");
            Commands.Release(water, Me.Head.position, Me.Head.forward, false);

            yield return Fetch(1);
            var canister = Held(1);
            yield return Look(CarZoneKind.FuelCap, 0, new Vector3(-2.2f, 0f, -1.88f));
            yield return Capture("8_fuel_prompt");
            yield return Do(CarZoneKind.FuelCap, 0, canister);
            Report($"топливо долито, в канистре {canister.Amount:0.0} л");
            Commands.Release(canister, Me.Head.position, Me.Head.forward, false);

            // Мотор заглушить из-за руля, затем вынуть и вернуть аккумулятор.
            yield return Look(CarZoneKind.DriverDoor, 0, new Vector3(-2.3f, 0f, 0f));
            Commands.Enter(Seat.Driver);
            yield return new WaitForSeconds(1f);
            Crew.RequestIgnition();
            yield return new WaitForSeconds(0.5f);
            Crew.RequestExit();
            yield return new WaitForSeconds(1f);
            yield return Look(CarZoneKind.Battery, 0, new Vector3(-1.2f, 0f, 2.9f));
            yield return Do(CarZoneKind.Battery, 0, null);
            Report($"аккумулятор снят={Car.State.batteryRemoved}");
            yield return Capture("9_battery_out");
            yield return Fetch(8);
            var battery = Held(8);
            yield return Look(CarZoneKind.Battery, 0, new Vector3(-1.2f, 0f, 2.9f));
            yield return Do(CarZoneKind.Battery, 0, battery);
            Report($"аккумулятор стоит={!Car.State.batteryRemoved} заряд={Car.State.battery:0.00}");

            // Переворот: опрокидывает сам прогон, поднимает игрок обычной командой.
            var body = Car.GetComponent<Rigidbody>();
            body.position += Vector3.up * 1.5f;
            body.rotation = Quaternion.Euler(0f, body.rotation.eulerAngles.y, 175f);
            yield return new WaitForSeconds(3f);
            Stand(Car.transform.position + Vector3.right * 2.6f, Car.transform.position);
            yield return new WaitForSeconds(1f);
            Debug.Log($"[Ремонтный прогон] перевёрнута={Car.IsFlipped} подсказка «{Me.GetComponent<FootInteractor>().Prompt}»");
            yield return Capture("10_flipped");
            Work.BeginFlip();
            yield return new WaitForSeconds(Car.Config.flipTime + 2f);
            Report($"после подъёма перевёрнута={Car.IsFlipped}");

            // Дальний свет из-за руля.
            yield return Look(CarZoneKind.DriverDoor, 0, new Vector3(-2.3f, 0f, 0f));
            Commands.Enter(Seat.Driver);
            yield return new WaitForSeconds(1f);
            Crew.RequestLights(Lights.High);
            yield return new WaitForSeconds(1f);
            Report($"свет={Car.State.lights}");
            yield return Capture("11_lights");
            Application.Quit();
        }

        static float WheelZ(int wheel) => Car.Car.WheelAnchor(wheel).localPosition.z;

        static void Drive(float pedal) => Crew.SendDriveInput(new VehicleInput { pedal = pedal });

        static IEnumerator Hold(float pedal, float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;)
            {
                Ignition.Ensure();
                Drive(pedal);
                yield return null;
            }
        }

        static IEnumerator Stop()
        {
            while (Mathf.Abs(Car.Car.ForwardSpeed) > 0.3f)
            {
                Drive(Car.Car.ForwardSpeed > 0f ? -1f : 1f);
                yield return null;
            }
            Crew.SendDriveInput(VehicleInput.Parked);
            yield return new WaitForSeconds(1.5f);
        }

        static WorldItem Held(int kind)
        {
            foreach (var item in WorldItem.All)
                if (item.Definition.kind == kind && item.Slot.IsHeldBy(Me.OwnerClientId))
                    return item;
            return null;
        }

        // Подойти к лежащей вещи и взять её. spare — целое колесо, а не только что снятое.
        static IEnumerator Fetch(int kind, bool spare = false)
        {
            foreach (var item in WorldItem.All)
            {
                if (item.Definition.kind != kind || item.Slot.place != ItemPlace.World) continue;
                if (spare && item.Amount <= 0f) continue;
                Stand(item.transform.position + Vector3.right * 1.2f, item.transform.position);
                yield return new WaitForSeconds(0.7f);
                Commands.Take(item);
                yield return new WaitForSeconds(0.5f);
                yield break;
            }
            Debug.LogError($"[Ремонтный прогон] нет вещи вида {kind}");
        }

        static void Stand(Vector3 feet, Vector3 target)
        {
            feet.y = 0.12f;
            Vector3 aim = target - (feet + Vector3.up * 1.65f);
            Me.Place(feet, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg);
        }

        static IEnumerator Look(CarZoneKind kind, int wheel, Vector3 localStand)
        {
            foreach (var zone in Car.GetComponentsInChildren<CarZone>())
            {
                if (zone.kind != kind || zone.index != wheel) continue;
                Stand(Car.transform.TransformPoint(localStand), zone.transform.position);
                break;
            }
            yield return new WaitForSeconds(1f);
            Debug.Log($"[Ремонтный прогон] смотрю на {kind} {wheel}: «{Me.GetComponent<FootInteractor>().Prompt}»");
        }

        static IEnumerator Do(CarZoneKind kind, int wheel, WorldItem item)
        {
            Work.Begin(kind, wheel, item != null ? item.NetworkObjectId : PlayerWork.NoItem);
            yield return new WaitForSeconds(0.3f);
            // Короткий долив успевает закончиться и до этой проверки.
            if (Work.Current == WorkKind.None) Debug.Log($"[Ремонтный прогон] работа с {kind} не идёт");
            float limit = Time.time + 20f;
            while (Work.Current != WorkKind.None && Time.time < limit) yield return null;
            yield return new WaitForSeconds(0.5f);
        }

        static void Report(string stage)
        {
            var s = Car.State;
            Debug.Log($"[Ремонтный прогон] «{stage}» топливо={s.fuel:0.0} вода={s.coolant:0.0} t={s.temperature:0} " +
                      $"каркас={s.frame:0.00} радиатор={s.radiator:0.00} шины={s.tyres} снято={s.missingWheels} " +
                      $"z={Car.transform.position.z:0.0} вещей={WorldItem.All.Count}");
        }

        IEnumerator Capture(string name)
        {
            var menu = GameObject.Find("MenuPanel");
            if (menu != null) menu.SetActive(false);
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
