using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Lab4
{
    /// <summary>
    /// Об'ємна кнопка, яку натискають витягнутим вказівним пальцем (Poke).
    /// На об'єкті: XRSimpleInteractable + XRPokeFilter (дозволяє натискання лише згори вниз по осі −Y)
    /// + XRPokeFollowAffordance (ковпачок «їде» за пальцем). Коли палець втиснув кнопку достатньо глибоко,
    /// XRPokeFilter пропускає Select — тут ловимо selectEntered і викликаємо onPressed.
    /// </summary>
    public class PokeButton : MonoBehaviour
    {
        public XRBaseInteractable interactable;

        [Tooltip("Ковпачок кнопки, що підсвічується під час натискання.")]
        public Renderer cap;
        public Color idleColor = new Color(0.8f, 0.15f, 0.1f);
        public Color pressedColor = new Color(1f, 0.9f, 0.3f);

        [Tooltip("Що робить кнопка (налаштовується в Inspector).")]
        public UnityEvent onPressed = new UnityEvent();

        public int PressCount { get; private set; }
        public bool IsPressed { get; private set; }

        private MaterialPropertyBlock block;

        private void Awake()
        {
            if (interactable == null)
                interactable = GetComponent<XRBaseInteractable>();
            SetCapColor(idleColor);
        }

        private void OnEnable()
        {
            if (interactable == null)
                return;
            interactable.selectEntered.AddListener(OnSelectEntered);
            interactable.selectExited.AddListener(OnSelectExited);
        }

        private void OnDisable()
        {
            if (interactable == null)
                return;
            interactable.selectEntered.RemoveListener(OnSelectEntered);
            interactable.selectExited.RemoveListener(OnSelectExited);
        }

        private void OnSelectEntered(SelectEnterEventArgs args) => Press();

        private void OnSelectExited(SelectExitEventArgs args)
        {
            IsPressed = false;
            SetCapColor(idleColor);
        }

        /// <summary>Натискання кнопки (викликається пальцем через XRI або напряму з тестів).</summary>
        public void Press()
        {
            IsPressed = true;
            PressCount++;
            SetCapColor(pressedColor);
            Debug.Log("[Lab4] Кнопка натиснута: " + name);
            onPressed.Invoke();
        }

        private void SetCapColor(Color color)
        {
            if (cap == null)
                return;
            if (block == null)
                block = new MaterialPropertyBlock();
            cap.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            cap.SetPropertyBlock(block);
        }
    }
}
