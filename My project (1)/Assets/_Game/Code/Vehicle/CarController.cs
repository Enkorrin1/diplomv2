using System;
using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>
    /// Аркадная физика с весом: каждое колесо — луч с пружиной и своей силой сцепления.
    /// Физику считает только владелец Rigidbody (хост); у клиента тело кинематическое,
    /// и компонент лишь рисует колёса.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        [Serializable]
        public class Wheel
        {
            public Transform anchor;
            public Transform visual;
            public bool steers;
            public bool driven;
            public bool rear;
            [NonSerialized] public float length;
            [NonSerialized] public float spin;
            [NonSerialized] public float grip = 1f;
            [NonSerialized] public float drag = 1f;
            [NonSerialized] public float radius = 1f;
            [NonSerialized] public bool fitted = true;
            [NonSerialized] public float hazard;
            [NonSerialized] public float rocks;
        }

        [SerializeField] VehicleConfig config;
        [SerializeField] Wheel[] wheels;
        [SerializeField] LayerMask groundMask = ~0;

        Rigidbody body;
        Vector3 lastPosition;
        float steerAngle;

        public VehicleInput Input { get; set; } = VehicleInput.Parked;

        /// <summary>Скорость вдоль кузова, м/с. Работает и на клиенте.</summary>
        public float ForwardSpeed { get; private set; }

        public int GroundedWheels { get; private set; }

        /// <summary>Масса груза, кг: тяжёлая машина разгоняется и поворачивает хуже.</summary>
        public float CargoMass
        {
            set
            {
                cargoMass = Mathf.Max(0f, value);
                Weigh();
            }
        }

        /// <summary>Масса установленных деталей, кг.</summary>
        public float PartMass
        {
            set
            {
                partMass = value;
                Weigh();
            }
        }

        float cargoMass, partMass;

        void Weigh()
        {
            float total = config.mass + cargoMass + partMass;
            if (!Mathf.Approximately(body.mass, total)) body.mass = total;
        }

        /// <summary>Сцепление колёс на твёрдом покрытии и на грунте.</summary>
        public float RoadGrip { get; set; } = 1f;
        public float DirtGrip { get; set; } = 1f;

        /// <summary>Насколько камни под этим колесом бьют днище, доля на метр.</summary>
        public float RockHazard(int wheel) => wheels[wheel].rocks;

        /// <summary>Доля тяги: задаётся состоянием мотора.</summary>
        public float Power { get; set; } = 1f;

        public int WheelTotal => wheels.Length;

        /// <summary>Где у кузова ступица этого колеса.</summary>
        public Transform WheelAnchor(int wheel) => wheels[wheel].anchor;

        /// <summary>Насколько быстро покрытие под этим колесом портит шину, доля на метр.</summary>
        public float TyreHazard(int wheel) => wheels[wheel].hazard;

        /// <param name="fitted">Снятое колесо не рисуется; машина в это время стоит как на домкрате.</param>
        public void SetTyre(int index, float grip, float drag, float radius, bool fitted)
        {
            var wheel = wheels[index];
            wheel.grip = grip;
            wheel.drag = drag;
            wheel.radius = radius;
            if (wheel.fitted == fitted) return;
            wheel.fitted = fitted;
            if (wheel.visual != null)
                foreach (var part in wheel.visual.GetComponentsInChildren<Renderer>(true))
                    part.enabled = fitted;
        }

        public void Configure(VehicleConfig newConfig, Wheel[] newWheels)
        {
            config = newConfig;
            wheels = newWheels;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = config.mass;
            body.centerOfMass = config.centerOfMass;
            lastPosition = transform.position;
            foreach (var wheel in wheels) wheel.length = config.suspensionRest;
        }

        void FixedUpdate()
        {
            if (body.isKinematic) return;

            float speed = Vector3.Dot(body.linearVelocity, transform.forward);
            float targetSteer = Mathf.Clamp(Input.steer, -1f, 1f) * VehicleMath.SteerAngle(config, speed);
            steerAngle = Mathf.MoveTowards(steerAngle, targetSteer,
                config.steerResponse * config.steerAngleLowSpeed * Time.fixedDeltaTime);

            VehicleMath.ResolvePedals(Mathf.Clamp(Input.pedal, -1f, 1f), speed, out float drive, out float brake);

            int drivenCount = 0;
            foreach (var wheel in wheels) if (wheel.driven) drivenCount++;

            GroundedWheels = 0;
            foreach (var wheel in wheels)
                SimulateWheel(wheel, speed, drive, brake, Mathf.Max(1, drivenCount));

            Stabilize(speed);
        }

        void Stabilize(float speed)
        {
            if (Input.handbrake || GroundedWheels < 3) return;

            float yawRate = Vector3.Dot(body.angularVelocity, transform.up);
            float correction = VehicleMath.YawCorrection(yawRate, speed, steerAngle, Wheelbase(), config.tireFriction);
            body.AddTorque(transform.up * (correction * config.stability), ForceMode.Acceleration);
        }

        float Wheelbase()
        {
            float front = float.MinValue, back = float.MaxValue;
            foreach (var wheel in wheels)
            {
                float z = wheel.anchor.localPosition.z;
                front = Mathf.Max(front, z);
                back = Mathf.Min(back, z);
            }
            return Mathf.Max(0.5f, front - back);
        }

        void SimulateWheel(Wheel wheel, float speed, float drive, float brake, int drivenCount)
        {
            Transform anchor = wheel.anchor;
            Vector3 up = anchor.up;
            float radius = config.wheelRadius * wheel.radius;
            float reach = config.suspensionRest + radius;
            wheel.hazard = 0f;
            wheel.rocks = 0f;

            if (!Physics.Raycast(anchor.position, -up, out RaycastHit hit, reach, groundMask, QueryTriggerInteraction.Ignore)
                || hit.rigidbody == body)
            {
                wheel.length = config.suspensionRest;
                return;
            }

            GroundedWheels++;
            wheel.length = Mathf.Max(0f, hit.distance - radius);

            Vector3 pointVelocity = body.GetPointVelocity(anchor.position);
            float load = VehicleMath.SuspensionForce(config, wheel.length, Vector3.Dot(pointVelocity, up));
            body.AddForceAtPosition(up * load, anchor.position);

            float grip = 1f;
            float rolling = config.rollingResistance;
            bool dirt = false;
            if (hit.collider.TryGetComponent(out DriveSurface surface))
            {
                grip = surface.grip;
                rolling *= surface.rollingResistanceMultiplier;
                wheel.hazard = surface.tyreWear;
                wheel.rocks = surface.rockWear;
                dirt = surface.dirt;
            }
            // Грязевые колёса не только держат, но и меньше вязнут.
            if (dirt) rolling /= Mathf.Max(0.1f, DirtGrip);
            grip *= wheel.grip * (dirt ? DirtGrip : RoadGrip);
            rolling *= wheel.drag;

            Quaternion steer = Quaternion.AngleAxis(wheel.steers ? steerAngle : 0f, up);
            Vector3 forward = Vector3.ProjectOnPlane(steer * anchor.forward, hit.normal).normalized;
            Vector3 right = Vector3.Cross(hit.normal, forward);

            Vector3 contactVelocity = body.GetPointVelocity(hit.point);
            float forwardVelocity = Vector3.Dot(contactVelocity, forward);
            float sideVelocity = Vector3.Dot(contactVelocity, right);

            // Сила, которая за один шаг полностью гасит скорость на долю массы этого колеса.
            float massShare = body.mass / wheels.Length;
            float stopForce = massShare / Time.fixedDeltaTime;

            bool locked = Input.handbrake && wheel.rear;
            float lateralGrip = config.lateralStiffness * (locked ? config.handbrakeRearGrip : 1f);
            float lateral = -sideVelocity * stopForce * lateralGrip;

            float longitudinal = 0f;
            if (wheel.driven && !locked)
                longitudinal += VehicleMath.DriveForce(config, drive, speed) * Power / drivenCount;

            float braking = brake * config.brakeForce / wheels.Length;
            if (locked) braking += config.handbrakeForce * 0.5f;
            braking += rolling * load;
            // Без команды машина держится на месте, а не сползает.
            if (Mathf.Abs(drive) < 0.01f && Mathf.Abs(speed) < 0.5f) braking += config.brakeForce / wheels.Length;
            longitudinal += Mathf.Clamp(-forwardVelocity * stopForce, -braking, braking);

            // Круг трения: шина не может дать больше, чем позволяет нагрузка на неё.
            Vector2 tire = Vector2.ClampMagnitude(new Vector2(lateral, longitudinal), load * config.tireFriction * grip);

            float height = Vector3.Dot(body.worldCenterOfMass - hit.point, transform.up);
            Vector3 lateralPoint = hit.point + transform.up * (height * config.antiRoll);
            body.AddForceAtPosition(right * tire.x, lateralPoint);
            body.AddForceAtPosition(forward * tire.y, hit.point);
        }

        void Update()
        {
            if (Time.deltaTime <= 0f) return;

            Vector3 velocity = (transform.position - lastPosition) / Time.deltaTime;
            lastPosition = transform.position;
            ForwardSpeed = Mathf.Lerp(ForwardSpeed, Vector3.Dot(velocity, transform.forward), 12f * Time.deltaTime);

            float visualSteer = body.isKinematic
                ? Mathf.Clamp(Input.steer, -1f, 1f) * VehicleMath.SteerAngle(config, ForwardSpeed)
                : steerAngle;

            foreach (var wheel in wheels)
            {
                if (wheel.visual == null) continue;
                if (body.isKinematic) wheel.length = ProbeLength(wheel);
                wheel.spin = Mathf.Repeat(wheel.spin + ForwardSpeed / config.wheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
                // Спущенная шина заметно просажена.
                wheel.visual.localScale = new Vector3(1f, wheel.radius, 1f);
                wheel.visual.SetPositionAndRotation(
                    wheel.anchor.position - wheel.anchor.up * wheel.length,
                    wheel.anchor.rotation * Quaternion.Euler(0f, wheel.steers ? visualSteer : 0f, 0f)
                                          * Quaternion.Euler(wheel.spin, 0f, 0f));
            }
        }

        float ProbeLength(Wheel wheel)
        {
            float radius = config.wheelRadius * wheel.radius;
            return Physics.Raycast(wheel.anchor.position, -wheel.anchor.up, out RaycastHit hit,
                config.suspensionRest + radius, groundMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, hit.distance - radius)
                : config.suspensionRest;
        }
    }
}
