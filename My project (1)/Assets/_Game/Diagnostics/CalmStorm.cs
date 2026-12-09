using System;
using Game.Journey;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>В прогонах других этапов фронт стоит, чтобы не мешать проверке.</summary>
    public class CalmStorm : MonoBehaviour
    {
        static readonly string[] Runs = { "-autorepair", "-autocargo", "-autodrive", "-autoshots" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (Array.IndexOf(Runs, arg) < 0) continue;
                new GameObject(nameof(CalmStorm)).AddComponent<CalmStorm>();
                return;
            }
        }

        void Update()
        {
            if (Storm.Current != null) Storm.Current.Held = true;
            // Ворота СТО открываются, чтобы прогонам было куда ехать.
            var station = Game.Station.Expedition.Current;
            if (station != null && station.IsSpawned && station.IsHome) station.Depart();
        }
    }
}
