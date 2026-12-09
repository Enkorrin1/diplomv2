using Game.Vehicle;
using UnityEngine;

namespace Game.Journey
{
    /// <summary>
    /// Как буря выглядит у этого игрока: стена пыли, туман, небо, молнии, зеркало, помехи
    /// в приборах. Только показывает состояние, ничего не меняет в игре.
    /// </summary>
    public class StormView : MonoBehaviour
    {
        static readonly int Alpha = Shader.PropertyToID("_Alpha");

        [SerializeField] Transform wall;
        [SerializeField] Renderer[] wallLayers;
        [SerializeField] Renderer veil;
        [SerializeField] Light sun;
        [SerializeField] ParticleSystem dust;
        [SerializeField] LineRenderer bolt;
        [SerializeField] Camera mirrorCamera;
        [SerializeField] Transform[] eyes;

        [Header("Цвет и видимость")]
        [SerializeField] Color stormFog = new(0.28f, 0.19f, 0.12f);
        [SerializeField] float closeFogEnd = 380f;
        [SerializeField] float edgeFogEnd = 90f;
        [SerializeField] float deepFogEnd = 22f;
        [SerializeField] float maxDust = 220f;

        Color clearFog, clearAmbient;
        float clearStart, clearEnd, clearSun;
        float nextFlash, flashUntil;

        public void Configure(Transform newWall, Renderer[] layers, Renderer newVeil, Light newSun, ParticleSystem newDust,
            LineRenderer newBolt, Camera newMirror, Transform[] newEyes)
        {
            wall = newWall;
            wallLayers = layers;
            veil = newVeil;
            sun = newSun;
            dust = newDust;
            bolt = newBolt;
            mirrorCamera = newMirror;
            eyes = newEyes;
        }

        void Awake()
        {
            clearFog = RenderSettings.fogColor;
            clearAmbient = RenderSettings.ambientLight;
            clearStart = RenderSettings.fogStartDistance;
            clearEnd = RenderSettings.fogEndDistance;
            clearSun = sun.intensity;
            bolt.enabled = false;
            wall.gameObject.SetActive(false);
            veil.enabled = false;
        }

        void LateUpdate()
        {
            var view = Camera.main;
            if (view == null) return;
            Mirror(view);

            var storm = Storm.Current;
            if (storm == null || !storm.IsSpawned) return;
            var config = storm.Config;

            float gap = storm.Gap(view.transform.position);
            // Под крышей СТО буря остаётся снаружи.
            if (storm.IsSheltered) gap = Mathf.Max(gap, config.closeAt);
            float near = Mathf.InverseLerp(config.closeAt, 0f, gap);
            float inside = Mathf.InverseLerp(10f, -20f, gap);
            float depth = Mathf.Clamp01(-gap / config.fullDepth);

            PlaceWall(storm, gap);
            Sky(view, near, inside, depth);
            Lightning(storm, view, gap, near);
            Dust(view, Mathf.InverseLerp(config.closeAt, -30f, gap));
            Interference(Mathf.InverseLerp(config.nearAt, 0f, storm.CarGap));
        }

        void PlaceWall(Storm storm, float gap)
        {
            wall.gameObject.SetActive(storm.Phase != RunPhase.Docked);
            if (storm.Phase == RunPhase.Docked) return;
            Vector3 at = RouteMath.PointAt(storm.Route, storm.Front, out Vector3 direction);
            direction.y = 0f;
            var facing = Quaternion.LookRotation(direction);
            wall.rotation = Quaternion.Slerp(wall.rotation, facing, 2f * Time.deltaTime);
            wall.position = new Vector3(at.x, 0f, at.z);

            // Изнутри стену не видно: дальше работает туман.
            float alpha = Mathf.InverseLerp(-30f, 20f, gap);
            // Трасса — петля: на обратном пути дальний фронт встал бы перед машиной, а не за ней.
            float close = storm.Config.closeAt;
            if (storm.CarProgress > RouteMath.Length(storm.Route) * 0.5f) alpha *= Mathf.InverseLerp(close + 100f, close, gap);
            foreach (var layer in wallLayers) layer.material.SetFloat(Alpha, alpha);
        }

        void Sky(Camera view, float near, float inside, float depth)
        {
            float darkness = Mathf.Max(near * 0.7f, inside);
            float flash = Time.time < flashUntil ? 1f : 0f;

            Color fog = Color.Lerp(clearFog, stormFog, darkness) + Color.white * (flash * 0.25f * darkness);
            RenderSettings.fogColor = fog;
            float end = Mathf.Lerp(clearEnd, closeFogEnd, near);
            end = Mathf.Lerp(end, Mathf.Lerp(edgeFogEnd, deepFogEnd, depth), inside);
            RenderSettings.fogEndDistance = end;
            RenderSettings.fogStartDistance = Mathf.Lerp(clearStart, 1f, darkness);
            RenderSettings.ambientLight = Color.Lerp(clearAmbient, clearAmbient * 0.5f, darkness);
            sun.intensity = Mathf.Lerp(clearSun, clearSun * 0.2f, darkness) + flash * 2.5f;

            // Туман не красит небо, поэтому в буре вокруг камеры пыльная пелена.
            float haze = Mathf.Max(near * 0.7f, inside);
            veil.enabled = haze > 0.01f;
            veil.transform.position = view.transform.position;
            veil.material.color = fog;
            veil.material.SetFloat(Alpha, haze);
        }

        void Lightning(Storm storm, Camera view, float gap, float near)
        {
            if (bolt.enabled && Time.time >= flashUntil) bolt.enabled = false;
            if (gap > storm.Config.closeAt || Time.time < nextFlash) return;

            nextFlash = Time.time + Random.Range(2f, 7f) * Mathf.Lerp(1.4f, 0.6f, near);
            flashUntil = Time.time + 0.18f;

            Vector3 top = wall.position + wall.right * Random.Range(-90f, 90f) + wall.forward * 4f + Vector3.up * Random.Range(55f, 80f);
            bolt.positionCount = 9;
            for (int i = 0; i < bolt.positionCount; i++)
            {
                float t = i / (bolt.positionCount - 1f);
                Vector3 point = Vector3.Lerp(top, new Vector3(top.x, 0f, top.z), t);
                if (i > 0) point += wall.right * Random.Range(-5f, 5f);
                bolt.SetPosition(i, point);
            }
            // Внутри бури сама молния не видна, только вспышка.
            bolt.enabled = gap > 0f;
        }

        void Dust(Camera view, float amount)
        {
            dust.transform.position = view.transform.position + view.transform.forward * 8f;
            var emission = dust.emission;
            emission.rateOverTime = amount * maxDust;
            if (amount > 0f && !dust.isPlaying) dust.Play();
        }

        // Зеркало рисуется, только когда в него можно посмотреть из кабины.
        void Mirror(Camera view)
        {
            bool inCabin = false;
            foreach (var eye in eyes)
                inCabin |= (view.transform.position - eye.position).sqrMagnitude < 0.25f;
            mirrorCamera.enabled = inCabin;
        }

        static void Interference(float amount)
        {
            var car = CarSystems.Current;
            if (car == null) return;
            if (car.TryGetComponent(out CarEffects effects)) effects.Interference = amount;
            if (car.TryGetComponent(out CarDashboard dashboard)) dashboard.Interference = amount;
        }
    }
}
