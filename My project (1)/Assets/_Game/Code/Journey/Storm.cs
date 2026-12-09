using Game.Net;
using Game.Vehicle;
using Unity.Netcode;
using UnityEngine;

namespace Game.Journey
{
    /// <summary>
    /// Буря участка. Хост двигает фронт по трассе, треплет машину и решает, чем кончился выезд.
    /// </summary>
    public class Storm : NetworkBehaviour
    {
        [SerializeField] StormConfig config;
        [Tooltip("Трасса от начала до укрытия.")]
        [SerializeField] Vector3[] route;
        [Tooltip("Короткий объезд и отметки основной трассы, где он уходит и возвращается.")]
        [SerializeField] Vector3[] branch;
        [SerializeField] float branchFrom;
        [SerializeField] float branchTo;
        [Tooltip("Выезд начинается на СТО: буря ждёт, пока не откроют ворота.")]
        [SerializeField] bool startDocked;

        readonly NetworkVariable<float> front = new();
        readonly NetworkVariable<float> carProgress = new();
        readonly NetworkVariable<RunPhase> phase = new();

        float startProgress;
        bool placed;

        public static Storm Current { get; private set; }

        public StormConfig Config => config;
        public Vector3[] Route => route;
        public RunPhase Phase => phase.Value;
        public bool IsOver => StormRules.IsOver(phase.Value);

        /// <summary>Отметка фронта на трассе, м.</summary>
        public float Front => front.Value;

        public bool IsSheltered => StormRules.IsSheltered(phase.Value);

        /// <summary>Отметка машины на трассе, м.</summary>
        public float CarProgress => carProgress.Value;

        public Vector3[] Branch => branch;

        /// <summary>Отрыв машины от фронта; отрицательный — машина внутри.</summary>
        public float CarGap => phase.Value == RunPhase.Docked ? config.startGap : carProgress.Value - front.Value;

        /// <summary>Только для проверочных прогонов: фронт стоит.</summary>
        public bool Held { get; set; }

        /// <summary>Только для проверочных прогонов на хосте: поставить фронт на заданный отрыв.</summary>
        public void SetGap(float gap)
        {
            if (IsServer) front.Value = carProgress.Value - gap;
        }

        public void Configure(StormConfig newConfig, Vector3[] newRoute)
        {
            config = newConfig;
            route = newRoute;
        }

        public void ConfigureLoop(Vector3[] newBranch, float from, float to, bool docked)
        {
            branch = newBranch;
            branchFrom = from;
            branchTo = to;
            startDocked = docked;
        }

        /// <summary>Отрыв точки от фронта.</summary>
        public float Gap(Vector3 position) =>
            phase.Value == RunPhase.Docked ? config.startGap : Mark(position, carProgress.Value, 200f) - front.Value;

        float Mark(Vector3 position, float previous, float window) =>
            RouteMath.Progress(route, branch, branchFrom, branchTo, position, previous, window);

        public override void OnNetworkSpawn()
        {
            Current = this;
            placed = false;
            if (IsServer && startDocked) phase.Value = RunPhase.Docked;
        }

        /// <summary>Только хост: ворота открыты, новый выезд. Фронт встаёт заново.</summary>
        public void Arm()
        {
            if (!IsServer) return;
            placed = false;
            phase.Value = RunPhase.Waiting;
        }

        /// <summary>Только хост: разбор поездки окончен, машина на СТО.</summary>
        public void Dock()
        {
            if (IsServer) phase.Value = RunPhase.Docked;
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Только хост: выезд проигран.</summary>
        public void Fail(RunPhase reason)
        {
            if (IsServer && !IsOver) phase.Value = reason;
        }

        /// <summary>Только хост: все начинают участок заново.</summary>
        public void Restart()
        {
            if (IsServer) RestartRpc();
        }

        [Rpc(SendTo.Everyone)]
        void RestartRpc() => GameSession.Current.Restart();

        void FixedUpdate()
        {
            var car = CarSystems.Current;
            if (!IsSpawned || !IsServer || car == null || !car.IsSpawned) return;

            if (phase.Value is RunPhase.Docked or RunPhase.Arrived) return;

            Vector3 position = car.transform.position;
            if (!placed)
            {
                placed = true;
                // Старт и финиш петли в одном месте: ищем только у начала.
                startProgress = RouteMath.Progress(route, position, 0f, 60f);
                carProgress.Value = startProgress;
                front.Value = startProgress - config.startGap;
                return;
            }
            carProgress.Value = Mark(position, carProgress.Value, 40f);

            if (phase.Value == RunPhase.Waiting)
            {
                // Пока машина не тронулась с места старта, идёт спокойная подготовка.
                if (carProgress.Value - startProgress > config.startAfter) phase.Value = RunPhase.Running;
                return;
            }
            if (IsOver) return;

            if (!Held) front.Value += config.speed * Time.fixedDeltaTime;
            Batter(car);

            if (CarRules.IsDestroyed(car.State, car.Config)) phase.Value = RunPhase.Wrecked;
            else if (carProgress.Value >= RouteMath.Length(route) - config.finishMargin) phase.Value = RunPhase.Arrived;
        }

        // Мусор бьёт кузов, фары и шины; ветер толкает и раскачивает.
        void Batter(CarSystems car)
        {
            float gap = CarGap;
            float strength = StormRules.Strength(gap, config);
            if (strength > 0f)
            {
                float dt = Time.fixedDeltaTime * strength;
                car.Change((ref CarState s) =>
                {
                    CarRules.Wear(ref s, config.frameWear * dt);
                    s.lamps = Mathf.Max(0f, s.lamps - config.lampWear * dt);
                    for (int i = 0; i < CarState.WheelCount; i++) CarRules.WearTyre(ref s, i, config.tyreWear * dt);
                });
            }

            float wind = Mathf.InverseLerp(config.nearAt, -config.fullDepth, gap);
            if (wind <= 0f) return;
            var body = car.GetComponent<Rigidbody>();
            float gust = Mathf.PerlinNoise(Time.time * 0.7f, 0.3f) * 2f - 1f;
            body.AddForce(car.transform.right * (gust * config.windPush * wind), ForceMode.Acceleration);
            float shake = Mathf.PerlinNoise(Time.time * 2.3f, 5.1f) * 2f - 1f;
            body.AddTorque(car.transform.forward * (shake * config.windRock * wind), ForceMode.Acceleration);
        }

        void OnDrawGizmosSelected()
        {
            if (route == null) return;
            Gizmos.color = Color.yellow;
            for (int i = 1; i < route.Length; i++) Gizmos.DrawLine(route[i - 1] + Vector3.up, route[i] + Vector3.up);
        }
    }
}
