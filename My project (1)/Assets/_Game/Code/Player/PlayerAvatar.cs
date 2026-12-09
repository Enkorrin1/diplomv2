using Game.Items;
using Game.Net;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>
    /// Участник вне машины и в ней. Пешком владелец двигает себя сам; сидит ли он,
    /// решает только карта мест на хосте.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(NetworkTransform))]
    public class PlayerAvatar : NetworkBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] Transform head;
        [SerializeField] Transform hand;
        [SerializeField] GameObject body;

        [Header("Движение")]
        [SerializeField] float walkSpeed = 3.2f;
        [SerializeField] float runSpeed = 5.5f;
        [SerializeField] float crouchSpeed = 1.6f;
        [SerializeField] float jumpHeight = 0.8f;
        [SerializeField] float gravity = 18f;
        [SerializeField] float standHeight = 1.8f;
        [SerializeField] float crouchHeight = 1.2f;
        [SerializeField] float sensitivity = 0.12f;

        [Header("Выход из машины")]
        [SerializeField] float exitSide = 1.5f;
        [SerializeField] float exitEnd = 3.2f;

        readonly NetworkVariable<bool> crouched = new(writePerm: NetworkVariableWritePermission.Owner);

        CharacterController controller;
        NetworkTransform networkTransform;
        InputActionMap map;
        InputAction move, look, jump, run, crouch;
        Seat lastSeat;
        bool wasSeated;
        float yaw, pitch, fall;

        public static PlayerAvatar Local { get; private set; }

        public bool OnFoot { get; private set; }
        public Transform Head => head;

        public void Configure(InputActionAsset newActions, Transform newHead, Transform newHand, GameObject newBody)
        {
            actions = newActions;
            head = newHead;
            hand = newHand;
            body = newBody;
        }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            networkTransform = GetComponent<NetworkTransform>();
            map = actions.FindActionMap("Foot", true);
            move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            jump = map.FindAction("Jump", true);
            run = map.FindAction("Run", true);
            crouch = map.FindAction("Crouch", true);
            controller.enabled = false;
            body.SetActive(false);
        }

        public override void OnNetworkSpawn()
        {
            ItemHolders.Set(OwnerClientId, hand);
            if (!IsOwner) return;
            Local = this;
            map.Enable();
        }

        public override void OnNetworkDespawn()
        {
            ItemHolders.Remove(OwnerClientId);
            if (Local != this) return;
            Local = null;
            map.Disable();
        }

        void Update()
        {
            var crew = CarCrew.Current;
            if (!IsSpawned || crew == null || !crew.IsSpawned) return;

            Seat seat = crew.Seats.SeatOf(OwnerClientId);
            if (seat != Seat.None) wasSeated = true;
            // Пока хост не посадил участника, он никуда не вышел и не появляется в мире.
            bool onFoot = seat == Seat.None && wasSeated;

            if (IsOwner)
            {
                if (onFoot && lastSeat != Seat.None) StepOut(crew.transform, lastSeat);
                else if (seat != Seat.None)
                {
                    // Сидящий едет вместе с машиной: так хост знает, где он при отключении.
                    controller.enabled = false;
                    transform.position = crew.transform.position;
                }
                lastSeat = seat;
            }

            OnFoot = onFoot;
            controller.enabled = onFoot;
            body.SetActive(onFoot && !IsOwner);

            if (IsOwner && onFoot) Walk();

            float height = crouched.Value ? crouchHeight : standHeight;
            controller.height = height;
            controller.center = Vector3.up * (height * 0.5f);
            head.localPosition = Vector3.up * (height - 0.15f);
            body.transform.localScale = new Vector3(1f, height / standHeight, 1f);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || !OnFoot) return;
            var view = Camera.main;
            if (view != null) view.transform.SetPositionAndRotation(head.position, head.rotation);
        }

        void Walk()
        {
            // Открытое меню освобождает курсор: тогда персонаж стоит.
            bool control = Cursor.lockState == CursorLockMode.Locked
                && (!TryGetComponent(out PlayerHealth health) || health.IsAlive);
            Vector2 delta = control ? look.ReadValue<Vector2>() * sensitivity : Vector2.zero;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -80f, 80f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            bool wantsCrouch = control && crouch.IsPressed();
            if (wantsCrouch || !crouched.Value || HasHeadroom()) crouched.Value = wantsCrouch;

            Vector2 axis = control ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            float speed = crouched.Value ? crouchSpeed : control && run.IsPressed() ? runSpeed : walkSpeed;
            Vector3 velocity = transform.TransformDirection(new Vector3(axis.x, 0f, axis.y)) * speed;

            if (controller.isGrounded)
            {
                fall = -2f;
                if (control && !crouched.Value && jump.WasPressedThisFrame()) fall = Mathf.Sqrt(2f * gravity * jumpHeight);
            }
            else fall -= gravity * Time.deltaTime;

            controller.Move((velocity + Vector3.up * fall) * Time.deltaTime);
        }

        bool HasHeadroom()
        {
            float radius = controller.radius * 0.9f;
            Vector3 from = transform.position + Vector3.up * (crouchHeight - radius);
            return !Physics.SphereCast(from, radius, Vector3.up, out _, standHeight - crouchHeight,
                ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Только владелец: мгновенно переставляет персонажа и задаёт взгляд.</summary>
        public void Place(Vector3 position, float facing, float tilt = 0f)
        {
            yaw = facing;
            pitch = tilt;
            fall = 0f;
            bool enabled = controller.enabled;
            controller.enabled = false;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            networkTransform.Teleport(position, rotation, transform.localScale);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            controller.enabled = enabled;
        }

        // Встаёт у своей двери; если там стена — с другой стороны, сзади или спереди.
        void StepOut(Transform car, Seat seat)
        {
            float side = seat == Seat.Driver ? -exitSide : exitSide;
            Vector3[] offsets = { new(side, 0f, -0.1f), new(-side, 0f, -0.1f), new(0f, 0f, -exitEnd), new(0f, 0f, exitEnd) };
            Vector3 from = car.position + Vector3.up;

            foreach (Vector3 offset in offsets)
            {
                Vector3 above = car.TransformPoint(offset) + Vector3.up;
                if (Blocked(from, above, car) || !Ground(above, car, out Vector3 feet)) continue;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.5f, 0.35f,
                        ~0, QueryTriggerInteraction.Ignore)) continue;
                Place(feet + Vector3.up * 0.05f, car.eulerAngles.y);
                return;
            }
            Place(car.position + Vector3.up * 1.6f, car.eulerAngles.y);
        }

        bool Blocked(Vector3 from, Vector3 to, Transform car)
        {
            foreach (var hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(car) && !hit.transform.IsChildOf(transform))
                    return true;
            return false;
        }

        bool Ground(Vector3 above, Transform car, out Vector3 point)
        {
            point = default;
            float nearest = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(above, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.transform.IsChildOf(car) || hit.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                point = hit.point;
            }
            return nearest < float.MaxValue;
        }
    }
}
