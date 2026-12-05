using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Lab4
{
    /// <summary>
    /// Тумблер: кожне натискання пальцем (Poke → Select) перемикає стан Увімк/Вимк.
    /// Важіль нахиляється вперед/назад, лампочка тумблера світиться зеленим, коли увімкнено.
    /// </summary>
    public class PokeToggleSwitch : MonoBehaviour
    {
        public XRBaseInteractable interactable;
        [Tooltip("Важіль тумблера (повертається навколо локальної осі X).")]
        public Transform lever;
        public Renderer stateLamp;
        public float leverAngle = 30f;
        public bool isOn;

        [Tooltip("Новий стан тумблера (налаштовується в Inspector).")]
        public BoolEvent onToggled = new BoolEvent();

        [System.Serializable]
        public class BoolEvent : UnityEvent<bool> { }

        public int ToggleCount { get; private set; }

        private MaterialPropertyBlock block;

        private void Awake()
        {
            if (interactable == null)
                interactable = GetComponent<XRBaseInteractable>();
            ApplyVisual();
        }

        private void OnEnable()
        {
            if (interactable != null)
                interactable.selectEntered.AddListener(OnSelectEntered);
        }

        private void OnDisable()
        {
            if (interactable != null)
                interactable.selectEntered.RemoveListener(OnSelectEntered);
        }

        private void OnSelectEntered(SelectEnterEventArgs args) => Toggle();

        /// <summary>Перемикає стан.</summary>
        public void Toggle() => SetState(!isOn);

        public void SetState(bool on)
        {
            isOn = on;
            ToggleCount++;
            ApplyVisual();
            Debug.Log("[Lab4] Тумблер " + name + ": " + (isOn ? "увімк" : "вимк"));
            onToggled.Invoke(isOn);
        }

        private void ApplyVisual()
        {
            if (lever != null)
                lever.localRotation = Quaternion.Euler(isOn ? -leverAngle : leverAngle, 0f, 0f);

            if (stateLamp != null)
            {
                if (block == null)
                    block = new MaterialPropertyBlock();
                Color c = isOn ? new Color(0.2f, 0.95f, 0.3f) : new Color(0.25f, 0.05f, 0.05f);
                stateLamp.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_EmissionColor", isOn ? c * 2f : Color.black);
                stateLamp.SetPropertyBlock(block);
            }
        }
    }
}
