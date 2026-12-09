using System;
using System.Collections;
using Game.Journey;
using Game.Net;
using Unity.Netcode;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>
    /// Повтор выезда вдвоём: -host -autorestart и -join адрес -autorestart. Оба должны
    /// перезагрузить участок и снова оказаться в одной сессии.
    /// </summary>
    public class RestartRunScript : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autorestart") < 0) return;
            var run = new GameObject(nameof(RestartRunScript)).AddComponent<RestartRunScript>();
            DontDestroyOnLoad(run.gameObject);
        }

        IEnumerator Start()
        {
            while (Storm.Current == null || !Storm.Current.IsSpawned) yield return null;
            yield return new WaitForSeconds(2f);
            var network = NetworkManager.Singleton;
            bool host = network.IsServer;
            if (host)
            {
                while (network.ConnectedClientsIds.Count < 2) yield return null;
                yield return new WaitForSeconds(3f);
            }
            Report(host, "до повтора");
            var before = Storm.Current;
            if (host) before.Restart();

            while (before != null) yield return null;
            while (Storm.Current == null || !Storm.Current.IsSpawned) yield return null;
            yield return new WaitForSeconds(7f);
            Report(host, "после повтора");
            if (!host) Application.Quit();
            else
            {
                yield return new WaitForSeconds(4f);
                Application.Quit();
            }
        }

        static void Report(bool host, string stage)
        {
            var network = NetworkManager.Singleton;
            var crew = CarCrew.Current;
            Debug.Log($"[Повтор] {(host ? "хост" : "клиент")} «{stage}» участников=" +
                      $"{(host ? network.ConnectedClientsIds.Count.ToString() : "-")} подключён={network.IsConnectedClient} " +
                      $"моё место={(crew != null ? crew.LocalSeat : Seat.None)} фаза={Storm.Current.Phase}");
        }
    }
}
