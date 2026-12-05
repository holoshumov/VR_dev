using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab4
{
    /// <summary>
    /// Повзунок (слайдер) для пальця. Це власний інтерактивний об'єкт (наслідник XRBaseInteractable):
    /// поки його «вибрано» — пальцем (Poke, через XRPokeFilter) або щипком (Near-Far) — ручка рухається
    /// за кінчиком пальця вздовж напрямної від start до end, а значення 0..1 = положення ручки.
    /// </summary>
    public class PokeSlider : XRBaseInteractable
    {
        [Tooltip("Ручка, яку рухає палець.")]
        public Transform handle;
        [Tooltip("Початок і кінець напрямної (значення 0 і 1).")]
        public Transform start;
        public Transform end;

        [Range(0f, 1f)]
        [SerializeField] private float value = 0.5f;

        [System.Serializable]
        public class FloatEvent : UnityEvent<float> { }

        [Tooltip("Нове значення 0..1 (налаштовується в Inspector).")]
        public FloatEvent onValueChanged = new FloatEvent();

        public float Value => value;

        private IXRSelectInteractor activeInteractor;

        protected override void Awake()
        {
            base.Awake();
            UpdateHandle();
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            activeInteractor = args.interactorObject;
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            if (activeInteractor == args.interactorObject)
                activeInteractor = null;
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
        {
            base.ProcessInteractable(updatePhase);
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || activeInteractor == null)
                return;

            // Точка взаємодії пальця/руки (attach transform інтерактора).
            Vector3 point = activeInteractor.GetAttachTransform(this).position;
            SetValue(ValueFromPoint(start.position, end.position, point));
        }

        /// <summary>Проєкція точки на відрізок start–end: 0 у start, 1 в end (з обмеженням 0..1).</summary>
        public static float ValueFromPoint(Vector3 startPoint, Vector3 endPoint, Vector3 point)
        {
            Vector3 axis = endPoint - startPoint;
            float lengthSqr = axis.sqrMagnitude;
            if (lengthSqr < 1e-8f)
                return 0f;
            return Mathf.Clamp01(Vector3.Dot(point - startPoint, axis) / lengthSqr);
        }

        /// <summary>Встановлює значення, рухає ручку і повідомляє підписників (якщо значення змінилось).</summary>
        public void SetValue(float newValue)
        {
            newValue = Mathf.Clamp01(newValue);
            if (Mathf.Approximately(newValue, value))
                return;
            value = newValue;
            UpdateHandle();
            onValueChanged.Invoke(value);
        }

        private void UpdateHandle()
        {
            if (handle != null && start != null && end != null)
                handle.position = Vector3.Lerp(start.position, end.position, value);
        }
    }
}
