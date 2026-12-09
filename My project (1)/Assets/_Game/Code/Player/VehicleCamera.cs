using Game.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>
    /// Камера в машине: снаружи от третьего лица или из кабины (по своему месту).
    /// Мышь крутит обзор; водителю камера сама возвращается за корму.
    /// </summary>
    public class VehicleCamera : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] CarCrew crew;
        [SerializeField] Transform driverEye;
        [SerializeField] Transform navigatorEye;

        [Header("Снаружи")]
        [SerializeField] float distance = 6.5f;
        [SerializeField] float height = 1.4f;
        [SerializeField] float followSharpness = 6f;
        [SerializeField] float recenterDelay = 1.5f;

        [Header("Мышь")]
        [SerializeField] float sensitivity = 0.12f;

        InputAction look, toggleView;
        float yaw, pitch = 8f, idle, followYaw;
        bool cockpit;

        /// <summary>Вид из кабины: приборы перед глазами.</summary>
        public bool Cockpit => cockpit;

        /// <summary>Переключить вид, как клавишей.</summary>
        public void SetCockpit(bool value)
        {
            cockpit = value;
            yaw = 0f;
            pitch = cockpit ? 0f : 8f;
        }

        public void Configure(InputActionAsset newActions, CarCrew newCrew, Transform driver, Transform navigator)
        {
            actions = newActions;
            crew = newCrew;
            driverEye = driver;
            navigatorEye = navigator;
        }

        void Awake()
        {
            var map = actions.FindActionMap("Drive", true);
            look = map.FindAction("Look", true);
            toggleView = map.FindAction("ToggleView", true);
        }

        void Start() => followYaw = crew.transform.eulerAngles.y;

        void LateUpdate()
        {
            // Пешком камерой управляет сам персонаж.
            if (PlayerAvatar.Local != null && PlayerAvatar.Local.OnFoot) return;

            Transform car = crew.transform;
            if (toggleView.WasPressedThisFrame()) SetCockpit(!cockpit);

            Vector2 delta = Cursor.lockState == CursorLockMode.Locked ? look.ReadValue<Vector2>() * sensitivity : Vector2.zero;
            idle = delta.sqrMagnitude > 0.001f ? 0f : idle + Time.deltaTime;
            yaw = Mathf.Repeat(yaw + delta.x + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(pitch - delta.y, cockpit ? -45f : -5f, cockpit ? 40f : 45f);

            bool navigator = crew.LocalSeat == Seat.Navigator;
            if (!navigator && idle > recenterDelay && Mathf.Abs(crew.Car.ForwardSpeed) > 2f)
                yaw = Mathf.Lerp(yaw, 0f, 2f * Time.deltaTime);

            if (cockpit)
            {
                Transform eye = navigator ? navigatorEye : driverEye;
                transform.SetPositionAndRotation(eye.position, car.rotation * Quaternion.Euler(pitch, yaw, 0f));
                return;
            }

            followYaw = Mathf.LerpAngle(followYaw, car.eulerAngles.y, followSharpness * Time.deltaTime);
            Quaternion orbit = Quaternion.Euler(pitch, followYaw + yaw, 0f);
            Vector3 pivot = car.position + Vector3.up * height;
            Vector3 wanted = orbit * Vector3.back;

            float length = distance;
            foreach (var hit in Physics.SphereCastAll(pivot, 0.25f, wanted, distance, ~0, QueryTriggerInteraction.Ignore))
                if (hit.distance > 0f && !hit.transform.IsChildOf(car))
                    length = Mathf.Min(length, hit.distance);

            transform.SetPositionAndRotation(pivot + wanted * length, orbit);
        }
    }
}
