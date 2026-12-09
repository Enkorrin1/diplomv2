using Game.Items;
using Game.Journey;
using Game.Player;
using Game.Station;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Кошелёк, ход работ на СТО, карточка детали и разбор поездки на карте.</summary>
    public class StationHud : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] TMP_Text wallet;
        [SerializeField] TMP_Text work;
        [SerializeField] TMP_Text card;

        [Header("Разбор поездки")]
        [SerializeField] GameObject panel;
        [SerializeField] RectTransform map;
        [SerializeField] TMP_Text notes;
        [Tooltip("Заготовленные точки дорог, пути и отметки.")]
        [SerializeField] Image[] roadDots;
        [SerializeField] Image[] pathDots;
        [SerializeField] Image[] markDots;

        static readonly Color[] MarkColors =
        {
            new(0.85f, 0.85f, 0.8f), new(1f, 0.5f, 0.2f), new(0.9f, 0.25f, 0.2f), new(0.95f, 0.85f, 0.3f), new(0.45f, 0.9f, 0.45f)
        };

        InputAction toggle;
        int seen;
        Rect world;
        float scale;

        public void Configure(InputActionAsset newActions, TMP_Text walletText, TMP_Text workText, TMP_Text cardText,
            GameObject newPanel, RectTransform newMap, TMP_Text notesText, Image[] roads, Image[] path, Image[] marks)
        {
            actions = newActions;
            wallet = walletText;
            work = workText;
            card = cardText;
            panel = newPanel;
            map = newMap;
            notes = notesText;
            roadDots = roads;
            pathDots = path;
            markDots = marks;
        }

        void Awake()
        {
            toggle = actions.FindActionMap("Menu", true).FindAction("Report", true);
            panel.SetActive(false);
        }

        void OnEnable() => toggle.Enable();
        void OnDisable() => toggle.Disable();

        void Update()
        {
            var station = Expedition.Current;
            var avatar = PlayerAvatar.Local;
            if (station == null || !station.IsSpawned || avatar == null)
            {
                wallet.text = work.text = card.text = "";
                panel.SetActive(false);
                seen = 0;
                return;
            }

            // На ходу деньги не нужны, лишнего на экране нет.
            bool showWallet = avatar.OnFoot || station.IsHome;
            wallet.text = showWallet && Wallet.Current != null ? $"Монеты: {Wallet.Current.Coins}" : "";
            work.text = station.Stage == StationStage.Filtering
                ? $"Ворота закрыты. Фильтрация: {Mathf.CeilToInt(station.FilteringLeft)} с"
                : station.RepairLeft > 0f ? $"Ремонт: {Mathf.CeilToInt(station.RepairLeft)} с" : "";
            card.text = avatar.GetComponent<FootInteractor>().Card;

            if (station.Reports != seen)
            {
                seen = station.Reports;
                if (station.Report != null) Show(station.Report);
            }
            else if (toggle.WasPressedThisFrame() && station.Report != null)
            {
                panel.SetActive(!panel.activeSelf);
            }
            // С открытыми воротами разбор уже не нужен.
            if (station.Stage == StationStage.Away) panel.SetActive(false);
        }

        void Show(Debrief report)
        {
            panel.SetActive(true);
            notes.text = report.notes.Length > 0 ? report.notes : "Доехали без происшествий.";

            var storm = Storm.Current;
            Fit(storm.Route);
            int used = Draw(roadDots, 0, storm.Route, 2.5f);
            if (storm.Branch != null) used = Draw(roadDots, used, storm.Branch, 2.5f);
            Hide(roadDots, used);

            int count = Mathf.Min(report.path.Length, pathDots.Length);
            for (int i = 0; i < count; i++)
                Place(pathDots[i], report.path[i * report.path.Length / count]);
            Hide(pathDots, count);

            int marks = Mathf.Min(report.marks.Length, markDots.Length);
            for (int i = 0; i < marks; i++)
            {
                Place(markDots[i], report.marks[i]);
                // Отметки из одного места разъезжаются, чтобы номера читались.
                for (int other = 0; other < i; other++)
                    if (Vector2.Distance(markDots[i].rectTransform.anchoredPosition,
                            markDots[other].rectTransform.anchoredPosition) < 30f)
                    {
                        markDots[i].rectTransform.anchoredPosition =
                            markDots[other].rectTransform.anchoredPosition + new Vector2(34f, 0f);
                        other = -1;
                    }
                markDots[i].color = MarkColors[report.kinds[i]];
                markDots[i].GetComponentInChildren<TMP_Text>().text = (i + 1).ToString();
            }
            Hide(markDots, marks);
        }

        // Вписать трассу в рамку карты без искажения.
        void Fit(Vector3[] route)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = -min;
            foreach (var point in route)
            {
                var flat = new Vector2(point.x, point.z);
                min = Vector2.Min(min, flat);
                max = Vector2.Max(max, flat);
            }
            world = new Rect(min, max - min);
            Vector2 size = map.rect.size - new Vector2(30f, 30f);
            scale = Mathf.Min(size.x / world.width, size.y / world.height);
        }

        // Дорогу рисуем чаще, чем стоят её опорные точки.
        int Draw(Image[] dots, int from, Vector3[] line, float step)
        {
            float length = RouteMath.Length(line);
            for (float mark = 0f; mark <= length && from < dots.Length; mark += step * 2f)
            {
                Vector3 point = RouteMath.PointAt(line, mark, out _);
                Place(dots[from++], new Vector2(point.x, point.z));
            }
            return from;
        }

        void Place(Image dot, Vector2 at)
        {
            dot.gameObject.SetActive(true);
            dot.rectTransform.anchoredPosition = (at - world.center) * scale;
        }

        static void Hide(Image[] dots, int from)
        {
            for (int i = from; i < dots.Length; i++) dots[i].gameObject.SetActive(false);
        }
    }
}
