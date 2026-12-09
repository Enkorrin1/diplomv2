using Game.Journey;
using Game.Net;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Временное меню этапа 1: одному, создать, подключиться. Esc открывает и закрывает.</summary>
    public class SessionMenu : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] InputActionAsset actions;
        [SerializeField] GameObject panel;
        [SerializeField] Button soloButton;
        [SerializeField] Button hostButton;
        [SerializeField] Button joinButton;
        [SerializeField] Button leaveButton;
        [SerializeField] TMP_InputField addressField;
        [SerializeField] TMP_Text status;

        InputAction menu;
        bool open = true;
        bool wasRunning;

        public void Configure(GameSession newSession, InputActionAsset newActions, GameObject newPanel,
            Button solo, Button host, Button join, Button leave, TMP_InputField address, TMP_Text statusText)
        {
            session = newSession;
            actions = newActions;
            panel = newPanel;
            soloButton = solo;
            hostButton = host;
            joinButton = join;
            leaveButton = leave;
            addressField = address;
            status = statusText;
        }

        void Awake()
        {
            menu = actions.FindActionMap("Menu", true).FindAction("Toggle", true);
            soloButton.onClick.AddListener(session.StartSolo);
            hostButton.onClick.AddListener(session.Host);
            joinButton.onClick.AddListener(() => session.Join(addressField.text));
            leaveButton.onClick.AddListener(session.Leave);
        }

        void OnEnable()
        {
            session.StatusChanged += ShowStatus;
            menu.Enable();
        }

        void OnDisable()
        {
            session.StatusChanged -= ShowStatus;
            menu.Disable();
        }

        void ShowStatus(string message) => status.text = message;

        void Update()
        {
            bool running = session.IsRunning;
            if (running != wasRunning)
            {
                open = !running;
                wasRunning = running;
            }
            else if (running && menu.WasPressedThisFrame())
            {
                open = !open;
            }

            // Экран конца выезда занимает место меню.
            bool over = running && Storm.Current != null && Storm.Current.IsSpawned && Storm.Current.IsOver;
            if (over) open = false;

            panel.SetActive(open);
            soloButton.interactable = hostButton.interactable = joinButton.interactable = !running;
            leaveButton.interactable = running;
            Cursor.lockState = open || over ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open || over;

            // Пауза останавливает игру только в одиночной поездке.
            var network = NetworkManager.Singleton;
            bool alone = running && network.IsServer && network.ConnectedClientsIds.Count == 1;
            Time.timeScale = open && alone ? 0f : 1f;
        }
    }
}
