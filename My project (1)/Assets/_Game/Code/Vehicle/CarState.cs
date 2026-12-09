using System;
using Unity.Netcode;
using UnityEngine;

namespace Game.Vehicle
{
    public enum Lights : byte { Off, Low, High }

    /// <summary>Всё, что у машины расходуется и ломается. Единственный источник правды, меняет только хост.</summary>
    public struct CarState : INetworkSerializeByMemcpy, IEquatable<CarState>
    {
        public const int WheelCount = 4;

        public float fuel;        // л
        public float oil;         // л
        public float coolant;     // л
        public float temperature; // °C
        public float battery;     // заряд 0..1
        public float radiator;    // целость 0..1
        public float frame;       // прочность каркаса 0..1
        public float lamps;       // целость фар 0..1
        public float wreck;       // урон сверх нулевого каркаса, ведёт к уничтожению
        public Vector4 tyres;     // целость шин 0..1, 0 — прокол
        public byte missingWheels; // биты снятых колёс
        public bool batteryRemoved;
        public bool engineOn;
        public bool hoodOpen;
        public Lights lights;

        public bool IsMissing(int wheel) => (missingWheels & (1 << wheel)) != 0;

        public void SetMissing(int wheel, bool missing)
        {
            if (missing) missingWheels |= (byte)(1 << wheel);
            else missingWheels &= (byte)~(1 << wheel);
        }

        public bool IsFlat(int wheel) => !IsMissing(wheel) && tyres[wheel] <= 0f;

        public bool Equals(CarState o) =>
            fuel == o.fuel && oil == o.oil && coolant == o.coolant && temperature == o.temperature &&
            battery == o.battery && radiator == o.radiator && frame == o.frame && lamps == o.lamps && wreck == o.wreck &&
            tyres.Equals(o.tyres) && missingWheels == o.missingWheels && batteryRemoved == o.batteryRemoved &&
            engineOn == o.engineOn && hoodOpen == o.hoodOpen && lights == o.lights;

        public override bool Equals(object obj) => obj is CarState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(fuel, oil, coolant, temperature, frame, tyres);
    }
}
