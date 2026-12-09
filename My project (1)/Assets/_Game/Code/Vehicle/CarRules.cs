using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Чистые расчёты расхода, нагрева и повреждений, покрытые EditMode-тестами.</summary>
    public static class CarRules
    {
        public static CarState Initial(CarSystemsConfig c) => new()
        {
            fuel = c.startFuel,
            oil = c.oilCapacity,
            coolant = c.coolantCapacity,
            temperature = c.ambient,
            battery = c.startBattery,
            radiator = 1f,
            frame = 1f,
            lamps = 1f,
            tyres = Vector4.one
        };

        public static bool CanStart(in CarState s) =>
            s.fuel > 0f && s.frame > 0f && !s.batteryRemoved && s.battery > 0.05f;

        /// <summary>Поворот ключа: глушит работающий мотор или пытается завести.</summary>
        public static bool ToggleEngine(ref CarState s, CarSystemsConfig c)
        {
            if (s.engineOn)
            {
                s.engineOn = false;
                return true;
            }
            if (!CanStart(s)) return false;
            s.battery = Mathf.Max(0f, s.battery - c.startCost);
            s.engineOn = true;
            return true;
        }

        /// <param name="load">Нажатие на газ, 0..1.</param>
        /// <param name="speed">Модуль скорости, м/с.</param>
        public static void Tick(ref CarState s, CarSystemsConfig c, float load, float speed, float cargoMass, float dt) =>
            Tick(ref s, c, CarTuning.Stock, load, speed, cargoMass, dt);

        public static void Tick(ref CarState s, CarSystemsConfig c, in CarTuning t, float load, float speed, float cargoMass,
            float dt)
        {
            if (s.engineOn && (s.fuel <= 0f || s.frame <= 0f || s.batteryRemoved)) s.engineOn = false;

            float heat = 0f;
            if (s.engineOn)
            {
                float burn = c.idleFuel + c.loadFuel * load * (1f + cargoMass / c.massForDoubleFuel);
                s.fuel = Mathf.Max(0f, s.fuel - burn * t.fuel * dt);
                heat = (c.idleHeat + c.loadHeat * load) * t.heat;
                if (s.oil < c.oilLow) heat += c.oilLowHeat;
            }

            float liquid = Mathf.Clamp01(s.coolant / (c.coolantCapacity * 0.5f));
            float efficiency = Mathf.Lerp(c.dryCooling, 1f, liquid * s.radiator);
            float cooling = c.baseCooling * (1f + speed / c.airSpeed) * efficiency * t.cooling;
            s.temperature += (heat - cooling * (s.temperature - c.ambient)) * dt;
            s.temperature = Mathf.Min(s.temperature, c.criticalTemperature + 20f);

            if (s.radiator < c.radiatorLeakBelow)
                s.coolant = Mathf.Max(0f, s.coolant - (c.radiatorLeakBelow - s.radiator) * c.coolantLeak * dt);
            if (s.frame < c.oilLeakBelow)
                s.oil = Mathf.Max(0f, s.oil - (c.oilLeakBelow - s.frame) * c.oilLeak * dt);

            float drain = s.lights == Lights.High ? c.highBeamDrain : s.lights == Lights.Low ? c.lowBeamDrain : 0f;
            float gain = s.engineOn ? c.charge : 0f;
            s.battery = s.batteryRemoved ? s.battery : Mathf.Clamp01(s.battery + (gain - drain) * dt);
        }

        /// <summary>Доля тяги мотора с учётом всех неисправностей.</summary>
        public static float Power(in CarState s, CarSystemsConfig c)
        {
            if (!s.engineOn || s.fuel <= 0f || s.frame <= 0f || s.missingWheels != 0) return 0f;
            float power = Mathf.Lerp(1f, c.criticalPower,
                Mathf.InverseLerp(c.hotTemperature, c.criticalTemperature, s.temperature));
            if (s.oil < c.oilLow) power *= c.oilLowPower;
            return power;
        }

        /// <param name="front">Удар пришёлся в передок: страдают радиатор и фары.</param>
        public static void ApplyImpact(ref CarState s, CarSystemsConfig c, float speed, bool front) =>
            ApplyImpact(ref s, c, CarTuning.Stock, speed, front);

        public static void ApplyImpact(ref CarState s, CarSystemsConfig c, in CarTuning t, float speed, bool front)
        {
            if (speed <= c.impactThreshold) return;
            // Таран принимает на себя только удары передком.
            float damage = (speed - c.impactThreshold) * c.frameDamage * (front ? t.frontDamage : 1f);
            s.frame = Mathf.Max(0f, s.frame - damage);
            if (!front) return;
            s.radiator = Mathf.Max(0f, s.radiator - damage * c.radiatorDamage);
            s.lamps = Mathf.Max(0f, s.lamps - damage * c.lampDamage);
        }

        /// <summary>Камни бьют по днищу: страдают каркас и масло, защита это гасит.</summary>
        public static void Rocks(ref CarState s, CarSystemsConfig c, in CarTuning t, float amount)
        {
            float damage = amount * (1f - t.rockProtection);
            s.frame = Mathf.Max(0f, s.frame - damage);
            s.oil = Mathf.Max(0f, s.oil - damage * c.rockOilLoss);
        }

        /// <summary>Урон кузову извне. Сверх нуля копится до уничтожения.</summary>
        public static void Wear(ref CarState s, float amount)
        {
            float absorbed = Mathf.Min(s.frame, amount);
            s.frame -= absorbed;
            s.wreck += amount - absorbed;
        }

        public static bool IsDestroyed(in CarState s, CarSystemsConfig c) => s.frame <= 0f && s.wreck >= c.wreckLimit;

        /// <summary>Ремкомплект: разбитую машину поднимает только на ход.</summary>
        public static void RepairFrame(ref CarState s, CarSystemsConfig c)
        {
            if (s.frame <= 0f)
            {
                s.frame = c.immobileRepair;
                s.wreck = 0f;
            }
            else s.frame = Mathf.Min(1f, s.frame + c.frameRepair);
        }

        public static void WearTyre(ref CarState s, int wheel, float amount)
        {
            if (s.IsMissing(wheel)) return;
            var tyres = s.tyres;
            tyres[wheel] = Mathf.Max(0f, tyres[wheel] - amount);
            s.tyres = tyres;
        }
    }
}
