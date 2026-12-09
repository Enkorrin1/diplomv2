using System.Collections.Generic;
using UnityEngine;

namespace Game.Journey
{
    public enum Alarm { Far, Heard, Close, Near, Inside }

    /// <summary>Docked — машина на СТО, бури для неё нет.</summary>
    public enum RunPhase : byte { Waiting, Running, Arrived, Died, Wrecked, Docked }

    /// <summary>Чистые расчёты бури, покрытые EditMode-тестами. Отрыв — метры вдоль трассы.</summary>
    public static class StormRules
    {
        public static Alarm Stage(float gap, StormConfig c) =>
            gap <= 0f ? Alarm.Inside :
            gap <= c.nearAt ? Alarm.Near :
            gap <= c.closeAt ? Alarm.Close :
            gap <= c.hearAt ? Alarm.Heard : Alarm.Far;

        /// <summary>Сила бури в точке: 0 перед фронтом, 1 в глубине.</summary>
        public static float Strength(float gap, StormConfig c) =>
            gap > 0f ? 0f : Mathf.Lerp(c.edgeStrength, 1f, -gap / c.fullDepth);

        public static float HealthLoss(bool inCar, float strength, StormConfig c) =>
            strength * (inCar ? c.healthInCar : c.healthOnFoot);

        /// <summary>Поражение: дальше только повторить выезд.</summary>
        public static bool IsOver(RunPhase phase) => phase is RunPhase.Died or RunPhase.Wrecked;

        /// <summary>Под крышей СТО буря остаётся снаружи.</summary>
        public static bool IsSheltered(RunPhase phase) => phase is RunPhase.Docked or RunPhase.Arrived;
    }

    /// <summary>Трасса как ломаная: где на ней точка и что на ней на заданной отметке.</summary>
    public static class RouteMath
    {
        public static float Length(IReadOnlyList<Vector3> route)
        {
            float total = 0f;
            for (int i = 1; i < route.Count; i++) total += Vector3.Distance(route[i - 1], route[i]);
            return total;
        }

        /// <summary>Точка на отметке; за концами трасса продолжается по прямой.</summary>
        public static Vector3 PointAt(IReadOnlyList<Vector3> route, float distance, out Vector3 direction)
        {
            float passed = 0f;
            for (int i = 1; ; i++)
            {
                float segment = Vector3.Distance(route[i - 1], route[i]);
                if (i == route.Count - 1 || distance <= passed + segment)
                {
                    direction = (route[i] - route[i - 1]).normalized;
                    return route[i - 1] + direction * (distance - passed);
                }
                passed += segment;
            }
        }

        /// <summary>
        /// То же для трассы с объездом: отметки объезда растянуты на участок основной дороги
        /// от развилки до слияния, поэтому короткая дорога даёт отрыв от бури.
        /// </summary>
        public static float Progress(IReadOnlyList<Vector3> route, IReadOnlyList<Vector3> branch, float from, float to,
            Vector3 position, float previous, float window)
        {
            float main = Progress(route, position, previous, window);
            if (branch == null || branch.Count < 2 || previous < from - window || previous > to + window) return main;

            float length = Length(branch);
            float along = Mathf.Clamp(Progress(branch, position, 0f, float.MaxValue), 0f, length);
            if (Away(branch, along, position) >= Away(route, main, position)) return main;
            return Mathf.Clamp(Mathf.Lerp(from, to, along / length), previous - window, previous + window);
        }

        // Насколько позиция далека от точки трассы на этой отметке.
        static float Away(IReadOnlyList<Vector3> route, float mark, Vector3 position)
        {
            Vector3 off = position - PointAt(route, mark, out _);
            off.y = 0f;
            return off.sqrMagnitude;
        }

        /// <summary>
        /// Отметка ближайшей к позиции точки трассы. Ищет только в окне вокруг прежней отметки:
        /// срезав петлю по грунту, вперёд не перескочить.
        /// </summary>
        public static float Progress(IReadOnlyList<Vector3> route, Vector3 position, float previous, float window)
        {
            float best = previous;
            float bestDistance = float.MaxValue;
            float passed = 0f;
            position.y = 0f;

            for (int i = 1; i < route.Count; i++)
            {
                Vector3 from = route[i - 1], step = route[i] - from;
                from.y = step.y = 0f;
                float segment = step.magnitude;
                if (segment > 0.001f && passed + segment >= previous - window && passed <= previous + window)
                {
                    float t = Vector3.Dot(position - from, step) / (segment * segment);
                    // До начала трассы отметка уходит в минус.
                    t = i == 1 ? Mathf.Min(t, 1f) : Mathf.Clamp01(t);
                    float distance = (position - (from + step * t)).sqrMagnitude;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = passed + segment * t;
                    }
                }
                passed += segment;
            }
            return Mathf.Clamp(best, previous - window, previous + window);
        }
    }
}
