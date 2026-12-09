using System.Collections.Generic;
using System.Text;
using Game.Items;
using Game.Vehicle;
using UnityEngine;

namespace Game.Station
{
    /// <summary>Записывает поездку на хосте: путь, стоянки, проколы, фронт и взятое с собой.</summary>
    public class TripLog
    {
        const int MaxMarks = 9;

        struct Mark
        {
            public MarkKind kind;
            public Vector2 at;
            public string text;
            public int cache;
        }

        struct Packed
        {
            public ItemUse use;
            public string title;
            public float amount;
        }

        readonly StationConfig config;
        readonly List<Vector2> path = new();
        readonly List<Mark> marks = new();
        readonly Dictionary<string, Packed> packed = new();
        readonly HashSet<int> passedCaches = new();

        float standing;
        Vector2 standingAt;
        Vector4 tyres;
        float closest = float.MaxValue;
        Vector2 closestAt;
        bool ranDry, boiled;

        public TripLog(StationConfig config) => this.config = config;

        static Vector2 Flat(Vector3 v) => new(v.x, v.z);

        public void Start(Vector3 at, in CarState state)
        {
            path.Clear();
            marks.Clear();
            packed.Clear();
            passedCaches.Clear();
            path.Add(Flat(at));
            tyres = state.tyres;
            standing = 0f;
            closest = float.MaxValue;
            ranDry = boiled = false;

            foreach (var item in WorldItem.All)
            {
                if (!item.IsSpawned || item.Slot.place == ItemPlace.World) continue;
                var use = item.Definition.use;
                if (use is ItemUse.None or ItemUse.Wrench or ItemUse.Part) continue;
                packed[item.PersistentId] = new Packed { use = use, title = item.Definition.title, amount = item.Amount };
            }
        }

        public void Tick(Vector3 position, bool stopped, in CarState state, CarSystemsConfig car, float gap, float dt)
        {
            Vector2 at = Flat(position);
            if ((at - path[^1]).sqrMagnitude > config.pathStep * config.pathStep) path.Add(at);

            if (stopped)
            {
                if (standing == 0f) standingAt = at;
                standing += dt;
            }
            else
            {
                CloseStop();
            }

            for (int i = 0; i < CarState.WheelCount; i++)
                if (state.tyres[i] <= 0f && tyres[i] > 0f && !state.IsMissing(i))
                    Add(MarkKind.Puncture, at, "Прокол колеса");
            tyres = state.tyres;

            if (gap < closest)
            {
                closest = gap;
                closestAt = at;
            }
            ranDry |= state.fuel <= 0f;
            boiled |= state.temperature > car.hotTemperature;
        }

        void CloseStop()
        {
            if (standing >= config.longStop) Add(MarkKind.Stop, standingAt, $"Стояли {standing:0} с");
            standing = 0f;
        }

        public void PassCache(int cache, Vector3 at)
        {
            if (passedCaches.Add(cache)) Add(MarkKind.Cache, Flat(at), "Проехали мимо тайника", cache);
        }

        void Add(MarkKind kind, Vector2 at, string text, int cache = 0)
        {
            if (marks.Count < MaxMarks) marks.Add(new Mark { kind = kind, at = at, text = text, cache = cache });
        }

        public Debrief Finish(WorldItem prize, bool prizeTaken, System.Func<int, bool> cacheTaken)
        {
            CloseStop();
            // Забранный тайник не считается пропущенным.
            marks.RemoveAll(m => m.kind == MarkKind.Cache && cacheTaken(m.cache));

            if (closest < float.MaxValue)
                marks.Add(new Mark
                {
                    kind = MarkKind.Front,
                    at = closestAt,
                    text = closest > 0f ? $"Ближе всего фронт: {closest:0} м" : "Побывали внутри бури"
                });
            if (prizeTaken && prize != null)
                marks.Add(new Mark { kind = MarkKind.Prize, at = path[^1], text = $"Привезли: {prize.Definition.title}" });

            var notes = new StringBuilder();
            for (int i = 0; i < marks.Count; i++) notes.AppendLine($"{i + 1}. {marks[i].text}");
            if (prize != null && !prizeTaken) notes.AppendLine($"Ценный груз остался на дороге: {prize.Definition.title}");
            if (ranDry) notes.AppendLine("Не хватило топлива");
            if (boiled) notes.AppendLine("Двигатель перегревался");
            string unused = Unused();
            if (unused.Length > 0) notes.AppendLine($"Провезли зря: {unused}");

            var debrief = new Debrief
            {
                path = path.ToArray(),
                marks = new Vector2[marks.Count],
                kinds = new byte[marks.Count],
                notes = notes.ToString().TrimEnd()
            };
            for (int i = 0; i < marks.Count; i++)
            {
                debrief.marks[i] = marks[i].at;
                debrief.kinds[i] = (byte)marks[i].kind;
            }
            return debrief;
        }

        // Что взяли с собой и привезли нетронутым.
        string Unused()
        {
            var names = new List<string>();
            foreach (var item in WorldItem.All)
            {
                if (!item.IsSpawned || !packed.TryGetValue(item.PersistentId, out var before)) continue;
                if (item.Amount >= before.amount - 0.01f && !names.Contains(before.title)) names.Add(before.title);
            }
            return string.Join(", ", names);
        }
    }
}
