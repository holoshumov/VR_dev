using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab3
{
    /// <summary>
    /// Показує інформаційну картку, коли на 3D-об'єкт наводять промінь/контролер (hover) або вибирають його (select).
    /// Вішається на об'єкт з будь-яким XR-інтерактивним компонентом:
    /// <see cref="XRSimpleInteractable"/> (верстат, верстак) або <see cref="XRGrabInteractable"/> (деталі з Lab2).
    ///
    /// Логіка:
    /// - hover enter → картка з'являється над об'єктом;
    /// - hover exit  → картка ховається (якщо об'єкт не тримають у руці і картку не закріплено);
    /// - select (тригер/grip) на нерухомому об'єкті → закріпити/відкріпити картку;
    /// - select деталі рукою → картка видна, поки деталь у руці.
    /// Сокет (SnapZone з Lab2) теж «наводиться» і «вибирає» деталі — такі події ігноруємо.
    /// </summary>
    [RequireComponent(typeof(XRBaseInteractable))]
    public class InfoCardTrigger : MonoBehaviour
    {
        [Tooltip("Дані картки (ScriptableObject)")]
        public EquipmentInfo info;

        [Tooltip("Спільна картка сцени")]
        public InfoCard card;

        [Tooltip("На скільки метрів над верхом об'єкта показувати картку")]
        public float heightAboveObject = 0.3f;

        /// <summary>Картку закріплено кліком (лише для нерухомих об'єктів).</summary>
        public bool IsPinned { get; private set; }

        private XRBaseInteractable interactable;

        private void Awake()
        {
            interactable = GetComponent<XRBaseInteractable>();
        }

        private void OnEnable()
        {
            interactable.hoverEntered.AddListener(OnHoverEntered);
            interactable.hoverExited.AddListener(OnHoverExited);
            interactable.selectEntered.AddListener(OnSelectEntered);
            interactable.selectExited.AddListener(OnSelectExited);
        }

        private void OnDisable()
        {
            interactable.hoverEntered.RemoveListener(OnHoverEntered);
            interactable.hoverExited.RemoveListener(OnHoverExited);
            interactable.selectEntered.RemoveListener(OnSelectEntered);
            interactable.selectExited.RemoveListener(OnSelectExited);
        }

        private bool IsGrabbable => interactable is XRGrabInteractable;

        private void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;
            ShowCard();
        }

        private void OnHoverExited(HoverExitEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;
            HideIfUnused();
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;

            if (IsGrabbable)
            {
                ShowCard(); // деталь у руці — картка над нею
                return;
            }

            // Нерухомий об'єкт: клік закріплює/відкріплює картку.
            bool ownsCard = card != null && card.IsVisible && card.Owner == this;
            IsPinned = !(IsPinned && ownsCard);
            if (IsPinned)
                ShowCard();
            else
                HideIfUnused();
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;
            if (IsGrabbable)
                HideIfUnused();
        }

        /// <summary>Показати картку над верхньою точкою об'єкта.</summary>
        public void ShowCard()
        {
            if (card == null || info == null)
                return;
            card.Show(info, transform, CardOffset(), this);
        }

        /// <summary>Сховати картку, якщо об'єкт ніхто не наводить, не тримає і її не закріплено.</summary>
        public void HideIfUnused()
        {
            if (card == null || IsPinned)
                return;

            // Об'єкт можуть наводити кілька інтеракторів одразу (два контролери) — ховаємо, лише коли не лишилося жодного.
            if (CountHandInteractors() > 0)
                return;

            card.HideIfOwner(this);
        }

        /// <summary>
        /// Скільки інтеракторів-«рук» (не сокетів) зараз наводять об'єкт або тримають деталь.
        /// XRI видаляє інтерактор зі списку ще ДО події hoverExited/selectExited, тож поточний уже не враховується.
        /// </summary>
        private int CountHandInteractors()
        {
            int count = 0;
            foreach (IXRHoverInteractor hover in interactable.interactorsHovering)
            {
                if (!(hover is XRSocketInteractor))
                    count++;
            }
            if (IsGrabbable)
            {
                foreach (IXRSelectInteractor select in interactable.interactorsSelecting)
                {
                    if (!(select is XRSocketInteractor))
                        count++;
                }
            }
            return count;
        }

        /// <summary>Зсув картки від центру об'єкта: трохи вище його найвищої точки (за межами рендерерів).</summary>
        public Vector3 CardOffset()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return Vector3.up * heightAboveObject;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            Vector3 top = new Vector3(bounds.center.x, bounds.max.y + heightAboveObject, bounds.center.z);
            return top - transform.position;
        }
    }
}
