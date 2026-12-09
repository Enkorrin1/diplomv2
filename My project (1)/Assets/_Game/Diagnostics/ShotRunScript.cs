using System;
using System.Collections;
using System.IO;
using Game.Items;
using Game.Net;
using Game.Player;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// Снимки пешего режима в оконной сборке: -host -autoshots папка. Игрок встаёт перед
    /// целью, смотрит на неё, а в лог пишется подсказка, которую увидел бы человек.
    /// </summary>
    public class ShotRunScript : MonoBehaviour
    {
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-autoshots");
            if (index < 0 || index + 1 >= args.Length) return;
            Application.targetFrameRate = 60;
            new GameObject(nameof(ShotRunScript)).AddComponent<ShotRunScript>().folder = args[index + 1];
        }

        static PlayerAvatar Me => PlayerAvatar.Local;
        static PlayerCommands Commands => Me.GetComponent<PlayerCommands>();
        static Transform Car => CarCrew.Current.transform;

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            while (CarCrew.Current == null || Me == null || CarCrew.Current.LocalSeat == Seat.None) yield return null;
            yield return new WaitForSeconds(2f);

            CarCrew.Current.RequestExit();
            yield return new WaitForSeconds(1f);

            var canister = Item(1);
            Vector3 canisterAt = canister.transform.position + Vector3.up * 0.2f;
            yield return Shot("1_item", canisterAt + new Vector3(1.5f, 0f, 0f), canisterAt);
            Commands.Take(canister);
            yield return Shot("2_hands", Car.TransformPoint(-2.4f, 0f, -2.6f), Car.position);

            Vector3 behind = Car.TransformPoint(0.2f, 0f, -3.2f);
            Vector3 trunk = Car.TransformPoint(0f, 0.2f, -1.75f);
            yield return Shot("3_closed", behind, trunk);
            Commands.ToggleTrunk();
            yield return Shot("4_stow", behind, trunk);
            Commands.Stow(canister);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("5_stowed", behind, canister.transform.position + Vector3.up * 0.3f);

            yield return Shot("6_door", Car.TransformPoint(-2.2f, 0f, -0.1f), Car.TransformPoint(-0.95f, 0.45f, -0.05f));
            Commands.Enter(Seat.Driver);
            yield return new WaitForSeconds(1.5f);
            yield return Capture("7_seat");
            Application.Quit();
        }

        static WorldItem Item(int kind)
        {
            foreach (var item in WorldItem.All)
                if (item.Definition.kind == kind)
                    return item;
            return null;
        }

        IEnumerator Shot(string name, Vector3 feet, Vector3 target)
        {
            feet.y = 0.1f;
            Vector3 aim = target - (feet + Vector3.up * 1.65f);
            float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
            Me.Place(feet, yaw, pitch);
            yield return new WaitForSeconds(1.5f);
            yield return Capture(name);
        }

        IEnumerator Capture(string name)
        {
            // Меню сессии закрывает обзор; в прогоне оно не нужно.
            var menu = GameObject.Find("MenuPanel");
            if (menu != null) menu.SetActive(false);
            yield return null;
            Debug.Log($"[Снимок] {name} место={CarCrew.Current.LocalSeat} подсказка=«{Me.GetComponent<FootInteractor>().Prompt}»");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
