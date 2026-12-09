using System;
using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Net
{
    /// <summary>Создание и подключение по IP. Не больше двух участников.</summary>
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public class GameSession : MonoBehaviour
    {
        public const int MaxPlayers = 2;

        [SerializeField] ushort port = 7777;

        NetworkManager network;
        UnityTransport transport;

        enum Mode { None, Solo, Host, Join }

        // Переживают перезагрузку сцены: как начать заново.
        static Mode next;
        static bool reloaded;
        static Mode mode;
        static string joinAddress;

        public static GameSession Current { get; private set; }

        public event Action<string> StatusChanged;

        public bool IsRunning => network != null && network.IsListening;
        public ushort Port => port;

        void Awake()
        {
            Current = this;
            network = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            network.NetworkConfig.ConnectionApproval = true;
        }

        void Start()
        {
            network.ConnectionApprovalCallback = Approve;
            network.OnClientConnectedCallback += OnConnected;
            network.OnClientDisconnectCallback += OnDisconnected;
            if (!reloaded) ApplyCommandLine();
            else if (next != Mode.None) StartCoroutine(Resume());
        }

        /// <summary>Начать участок заново тем же составом.</summary>
        public void Restart() => StartCoroutine(Reload(mode));

        public void ReturnToMenu() => StartCoroutine(Reload(Mode.None));

        IEnumerator Reload(Mode then)
        {
            next = then;
            reloaded = true;
            Time.timeScale = 1f;
            // Очередь сообщений не сбрасывается: клиент успеет получить команду от хоста.
            if (IsRunning) network.Shutdown();
            yield return null;
            while (network.ShutdownInProgress) yield return null;

            string scene = SceneManager.GetActiveScene().name;
            Destroy(gameObject);
            SceneManager.LoadScene(scene);
        }

        IEnumerator Resume()
        {
            yield return null;
            Mode resume = next;
            next = Mode.None;
            if (resume == Mode.Solo) StartSolo();
            else if (resume == Mode.Host) Host();
            else
            {
                // Клиенту нужно дождаться, пока хост поднимется снова.
                yield return new WaitForSecondsRealtime(2.5f);
                Join(joinAddress);
            }
        }

        void OnDestroy()
        {
            if (network == null) return;
            network.OnClientConnectedCallback -= OnConnected;
            network.OnClientDisconnectCallback -= OnDisconnected;
        }

        public void StartSolo()
        {
            if (!IsRunning) mode = Mode.Solo;
            StartHost("127.0.0.1", "Одиночная поездка");
        }

        public void Host()
        {
            if (!IsRunning) mode = Mode.Host;
            StartHost("0.0.0.0", $"Игра создана, порт {port}");
        }

        public void Join(string address)
        {
            if (IsRunning) return;
            address = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            mode = Mode.Join;
            joinAddress = address;
            transport.SetConnectionData(address, port);
            Report(network.StartClient() ? $"Подключение к {address}…" : "Не удалось начать подключение");
        }

        public void Leave()
        {
            if (!IsRunning) return;
            network.Shutdown();
            Report("Сессия завершена");
        }

        void StartHost(string listenAddress, string message)
        {
            if (IsRunning) return;
            transport.SetConnectionData("127.0.0.1", port, listenAddress);
            Report(network.StartHost() ? message : "Не удалось создать игру: порт занят?");
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool hasRoom = network.ConnectedClientsIds.Count < MaxPlayers;
            response.Approved = hasRoom;
            response.CreatePlayerObject = network.NetworkConfig.PlayerPrefab != null;
            if (!hasRoom) response.Reason = "Экипаж уже полон";
        }

        void OnConnected(ulong client)
        {
            if (client != network.LocalClientId) Report("Второй игрок подключился");
            else if (!network.IsServer) Report("Подключено");
        }

        void OnDisconnected(ulong client)
        {
            if (network.IsServer)
            {
                // При завершении сессии хост получает и собственное отключение.
                if (client != network.LocalClientId) Report("Второй игрок отключился");
            }
            else
            {
                // Своя причина отказа — по-русски; служебные сообщения транспорта начинаются с «[».
                string reason = network.DisconnectReason;
                Report(string.IsNullOrEmpty(reason) || reason.StartsWith("[") ? "Соединение потеряно" : reason);
            }
        }

        void Report(string message)
        {
            Debug.Log($"[Сессия] {message}");
            StatusChanged?.Invoke(message);
        }

        // Для проверки двух экземпляров: Game.exe -host  |  Game.exe -join 192.168.0.5
        void ApplyCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-host") Host();
                else if (args[i] == "-join") Join(i + 1 < args.Length ? args[i + 1] : null);
            }
        }
    }
}
