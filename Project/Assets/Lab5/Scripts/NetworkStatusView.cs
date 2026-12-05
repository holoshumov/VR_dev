using UnityEngine;
using UnityEngine.UI;

namespace Lab5
{
    /// <summary>
    /// Індикатор мережевого статусу на World Space Canvas: кольорова «лампочка», заголовок і повідомлення.
    /// Сірий — очікування, жовтий (блимає) — завантаження, зелений — успіх, червоний — помилка (+ кнопка «Повторити»).
    /// Сам нічого не завантажує — лише показує стан моделі <see cref="NetworkStatus"/>.
    /// </summary>
    public class NetworkStatusView : MonoBehaviour
    {
        public Image indicator;
        public Text titleText;
        public Text messageText;
        [Tooltip("Показується лише в стані Error")]
        public Button retryButton;

        public Color idleColor = new Color(0.45f, 0.48f, 0.55f);
        public Color loadingColor = new Color(1.00f, 0.75f, 0.10f);
        public Color successColor = new Color(0.20f, 0.75f, 0.35f);
        public Color errorColor = new Color(0.90f, 0.22f, 0.20f);

        private NetworkStatus status;

        public NetworkStatus Status => status;

        /// <summary>Підписатися на модель (попередню підписку буде знято).</summary>
        public void Bind(NetworkStatus model)
        {
            if (status != null)
                status.Changed -= Render;
            status = model;
            if (status != null)
                status.Changed += Render;
            Render(status);
        }

        private void OnDestroy()
        {
            if (status != null)
                status.Changed -= Render;
        }

        public Color ColorFor(NetworkState state)
        {
            switch (state)
            {
                case NetworkState.Loading: return loadingColor;
                case NetworkState.Success: return successColor;
                case NetworkState.Error: return errorColor;
                default: return idleColor;
            }
        }

        public void Render(NetworkStatus model)
        {
            NetworkState state = model != null ? model.State : NetworkState.Idle;
            Color color = ColorFor(state);

            if (indicator != null)
                indicator.color = color;
            if (titleText != null)
            {
                titleText.text = NetworkStatus.Title(state, model != null ? model.ErrorKind : ApiErrorKind.None);
                titleText.color = color;
            }
            if (messageText != null)
                messageText.text = model != null ? model.Message : "";
            if (retryButton != null)
                retryButton.gameObject.SetActive(state == NetworkState.Error);
        }

        private void Update()
        {
            // Під час завантаження лампочка «дихає» — видно, що застосунок не завис.
            if (indicator != null && status != null && status.IsLoading)
            {
                Color c = loadingColor;
                c.a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
                indicator.color = c;
            }
        }
    }
}
