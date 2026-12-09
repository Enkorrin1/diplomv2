using UnityEngine;

namespace Game.Vehicle
{
    public enum CarZoneKind
    {
        DriverDoor, NavigatorDoor, Trunk, Hood, FuelCap, CoolantCap, OilCap, Radiator, Battery, Engine, Wheel
    }

    /// <summary>Невидимая область машины, на которую смотрит пеший игрок.</summary>
    [RequireComponent(typeof(Collider))]
    public class CarZone : MonoBehaviour
    {
        public CarZoneKind kind;
        [Tooltip("Номер колеса для зоны колеса.")]
        public int index;

        /// <summary>До этой зоны можно добраться только с открытым капотом.</summary>
        public bool UnderHood => kind is CarZoneKind.CoolantCap or CarZoneKind.OilCap or CarZoneKind.Radiator
            or CarZoneKind.Battery or CarZoneKind.Engine;
    }
}
