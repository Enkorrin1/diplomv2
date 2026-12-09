using Game.Net;
using Game.Vehicle;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>Заводит мотор в прогонах. Зажигание — переключатель, поэтому не чаще раза в секунду.</summary>
    static class Ignition
    {
        static float next;

        public static void Ensure()
        {
            var car = CarSystems.Current;
            if (car == null || CarCrew.Current.LocalSeat != Seat.Driver || car.State.engineOn || Time.time < next) return;
            next = Time.time + 1f;
            CarCrew.Current.RequestIgnition();
        }
    }
}
