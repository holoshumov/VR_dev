using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Lab6
{
    /// <summary>
    /// «Лобі» поверх Netcode for GameObjects: створити кімнату (Host), приєднатися (Client) або сервер (Server).
    /// - Клієнт надсилає в ConnectionData назву кімнати та своє ім'я.
    /// - Сервер у ConnectionApprovalCallback пускає лише тих, хто вказав ту саму кімнату, і не більше MaxPlayers.
    /// - Сервер запам'ятовує імена гравців — аватар бере звідти підпис.
    /// - Аргументи командного рядка (-host, -client ip, -port N, ...) дозволяють запускати збірку без UI.
    /// Компонент стоїть на тому ж об'єкті, що й NetworkManager і UnityTransport.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkSessionManager : MonoBehaviour
    {
        public static NetworkSessionManager Instance { get; private set; }

        [Header("Параметри під'єднання (заповнюються з лобі або командного рядка)")]
        public string address = Lab6LaunchArgs.DefaultAddress;
        public ushort port = Lab6LaunchArgs.DefaultPort;
        public string roomName = Lab6LaunchArgs.DefaultRoom;
        public string playerName = "";

        /// <summary>Аргументи командного рядка, з якими запущено гру.</summary>
        public Lab6LaunchArgs LaunchArgs { get; private set; } = new Lab6LaunchArgs();

        /// <summary>Остання подія для рядка стану в лобі.</summary>
        public string LastEvent { get; private set; } = "";

        private NetworkManager network;
        private UnityTransport transport;
        private readonly Dictionary<ulong, string> playerNames = new Dictionary<ulong, string>();

        private void Awake()
        {
            Instance = this;
            Application.runInBackground = true; // дві копії на одному ПК: неактивне вікно теж має працювати

            network = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();

            LaunchArgs = Lab6LaunchArgs.Parse(Environment.GetCommandLineArgs());
            address = LaunchArgs.Address;
            port = LaunchArgs.Port;
            roomName = LaunchArgs.Room;
            playerName = LaunchArgs.PlayerName;
        }

        private void OnEnable()
        {
            network = GetComponent<NetworkManager>();
            network.ConnectionApprovalCallback = ApproveConnection;
            network.OnClientConnectedCallback += OnClientConnected;
            network.OnClientDisconnectCallback += OnClientDisconnected;
            network.OnServerStarted += OnServerStarted;
        }

        private void OnDisable()
        {
            if (network == null)
                return;
            network.ConnectionApprovalCallback = null;
            network.OnClientConnectedCallback -= OnClientConnected;
            network.OnClientDisconnectCallback -= OnClientDisconnected;
            network.OnServerStarted -= OnServerStarted;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            // Режим із командного рядка (у редакторі аргументів немає — користувач натискає кнопку в лобі).
            switch (LaunchArgs.Mode)
            {
                case NetworkMode.Host: StartHost(); break;
                case NetworkMode.Client: StartClient(); break;
                case NetworkMode.Server: StartServer(); break;
            }
        }

        // =====================================================================
        // Кнопки лобі
        // =====================================================================

        public bool IsRunning => network != null && (network.IsServer || network.IsClient);

        public bool StartHost()
        {
            if (IsRunning) return false;
            // Автотест слухає лише 127.0.0.1 (без запиту брандмауера), звичайний хост — усі мережеві карти (LAN).
            Configure(LaunchArgs.AutoTest ? "127.0.0.1" : "0.0.0.0");
            bool ok = network.StartHost();
            SetEvent(ok ? "Створено кімнату «" + roomName + "», порт " + port : "Не вдалося створити кімнату (порт " + port + " зайнятий?)");
            return ok;
        }

        public bool StartClient()
        {
            if (IsRunning) return false;
            Configure(null);
            bool ok = network.StartClient();
            SetEvent(ok ? "Під'єднання до " + address + ":" + port + ", кімната «" + roomName + "»..." : "Помилка запуску клієнта");
            return ok;
        }

        public bool StartServer()
        {
            if (IsRunning) return false;
            Configure("0.0.0.0");
            bool ok = network.StartServer();
            SetEvent(ok ? "Сервер без гравця, кімната «" + roomName + "»" : "Не вдалося запустити сервер");
            return ok;
        }

        public void Leave()
        {
            if (!IsRunning) return;
            network.Shutdown();
            playerNames.Clear();
            SetEvent("Вийшли з кімнати");
        }

        /// <summary>Адреса/порт для транспорту і «квиток» (кімната + ім'я) для сервера.</summary>
        private void Configure(string listenAddress)
        {
            // true — наші значення важливіші за аргументи -ip/-port, які UnityTransport розбирає сам.
            transport.SetConnectionData(true, address, port, listenAddress);
            network.NetworkConfig.ConnectionData = Lab6Rules.EncodePayload(roomName, playerName);
        }

        // =====================================================================
        // Сервер: перевірка під'єднання та імена
        // =====================================================================

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            Lab6Rules.DecodePayload(request.Payload, out string requestedRoom, out string requestedName);
            ulong clientId = request.ClientNetworkId;

            // Сам хост завжди «в кімнаті» — він її створив.
            bool isHostItself = clientId == NetworkManager.ServerClientId;
            string reason = "";
            bool approved = isHostItself ||
                            Lab6Rules.ApproveConnection(roomName, requestedRoom, network.ConnectedClientsIds.Count, out reason);

            response.Approved = approved;
            response.CreatePlayerObject = approved; // аватар (PlayerPrefab) з'явиться автоматично
            response.Reason = reason;

            if (approved)
            {
                string name = string.IsNullOrWhiteSpace(requestedName) ? Lab6Rules.DefaultPlayerName(clientId) : requestedName;
                playerNames[clientId] = Lab6Rules.ClampName(name);
                Lab6Log.Info("approve client=" + clientId + " room='" + requestedRoom + "' name='" + playerNames[clientId] + "'");
            }
            else
            {
                Lab6Log.Warn("reject client=" + clientId + ": " + reason);
            }
        }

        /// <summary>Ім'я гравця (на сервері). Аватар читає його в OnNetworkSpawn.</summary>
        public string GetPlayerName(ulong clientId)
        {
            return playerNames.TryGetValue(clientId, out string name) ? name : Lab6Rules.DefaultPlayerName(clientId);
        }

        // =====================================================================
        // Події мережі
        // =====================================================================

        private void OnServerStarted()
        {
            Lab6Log.Info("server started room='" + roomName + "' port=" + port + " host=" + network.IsHost);
        }

        private void OnClientConnected(ulong clientId)
        {
            if (network.IsServer)
                Lab6Log.Info("client connected id=" + clientId + " connectedClients=" + network.ConnectedClientsIds.Count);

            // Свій гравець: переносимо локальний XR Origin у власну точку появи.
            if (clientId == network.LocalClientId)
            {
                if (!network.IsServer)
                    Lab6Log.Info("connected to host as client id=" + clientId);
                if (LocalXRRig.Instance != null)
                    LocalXRRig.Instance.MoveTo(Lab6Rules.SpawnPosition(clientId));
                SetEvent("У кімнаті, мій номер: " + clientId);
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (network.IsServer)
            {
                playerNames.Remove(clientId);
                Lab6Log.Info("client disconnected id=" + clientId);
            }
            else
            {
                string reason = network.DisconnectReason;
                Lab6Log.Info("disconnected from host" + (string.IsNullOrEmpty(reason) ? "" : ": " + reason));
                SetEvent("Від'єднано" + (string.IsNullOrEmpty(reason) ? "" : ": " + reason));
            }
        }

        private void SetEvent(string text)
        {
            LastEvent = text;
            Lab6Log.Info(text);
        }

        /// <summary>Текст стану для панелі лобі.</summary>
        public string DescribeStatus()
        {
            if (!IsRunning)
                return "Не під'єднано.\n" + LastEvent;

            string role = network.IsHost ? "Хост" : network.IsServer ? "Сервер" : "Клієнт";
            if (!network.IsServer && !network.IsConnectedClient)
                return role + ": під'єднання до " + address + ":" + port + "...";

            SessionInfo info = SessionInfo.Instance;
            string room = info != null ? info.RoomName.Value.ToString() : roomName;
            int players = info != null ? info.PlayerCount.Value : 0;
            return role + " | кімната «" + room + "» | гравців: " + players + "\nМій номер: " + network.LocalClientId +
                   " | " + LastEvent;
        }
    }
}
