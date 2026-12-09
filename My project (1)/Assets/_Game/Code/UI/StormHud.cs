using Game.Journey;
using Game.Net;
using Game.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Отрыв, здоровье, рация и экран конца выезда. Только показывает и шлёт команды кнопок.</summary>
    public class StormHud : MonoBehaviour
    {
        [SerializeField] Radio radio;
        [SerializeField] VehicleCamera vehicleCamera;
        [SerializeField] TMP_Text distance;
        [SerializeField] TMP_Text health;
        [SerializeField] TMP_Text subtitles;
        [SerializeField] GameObject endPanel;
        [SerializeField] TMP_Text endTitle;
        [SerializeField] TMP_Text endReason;
        [SerializeField] Button retryButton;
        [SerializeField] Button menuButton;

        public void Configure(Radio newRadio, VehicleCamera newCamera, TMP_Text distanceText, TMP_Text healthText,
            TMP_Text subtitleText, GameObject panel, TMP_Text title, TMP_Text reason, Button retry, Button menu)
        {
            radio = newRadio;
            vehicleCamera = newCamera;
            distance = distanceText;
            health = healthText;
            subtitles = subtitleText;
            endPanel = panel;
            endTitle = title;
            endReason = reason;
            retryButton = retry;
            menuButton = menu;
        }

        void Awake()
        {
            retryButton.onClick.AddListener(() => Storm.Current?.Restart());
            menuButton.onClick.AddListener(() => GameSession.Current.ReturnToMenu());
            endPanel.SetActive(false);
        }

        void Update()
        {
            var storm = Storm.Current;
            var avatar = PlayerAvatar.Local;
            if (storm == null || !storm.IsSpawned || avatar == null)
            {
                distance.text = health.text = subtitles.text = "";
                endPanel.SetActive(false);
                return;
            }

            subtitles.text = radio.Line;
            ShowDistance(storm, avatar);
            ShowHealth(avatar);
            ShowEnd(storm);
        }

        // Из кабины отрыв читают по прибору; строка нужна пешком и в виде снаружи.
        void ShowDistance(Storm storm, PlayerAvatar avatar)
        {
            bool instrument = !avatar.OnFoot && vehicleCamera.Cockpit;
            float gap = avatar.OnFoot ? storm.Gap(avatar.transform.position) : storm.CarGap;
            distance.text = instrument || storm.IsOver || storm.IsSheltered ? "" : CarRadar.Describe(gap, storm, "   ");
            distance.color = gap < storm.Config.nearAt ? new Color(1f, 0.5f, 0.25f) : new Color(0.93f, 0.88f, 0.74f);
        }

        void ShowHealth(PlayerAvatar avatar)
        {
            var value = avatar.GetComponent<PlayerHealth>();
            bool shown = avatar.OnFoot || value.IsHurt;
            health.text = shown ? $"Здоровье {Mathf.CeilToInt(value.Value)}" : "";
            health.color = value.Value < value.Maximum * 0.35f ? new Color(1f, 0.4f, 0.3f) : new Color(0.93f, 0.88f, 0.74f);
        }

        void ShowEnd(Storm storm)
        {
            endPanel.SetActive(storm.IsOver);
            if (!storm.IsOver) return;

            endTitle.text = "Поражение";
            endReason.text = storm.Phase == RunPhase.Died ? "Буря забрала вас." : "Машина разрушена бурей.";
            bool host = NetworkManager.Singleton.IsServer;
            retryButton.interactable = host;
            retryButton.GetComponentInChildren<TMP_Text>().text = host ? "Повторить выезд" : "Ждём решения хоста";
        }
    }
}
