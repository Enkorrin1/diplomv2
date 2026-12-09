using System.Collections;
using Game.Journey;
using Game.Net;
using Game.Vehicle;
using UnityEngine;

namespace Game.Diagnostics
{
    /// <summary>Простой водитель для прогонов: ведёт машину по ломаной и останавливается.</summary>
    static class Autopilot
    {
        /// <param name="to">Отметка ломаной, где остановиться.</param>
        public static IEnumerator Drive(Vector3[] line, float to, float speed = 14f)
        {
            var car = CarSystems.Current;
            var crew = CarCrew.Current;
            while (!car.State.engineOn)
            {
                Ignition.Ensure();
                yield return null;
            }
            float mark = RouteMath.Progress(line, car.transform.position, 0f, float.MaxValue);
            float limit = Time.time + 150f;
            float nextReport = Time.time + 10f;

            while (mark < to && !Storm.Current.IsOver && Time.time < limit)
            {
                mark = RouteMath.Progress(line, car.transform.position, mark, 30f);
                Vector3 target = RouteMath.PointAt(line, mark + 10f, out _);
                // Обломки и блоки на прямой объезжаются.
                Vector3 at = car.transform.position;
                if (Mathf.Abs(at.x) < 12f && at.z > 115f && at.z < 215f && target.x < 8f)
                    target.x += at.z < 143f ? -2.2f : at.z < 174f ? 3f : -3f;

                Vector3 local = car.transform.InverseTransformPoint(target);
                float steer = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.5f, -1f, 1f);
                float wanted = Mathf.Abs(steer) > 0.35f ? 8f : speed;
                crew.SendDriveInput(new VehicleInput { steer = steer, pedal = car.Car.ForwardSpeed < wanted ? 0.9f : 0f });

                if (Time.time > nextReport)
                {
                    nextReport += 10f;
                    Debug.Log($"[Водитель] отметка {mark:0} из {to:0}, {car.Car.ForwardSpeed * 3.6f:0} км/ч, {car.transform.position}");
                }
                yield return null;
            }
            if (mark < to) Debug.Log($"[Водитель] не доехал: отметка {mark:0} из {to:0}, {car.transform.position}");
            yield return Stop();
        }

        public static IEnumerator Stop()
        {
            var car = CarSystems.Current;
            var crew = CarCrew.Current;
            float limit = Time.time + 12f;
            while (Mathf.Abs(car.Car.ForwardSpeed) > 0.4f && Time.time < limit)
            {
                crew.SendDriveInput(new VehicleInput { pedal = car.Car.ForwardSpeed > 0f ? -1f : 1f });
                yield return null;
            }
            crew.SendDriveInput(VehicleInput.Parked);
            yield return new WaitForSeconds(1f);
        }
    }
}
