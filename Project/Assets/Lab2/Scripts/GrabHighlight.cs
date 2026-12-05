using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab2
{
    /// <summary>
    /// Підсвічування деталі, яку можна взяти:
    /// світлий відтінок — на деталь навели контролер (hover), блакитний — деталь у руці (select).
    /// Коли деталь стоїть у сокеті, вона не вважається «в руці».
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class GrabHighlight : MonoBehaviour
    {
        public Color hoverColor = new Color(1.00f, 1.00f, 0.60f);
        public Color heldColor = new Color(0.30f, 0.90f, 1.00f);

        /// <summary>Чи тримає деталь контролер (рука) саме зараз.</summary>
        public bool IsHeld { get; private set; }

        /// <summary>Чи підфарбована деталь зараз.</summary>
        public bool IsTinted { get; private set; }

        /// <summary>Останній застосований колір підсвічування.</summary>
        public Color TintColor { get; private set; }

        private XRGrabInteractable grab;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            grab.hoverEntered.AddListener(OnHoverEntered);
            grab.hoverExited.AddListener(OnHoverExited);
            grab.selectEntered.AddListener(OnSelectEntered);
            grab.selectExited.AddListener(OnSelectExited);
        }

        private void OnDisable()
        {
            grab.hoverEntered.RemoveListener(OnHoverEntered);
            grab.hoverExited.RemoveListener(OnHoverExited);
            grab.selectEntered.RemoveListener(OnSelectEntered);
            grab.selectExited.RemoveListener(OnSelectExited);
        }

        private void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (!IsHeld)
                Tint(hoverColor);
        }

        private void OnHoverExited(HoverExitEventArgs args)
        {
            // Деталь можуть «наводити» кілька інтеракторів одразу — знімаємо підсвітку, лише коли не лишилося жодного.
            if (!IsHeld && !grab.isHovered)
                ClearTint();
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            // Сокет теж «вибирає» деталь, але це не рука.
            IsHeld = !(args.interactorObject is XRSocketInteractor);
            if (IsHeld)
                Tint(heldColor);
            else
                ClearTint();
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            IsHeld = false;
            ClearTint();
        }

        private void Tint(Color color)
        {
            IsTinted = true;
            TintColor = color;
            foreach (Renderer r in renderers)
            {
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                r.SetPropertyBlock(block);
            }
        }

        private void ClearTint()
        {
            IsTinted = false;
            foreach (Renderer r in renderers)
                r.SetPropertyBlock(null); // повертаємо колір матеріалу
        }
    }
}
