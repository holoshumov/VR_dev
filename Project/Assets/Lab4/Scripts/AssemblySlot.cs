using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Lab4
{
    /// <summary>Стан індикатора паза.</summary>
    public enum SlotVisualState { Empty, HoverCorrect, HoverWrong, Installed }

    /// <summary>
    /// Монтажний паз станції: слухає події свого PartSocketInteractor і передає їх станції (AssemblyStation),
    /// а також фарбує кільце-індикатор: жовте — порожньо, синє — піднесли правильну деталь,
    /// червоне — неправильну, зелене зі світінням — деталь зафіксовано.
    /// </summary>
    public class AssemblySlot : MonoBehaviour
    {
        [Tooltip("Ідентифікатор паза, напр. Slot_Shaft.")]
        public string slotId = "Slot";

        public PartSocketInteractor socket;
        public Renderer indicator;
        public AssemblyStation station;

        public Color emptyColor = new Color(1.00f, 0.80f, 0.10f);   // жовтий
        public Color hoverColor = new Color(0.20f, 0.60f, 1.00f);   // синій
        public Color wrongColor = new Color(0.95f, 0.15f, 0.10f);   // червоний
        public Color installedColor = new Color(0.20f, 0.90f, 0.30f); // зелений
        [Tooltip("Яскравість світіння встановленого паза.")]
        public float glowIntensity = 2.5f;

        public SlotVisualState VisualState { get; private set; } = SlotVisualState.Empty;
        public string AcceptedPartId => socket != null ? socket.acceptedPartId : null;

        private MaterialPropertyBlock block;

        private void Awake()
        {
            if (socket == null)
                socket = GetComponent<PartSocketInteractor>();
            SetVisualState(SlotVisualState.Empty);
        }

        private void OnEnable()
        {
            if (socket == null)
                return;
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

        // Деталь піднесли до паза: перевіряємо, чи вона підходить.
        private void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (socket.hasSelection)
                return;

            string partId = AssemblyPart.IdOf(args.interactableObject.transform);
            bool correct = partId == socket.acceptedPartId;
            if (!correct && station != null)
                station.ReportWrongPart(this, partId);   // звук «помилка» + лічильник відхилень
            SetVisualState(correct ? SlotVisualState.HoverCorrect : SlotVisualState.HoverWrong);
        }

        private void OnHoverExited(HoverExitEventArgs args)
        {
            if (!socket.hasSelection)
                SetVisualState(socket.hasHover ? VisualState : SlotVisualState.Empty);
        }

        // Сокет зафіксував деталь (вона точно правильна — інакше CanSelect не пропустив би).
        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            SetVisualState(SlotVisualState.Installed);
            if (station != null)
                station.ReportInstalled(this, AssemblyPart.IdOf(args.interactableObject.transform));
        }

        // Деталь забрали рукою (розбирання).
        private void OnSelectExited(SelectExitEventArgs args)
        {
            SetVisualState(SlotVisualState.Empty);
            if (station != null)
                station.ReportRemoved(this);
        }

        /// <summary>Фарбує індикатор (колір + світіння через MaterialPropertyBlock).</summary>
        public void SetVisualState(SlotVisualState state)
        {
            VisualState = state;
            if (indicator == null)
                return;

            Color color = state == SlotVisualState.Installed ? installedColor
                : state == SlotVisualState.HoverCorrect ? hoverColor
                : state == SlotVisualState.HoverWrong ? wrongColor
                : emptyColor;
            float glow = state == SlotVisualState.Installed ? glowIntensity : state == SlotVisualState.HoverWrong ? 1.5f : 0.3f;

            if (block == null)
                block = new MaterialPropertyBlock();
            indicator.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_EmissionColor", color * glow);
            indicator.SetPropertyBlock(block);
        }

        public Color CurrentColor => VisualState == SlotVisualState.Installed ? installedColor
            : VisualState == SlotVisualState.HoverCorrect ? hoverColor
            : VisualState == SlotVisualState.HoverWrong ? wrongColor
            : emptyColor;
    }
}
