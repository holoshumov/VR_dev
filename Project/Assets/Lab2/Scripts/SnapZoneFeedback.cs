using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab2
{
    /// <summary>
    /// Візуальний відгук зони точного розміщення (Socket Interactor / Snap Zone) на верстаку.
    /// Скрипт підписується на події сокета і фарбує плитку-індикатор:
    /// жовтий — зона порожня, синій — над зоною тримають деталь, зелений — деталь зафіксована.
    /// </summary>
    public class SnapZoneFeedback : MonoBehaviour
    {
        [Tooltip("Сокет, на події якого реагуємо. Якщо порожньо — береться з цього ж об'єкта.")]
        public XRSocketInteractor socket;

        [Tooltip("Плитка-індикатор, яку перефарбовуємо.")]
        public Renderer indicator;

        public Color emptyColor = new Color(1.00f, 0.80f, 0.10f);    // жовтий
        public Color hoverColor = new Color(0.20f, 0.60f, 1.00f);    // синій
        public Color occupiedColor = new Color(0.20f, 0.85f, 0.30f); // зелений

        /// <summary>Чи стоїть зараз деталь у сокеті.</summary>
        public bool IsOccupied { get; private set; }

        /// <summary>Скільки разів деталь фіксували в сокеті (для тестів і статистики).</summary>
        public int SnapCount { get; private set; }

        /// <summary>Ім'я деталі, що зараз стоїть у сокеті ("" — порожньо).</summary>
        public string SnappedObjectName { get; private set; } = "";

        /// <summary>Поточний колір індикатора.</summary>
        public Color CurrentColor { get; private set; }

        private MaterialPropertyBlock block;

        private void Awake()
        {
            if (socket == null)
                socket = GetComponent<XRSocketInteractor>();

            block = new MaterialPropertyBlock();
            SetColor(emptyColor);
        }

        // Підписуємося на події в OnEnable і відписуємося в OnDisable,
        // щоб вимкнений об'єкт не отримував подій.
        private void OnEnable()
        {
            if (socket == null)
            {
                Debug.LogError("[Lab2] SnapZoneFeedback: не задано XRSocketInteractor", this);
                return;
            }

            socket.hoverEntered.AddListener(OnHoverEntered);
            socket.hoverExited.AddListener(OnHoverExited);
            socket.selectEntered.AddListener(OnSelectEntered);
            socket.selectExited.AddListener(OnSelectExited);
        }

        private void OnDisable()
        {
            if (socket == null)
                return;

            socket.hoverEntered.RemoveListener(OnHoverEntered);
            socket.hoverExited.RemoveListener(OnHoverExited);
            socket.selectEntered.RemoveListener(OnSelectEntered);
            socket.selectExited.RemoveListener(OnSelectExited);
        }

        // Hover — деталь увійшла в тригер сокета, але ще не зафіксована.
        private void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (!IsOccupied)
                SetColor(hoverColor);
        }

        private void OnHoverExited(HoverExitEventArgs args)
        {
            if (!IsOccupied)
                SetColor(emptyColor);
        }

        // Select — сокет «захопив» деталь: вона примагнітилася до точки кріплення.
        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            IsOccupied = true;
            SnapCount++;
            SnappedObjectName = args.interactableObject.transform.name;
            SetColor(occupiedColor);
            Debug.Log("[Lab2] Деталь встановлено в зону: " + SnappedObjectName);
        }

        // Деталь забрали з сокета рукою.
        private void OnSelectExited(SelectExitEventArgs args)
        {
            IsOccupied = false;
            SnappedObjectName = "";
            // Якщо деталь ще всередині тригера — показуємо «наведення», інакше — порожню зону.
            SetColor(socket.hasHover ? hoverColor : emptyColor);
            Debug.Log("[Lab2] Деталь знято із зони: " + args.interactableObject.transform.name);
        }

        /// <summary>Фарбує індикатор через MaterialPropertyBlock (матеріал-ассет не змінюється).</summary>
        private void SetColor(Color color)
        {
            CurrentColor = color;
            if (indicator == null)
                return;

            indicator.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color); // колір у шейдері URP Lit
            indicator.SetPropertyBlock(block);
        }
    }
}
