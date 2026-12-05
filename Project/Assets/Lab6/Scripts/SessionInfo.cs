using Unity.Collections;
using Unity.Netcode;

namespace Lab6
{
    /// <summary>
    /// Спільна інформація про кімнату, яку бачать усі: назва і кількість гравців.
    /// Значення пише лише сервер (NetworkVariable з правом запису Server), клієнти отримують їх автоматично.
    /// Стоїть на окремому мережевому об'єкті у сцені (in-scene placed NetworkObject).
    /// </summary>
    public class SessionInfo : NetworkBehaviour
    {
        public static SessionInfo Instance { get; private set; }

        public readonly NetworkVariable<FixedString64Bytes> RoomName = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> PlayerCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer && NetworkSessionManager.Instance != null)
                RoomName.Value = new FixedString64Bytes(Lab6Rules.ClampName(NetworkSessionManager.Instance.roomName, 60));

            RoomName.OnValueChanged += OnRoomChanged;
            if (!IsServer)
                Lab6Log.Info("room name from server: '" + RoomName.Value + "'");
        }

        public override void OnNetworkDespawn()
        {
            RoomName.OnValueChanged -= OnRoomChanged;
            if (Instance == this)
                Instance = null;
        }

        private void OnRoomChanged(FixedString64Bytes previous, FixedString64Bytes current)
        {
            Lab6Log.Info("room name: '" + current + "'");
        }

        private void Update()
        {
            // Сервер оновлює лічильник гравців, коли хтось зайшов або вийшов.
            if (IsSpawned && IsServer)
            {
                int count = NetworkManager.ConnectedClientsIds.Count;
                if (PlayerCount.Value != count)
                    PlayerCount.Value = count;
            }
        }
    }
}
