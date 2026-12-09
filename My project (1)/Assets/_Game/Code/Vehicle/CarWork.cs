using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Для чего годится вещь при обслуживании машины.</summary>
    public enum ItemUse { None, Fuel, Coolant, Oil, RepairKit, Wrench, Wheel, Battery, MedKit, Part }

    public enum WorkKind : byte
    {
        None, RemoveWheel, InstallWheel, RemoveBattery, InstallBattery,
        PatchRadiator, RepairFrame, PourFuel, PourCoolant, PourOil, Flip, Heal, Use
    }

    public struct Work
    {
        public WorkKind kind;
        public float duration; // 0 — непрерывно, пока держат клавишу
        public string label;   // что получится, если держать E
        public string hint;    // состояние узла и чего не хватает

        public bool IsContinuous => kind == WorkKind.PourFuel || kind == WorkKind.PourCoolant || kind == WorkKind.PourOil;
    }

    /// <summary>
    /// Что можно сделать с узлом машины тем, что сейчас в руках. Одни и те же правила
    /// читают подсказка игрока и проверка на хосте.
    /// </summary>
    public static class CarWork
    {
        static readonly string[] WheelNames = { "переднее левое", "переднее правое", "заднее левое", "заднее правое" };

        public static string WheelName(int wheel) => WheelNames[wheel];

        static string Percent(float value) => $"{Mathf.CeilToInt(Mathf.Clamp01(value) * 100f)}%";

        /// <param name="active">Назначение вещи в руках или выбранной в кармане.</param>
        public static Work Find(in CarState s, CarSystemsConfig c, CarZoneKind zone, int wheel, ItemUse active, bool hasWrench)
        {
            switch (zone)
            {
                case CarZoneKind.FuelCap:
                    return Fluid(WorkKind.PourFuel, "Бак", s.fuel, c.tankCapacity, active, ItemUse.Fuel, "Залить топливо", "нужна канистра");
                case CarZoneKind.CoolantCap:
                    return Fluid(WorkKind.PourCoolant, "Вода", s.coolant, c.coolantCapacity, active, ItemUse.Coolant, "Долить воду", "нужна вода");
                case CarZoneKind.OilCap:
                    return Fluid(WorkKind.PourOil, "Масло", s.oil, c.oilCapacity, active, ItemUse.Oil, "Долить масло", "нужно масло");

                case CarZoneKind.Radiator:
                    return Kit(WorkKind.PatchRadiator, $"Радиатор {Percent(s.radiator)}", s.radiator, c.repairKitTime,
                        active, hasWrench, "Залатать радиатор");
                case CarZoneKind.Engine:
                    return Kit(WorkKind.RepairFrame, $"Каркас {Percent(s.frame)}", s.frame, c.repairKitTime,
                        active, hasWrench, "Подтянуть и залатать");

                case CarZoneKind.Battery:
                    if (s.batteryRemoved)
                        return active == ItemUse.Battery
                            ? Tool(WorkKind.InstallBattery, c.batteryTime, "Поставить аккумулятор", "Гнездо аккумулятора", hasWrench)
                            : Hint("Гнездо аккумулятора пустое");
                    string charge = $"Аккумулятор {Percent(s.battery)}";
                    if (s.engineOn) return Hint(charge + " · заглушите мотор");
                    return active == ItemUse.None || active == ItemUse.Wrench
                        ? Tool(WorkKind.RemoveBattery, c.batteryTime, "Снять аккумулятор", charge, hasWrench)
                        : Hint(charge);

                case CarZoneKind.Wheel:
                    string name = $"Колесо {WheelName(wheel)}";
                    if (s.IsMissing(wheel))
                        return active == ItemUse.Wheel
                            ? Tool(WorkKind.InstallWheel, c.installWheelTime, "Поставить колесо", name, hasWrench)
                            : Hint(name + ": пустая ступица, нужна запаска");
                    string condition = s.IsFlat(wheel) ? name + ": пробито" : $"{name}: {Percent(s.tyres[wheel])}";
                    return active == ItemUse.None || active == ItemUse.Wrench
                        ? Tool(WorkKind.RemoveWheel, c.removeWheelTime, "Снять колесо", condition, hasWrench)
                        : Hint(condition);

                default:
                    return default;
            }
        }

        static Work Hint(string text) => new() { hint = text };

        static Work Tool(WorkKind kind, float duration, string label, string state, bool hasWrench) =>
            hasWrench
                ? new Work { kind = kind, duration = duration, label = label, hint = state }
                : Hint(state + " · нужен гаечный ключ");

        static Work Fluid(WorkKind kind, string title, float level, float capacity, ItemUse active, ItemUse wanted,
            string label, string missing)
        {
            string state = $"{title} {level:0.0} из {capacity:0} л";
            if (level >= capacity - 0.01f) return Hint(state + " · полный");
            return active == wanted ? new Work { kind = kind, label = label, hint = state } : Hint($"{state} · {missing}");
        }

        static Work Kit(WorkKind kind, string state, float condition, float time, ItemUse active, bool hasWrench, string label)
        {
            if (condition >= 0.999f) return Hint(state + " · цел");
            return active == ItemUse.RepairKit
                ? Tool(kind, time, label, state, hasWrench)
                : Hint(state + " · нужен ремкомплект");
        }
    }
}
