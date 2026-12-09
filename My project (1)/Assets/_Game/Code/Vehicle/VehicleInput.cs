namespace Game.Vehicle
{
    /// <summary>Команда водителя: pedal +1 — газ, -1 — тормоз/назад; steer -1..1.</summary>
    public struct VehicleInput
    {
        public float pedal;
        public float steer;
        public bool handbrake;

        public static VehicleInput Parked => new() { handbrake = true };
    }
}
