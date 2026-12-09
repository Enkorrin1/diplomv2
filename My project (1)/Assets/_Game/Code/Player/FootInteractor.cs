using System.Collections.Generic;
using Game.Items;
using Game.Net;
using Game.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>
    /// Только у своего игрока: на что он смотрит, что можно сделать и по каким клавишам.
    /// Мир не меняет, лишь отправляет команды.
    /// </summary>
    [RequireComponent(typeof(PlayerAvatar), typeof(PlayerCommands), typeof(PlayerWork))]
    public class FootInteractor : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] float reach = 2.6f;

        PlayerAvatar avatar;
        PlayerCommands commands;
        PlayerWork work;
        InputAction interact, drop, throwItem, cycle, flip;
        // Начатая работа: пока клавишу держат и цель та же, повторно хост не просим.
        (WorkKind mode, CarZoneKind zone, int wheel, ulong item)? requested;
        PlayerHealth health;
        bool wanted;
        readonly InputAction[] slots = new InputAction[ItemRules.Pockets];
        bool wasOnFoot;
        float footSince;

        /// <summary>Подсказка под прицелом.</summary>
        public string Prompt { get; private set; } = "";

        /// <summary>Выбранный карман или -1.</summary>
        public int Selected { get; private set; } = -1;

        public void Configure(InputActionAsset newActions) => actions = newActions;

        /// <summary>Карточка сравнения детали, когда на неё смотрят или несут.</summary>
        public string Card { get; private set; } = "";

        void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();
            commands = GetComponent<PlayerCommands>();
            work = GetComponent<PlayerWork>();
            health = GetComponent<PlayerHealth>();
            var map = actions.FindActionMap("Foot", true);
            interact = map.FindAction("Interact", true);
            drop = map.FindAction("Drop", true);
            throwItem = map.FindAction("Throw", true);
            cycle = map.FindAction("Cycle", true);
            flip = map.FindAction("Flip", true);
            for (int i = 0; i < slots.Length; i++) slots[i] = map.FindAction($"Slot{i + 1}", true);
        }

        public WorldItem InHands() => Held(ItemPlace.Hands, 0);

        public WorldItem InPocket(int index) => Held(ItemPlace.Pocket, index);

        WorldItem Held(ItemPlace place, int index)
        {
            foreach (var item in WorldItem.All)
                if (item.Slot.place == place && item.Slot.holder == avatar.OwnerClientId && item.Slot.index == index)
                    return item;
            return null;
        }

        /// <summary>Вещь, с которой сейчас действуют: крупная в руках или из выбранного кармана.</summary>
        public WorldItem Active()
        {
            var hands = InHands();
            if (hands != null) return hands;
            return Selected >= 0 ? InPocket(Selected) : null;
        }

        void Update()
        {
            if (!avatar.IsSpawned || !avatar.IsOwner) return;
            var cargo = CargoHold.Current;
            if (cargo != null) cargo.ClearMark();
            Prompt = "";
            Card = "";

            if (avatar.OnFoot != wasOnFoot)
            {
                wasOnFoot = avatar.OnFoot;
                footSince = Time.time;
            }
            if (!avatar.OnFoot)
            {
                requested = null;
                return;
            }

            // Нажатие, которым вышли из машины, не должно тут же посадить обратно.
            bool control = health.IsAlive && Cursor.lockState == CursorLockMode.Locked && Time.time - footSince > 0.3f;
            if (control) SelectPocket();

            wanted = false;
            Look(control && interact.WasPressedThisFrame(), control && interact.IsPressed());
            LookAtFlipped(control && flip.IsPressed());
            OfferHeal(control && interact.IsPressed());
            if (!wanted && requested != null)
            {
                requested = null;
                work.Stop();
            }
            if (work.Current != WorkKind.None) Prompt = $"{Prompt}   {Mathf.RoundToInt(work.Progress * 100f)}%";

            var active = Active();
            if (!control || active == null) return;
            bool thrown = throwItem.WasPressedThisFrame();
            if (thrown || drop.WasPressedThisFrame())
                commands.Release(active, avatar.Head.position, avatar.Head.forward, thrown);
        }

        void SelectPocket()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].WasPressedThisFrame())
                    Selected = Selected == i ? -1 : i;

            float scroll = cycle.ReadValue<float>();
            if (Mathf.Abs(scroll) < 0.01f) return;
            int count = slots.Length + 1;
            Selected = (Selected + 1 + (scroll > 0f ? count - 1 : 1)) % count - 1;
        }

        void Look(bool pressed, bool held)
        {
            FindTarget(out WorldItem item, out CarZone zone, out Fixture fixture);

            var carried = Active();
            if (carried != null && carried.Definition.part != null) Card = Compare(carried);

            if (item != null)
            {
                LookAtItem(item, pressed);
                return;
            }
            // С деталью в руках смотрят на машину целиком: куда встанет, знает сама деталь.
            if (zone != null && zone.kind != CarZoneKind.Trunk && carried != null && carried.Definition.part != null
                && Fixture.ForParts != null)
                fixture = Fixture.ForParts;
            if (fixture != null)
            {
                LookAtFixture(fixture, held);
                return;
            }
            if (zone == null) return;

            switch (zone.kind)
            {
                case CarZoneKind.Trunk:
                    LookAtTrunk(pressed);
                    break;
                case CarZoneKind.DriverDoor:
                    LookAtDoor(Seat.Driver, pressed);
                    break;
                case CarZoneKind.NavigatorDoor:
                    LookAtDoor(Seat.Navigator, pressed);
                    break;
                case CarZoneKind.Hood:
                    LookAtHood(pressed);
                    break;
                default:
                    LookAtPart(zone, held);
                    break;
            }
        }

        void LookAtFixture(Fixture fixture, bool held)
        {
            var active = Active();
            string text = fixture.Describe(new UseContext(avatar.OwnerClientId, active), out float time);
            Prompt = time > 0f ? $"[E] держать: {text}" : text;
            if (held && time > 0f)
                Request((WorkKind.Use, CarZoneKind.Hood, fixture.Id, active != null ? active.NetworkObjectId : PlayerWork.NoItem));
        }

        // Что стоит сейчас и что станет.
        static string Compare(WorldItem item)
        {
            var part = item.Definition.part;
            var car = CarSystems.Current;
            var installed = car != null ? car.Installed(part.slot) : null;
            string now = installed != null ? installed.title : "ничего";
            string text = $"{part.title}\nСейчас: {now}";
            if (!string.IsNullOrEmpty(part.plus)) text += $"\n+ {part.plus}";
            if (!string.IsNullOrEmpty(part.minus)) text += $"\n− {part.minus}";
            return item.Unpaid ? $"{text}\nЦена {part.price} монет, платить после установки" : text + "\nСвоя";
        }

        void LookAtHood(bool pressed)
        {
            var car = CarSystems.Current;
            if (car == null) return;
            Prompt = car.State.hoodOpen ? "[E] Закрыть капот" : "[E] Открыть капот";
            if (pressed) work.ToggleHood();
        }

        void LookAtPart(CarZone zone, bool held)
        {
            var car = CarSystems.Current;
            if (car == null) return;

            var active = Active();
            var use = active != null ? active.Definition.use : ItemUse.None;
            var found = CarWork.Find(car.State, car.Config, zone.kind, zone.index, use,
                PlayerWork.HasWrench(avatar.OwnerClientId));

            if (found.kind == WorkKind.None)
            {
                Prompt = found.hint;
                return;
            }
            if (found.IsContinuous && active.Amount <= 0f)
            {
                Prompt = $"{found.hint} · {active.Title}";
                return;
            }

            Prompt = $"[E] держать: {found.label} · {found.hint}";
            // Конкретный вид работы выбирает хост, здесь важна только цель.
            if (held) Request((WorkKind.None, zone.kind, zone.index, active != null ? active.NetworkObjectId : PlayerWork.NoItem));
        }

        void LookAtFlipped(bool held)
        {
            var car = CarSystems.Current;
            if (car == null || !car.IsFlipped || Vector3.Distance(transform.position, car.transform.position) > 4.5f) return;
            Prompt = "[T] держать: поставить машину на колёса";
            if (held) Request((WorkKind.Flip, CarZoneKind.Hood, 0, PlayerWork.NoItem));
        }

        // Аптечкой лечатся, когда под прицелом нет ничего другого.
        void OfferHeal(bool held)
        {
            var active = Active();
            if (Prompt.Length > 0 || active == null || active.Definition.use != ItemUse.MedKit || !health.IsHurt) return;
            Prompt = "[E] держать: перевязаться";
            if (held) Request((WorkKind.Heal, CarZoneKind.Hood, 0, active.NetworkObjectId));
        }

        void Request((WorkKind mode, CarZoneKind zone, int wheel, ulong item) target)
        {
            wanted = true;
            if (requested == target) return;
            requested = target;
            if (target.mode == WorkKind.Flip) work.BeginFlip();
            else if (target.mode == WorkKind.Use) work.BeginUse(target.wheel, target.item);
            else if (target.mode == WorkKind.Heal) work.BeginHeal(target.item);
            else work.Begin(target.zone, target.wheel, target.item);
        }

        void LookAtItem(WorldItem item, bool pressed)
        {
            string title = item.Title;
            if (item.Definition.part != null) Card = Compare(item);
            if (!ItemRules.TryTake(WorldItem.Records(), item.Record, avatar.OwnerClientId, out _))
            {
                Prompt = item.Definition.large ? $"{title}: руки заняты" : $"{title}: карманы полны";
                return;
            }
            Prompt = $"[E] Взять: {title}";
            if (item.Unpaid && item.Definition.part == null)
            {
                int price = item.Definition.BuyPrice;
                Prompt = Wallet.Current != null && Wallet.Current.CanPay(price)
                    ? $"[E] Взять: {title} — {price} монет, оплата за чертой лавки"
                    : $"[E] Взять: {title} — {price} монет, вынести не на что";
            }
            if (pressed) commands.Take(item);
        }

        void LookAtTrunk(bool pressed)
        {
            var cargo = CargoHold.Current;
            if (cargo == null) return;

            if (!cargo.IsOpen)
            {
                Prompt = "[E] Открыть багажник";
                if (pressed) commands.ToggleTrunk();
                return;
            }

            var active = Active();
            if (active == null)
            {
                Prompt = "[E] Закрыть багажник";
                if (pressed) commands.ToggleTrunk();
                return;
            }

            if (!ItemRules.TryFindCell(WorldItem.Records(), active.Record, cargo.Columns, cargo.Rows, out var slot))
            {
                Prompt = $"Нет места: {active.Title}";
                return;
            }
            cargo.Mark(active.Definition, slot.index);
            Prompt = $"[E] Положить: {active.Title}";
            if (pressed) commands.Stow(active);
        }

        void LookAtDoor(Seat seat, bool pressed)
        {
            var crew = CarCrew.Current;
            if (crew == null) return;

            var seats = crew.Seats;
            ulong occupant = seat == Seat.Driver ? seats.driver : seats.navigator;
            if (occupant != SeatMap.Empty) Prompt = "Место занято";
            else if (InHands() != null) Prompt = "Сначала уберите крупную вещь";
            else
            {
                Prompt = seat == Seat.Driver ? "[E] Сесть за руль" : "[E] Сесть штурманом";
                if (pressed) commands.Enter(seat);
            }
        }

        static int Priority(CarZoneKind kind) =>
            kind == CarZoneKind.Hood ? 0 : kind is CarZoneKind.Engine or CarZoneKind.Trunk ? 1 : 2;

        // Вещь важнее зоны машины; стены и предметы окружения закрывают обзор,
        // а кузов — нет, иначе до багажника и дверей не дотянуться.
        void FindTarget(out WorldItem item, out CarZone zone, out Fixture fixture)
        {
            item = null;
            zone = null;
            fixture = null;
            Transform head = avatar.Head;
            var hits = new List<RaycastHit>(Physics.RaycastAll(head.position, head.forward, reach, ~0, QueryTriggerInteraction.Collide));
            hits.Sort((a, b) => a.distance.CompareTo(b.distance));
            var cargo = CargoHold.Current;

            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;

                var found = hit.collider.GetComponentInParent<WorldItem>();
                if (found != null)
                {
                    if (found.Slot.place == ItemPlace.Trunk && (cargo == null || !cargo.IsOpen)) continue;
                    item = found;
                    return;
                }

                if (hit.collider.TryGetComponent(out CarZone carZone))
                {
                    var systems = CarSystems.Current;
                    if (carZone.UnderHood && (systems == null || !systems.State.hoodOpen)) continue;
                    // Мелкий узел важнее большой зоны, внутри которой он лежит.
                    if (zone == null || Priority(carZone.kind) > Priority(zone.kind)) zone = carZone;
                    continue;
                }

                var touched = hit.collider.GetComponentInParent<Fixture>();
                if (touched != null)
                {
                    if (zone == null) fixture = touched;
                    return;
                }

                if (!hit.collider.isTrigger && hit.collider.GetComponentInParent<CarController>() == null) return;
            }
        }
    }
}
