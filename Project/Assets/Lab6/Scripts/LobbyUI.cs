using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Lab6
{
    /// <summary>
    /// Панель лобі у світовому просторі (World Space Canvas) перед гравцем:
    /// поля «Адреса», «Порт», «Кімната», «Ім'я» і кнопки «Створити кімнату (Host)», «Приєднатися (Join)», «Вийти».
    /// Кнопки натискаються XR-променем контролера або мишею. Дублюючі клавіші: F1 — Host, F2 — Join, F3 — вийти.
    /// </summary>
    public class LobbyUI : MonoBehaviour
    {
        public InputField addressField;
        public InputField portField;
        public InputField roomField;
        public InputField nameField;
        public Button hostButton;
        public Button joinButton;
        public Button leaveButton;
        public Text statusText;

        private NetworkSessionManager Session => NetworkSessionManager.Instance;

        private void Start()
        {
            if (Session != null)
            {
                addressField.text = Session.address;
                portField.text = Session.port.ToString();
                roomField.text = Session.roomName;
                nameField.text = Session.playerName;
            }

            hostButton.onClick.AddListener(OnHostClicked);
            joinButton.onClick.AddListener(OnJoinClicked);
            leaveButton.onClick.AddListener(OnLeaveClicked);
        }

        private void OnDestroy()
        {
            hostButton.onClick.RemoveListener(OnHostClicked);
            joinButton.onClick.RemoveListener(OnJoinClicked);
            leaveButton.onClick.RemoveListener(OnLeaveClicked);
        }

        public void OnHostClicked()
        {
            if (ApplyFields())
                Session.StartHost();
        }

        public void OnJoinClicked()
        {
            if (ApplyFields())
                Session.StartClient();
        }

        public void OnLeaveClicked()
        {
            if (Session != null)
                Session.Leave();
        }

        /// <summary>Переносить значення з полів у NetworkSessionManager (некоректний порт лишається старим).</summary>
        private bool ApplyFields()
        {
            if (Session == null)
                return false;

            Session.address = string.IsNullOrWhiteSpace(addressField.text) ? Lab6LaunchArgs.DefaultAddress : addressField.text.Trim();
            if (ushort.TryParse(portField.text, out ushort port) && port > 0)
                Session.port = port;
            Session.roomName = string.IsNullOrWhiteSpace(roomField.text) ? Lab6LaunchArgs.DefaultRoom : roomField.text.Trim();
            Session.playerName = nameField.text.Trim();
            return true;
        }

        private void Update()
        {
            if (Session == null)
                return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f1Key.wasPressedThisFrame) OnHostClicked();
                if (keyboard.f2Key.wasPressedThisFrame) OnJoinClicked();
                if (keyboard.f3Key.wasPressedThisFrame) OnLeaveClicked();
            }

            bool running = Session.IsRunning;
            hostButton.interactable = !running;
            joinButton.interactable = !running;
            leaveButton.interactable = running;
            statusText.text = Session.DescribeStatus();
        }
    }
}
