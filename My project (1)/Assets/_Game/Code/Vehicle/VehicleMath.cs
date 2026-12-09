using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Чистые расчёты ходовой, покрытые EditMode-тестами.</summary>
    public static class VehicleMath
    {
        const float StandstillSpeed = 0.6f;

        /// <summary>Переводит педаль в тягу (-1..1) и тормоз (0..1) с учётом направления движения.</summary>
        public static void ResolvePedals(float pedal, float forwardSpeed, out float drive, out float brake)
        {
            drive = 0f;
            brake = 0f;
            if (Mathf.Abs(pedal) < 0.01f) return;

            bool movingAgainstPedal = pedal > 0f ? forwardSpeed < -StandstillSpeed : forwardSpeed > StandstillSpeed;
            if (movingAgainstPedal) brake = Mathf.Abs(pedal);
            else drive = pedal;
        }

        public static float SteerAngle(VehicleConfig config, float speed)
        {
            float t = Mathf.Clamp01(Mathf.Abs(speed) / config.steerFadeSpeed);
            return Mathf.Lerp(config.steerAngleLowSpeed, config.steerAngleHighSpeed, t);
        }

        /// <summary>Суммарная тяга: плавно спадает к максимальной скорости.</summary>
        public static float DriveForce(VehicleConfig config, float drive, float forwardSpeed)
        {
            bool reverse = drive < 0f;
            float limit = reverse ? config.maxReverseSpeed : config.maxSpeed;
            float along = reverse ? -forwardSpeed : forwardSpeed;
            float ratio = Mathf.Clamp01(along / limit);
            float force = reverse ? config.reverseForce : config.engineForce;
            return drive * force * (1f - ratio * ratio);
        }

        /// <summary>
        /// Поправка угловой скорости (рад/с), гасящая только лишнее вращение сверх того,
        /// что задаёт руль. Недостающий поворот не добавляет.
        /// </summary>
        public static float YawCorrection(float yawRate, float speed, float steerDegrees, float wheelbase, float friction)
        {
            float wanted = speed * Mathf.Tan(steerDegrees * Mathf.Deg2Rad) / wheelbase;
            float limit = friction * 9.81f / Mathf.Max(Mathf.Abs(speed), 1f);
            wanted = Mathf.Clamp(wanted, -limit, limit);

            bool excess = yawRate * wanted < 0f || Mathf.Abs(yawRate) > Mathf.Abs(wanted);
            return excess ? wanted - yawRate : 0f;
        }

        /// <summary>
        /// Обороты 0..1 для звука: растут внутри передачи и падают при переключении.
        /// </summary>
        public static float EngineRevs(float speed, float maxSpeed, int gears)
        {
            float position = Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed) * gears;
            int gear = Mathf.Min((int)position, gears - 1);
            float inGear = position - gear;
            // Первая передача начинается с холостых, остальные — не с нуля.
            return gear == 0 ? inGear : Mathf.Lerp(0.45f, 1f, inGear);
        }

        public static float SuspensionForce(VehicleConfig config, float length, float velocityAlongSpring)
        {
            float compression = config.suspensionRest - length;
            float force = compression * config.springStrength - velocityAlongSpring * config.damperStrength;
            return Mathf.Max(0f, force);
        }
    }
}
