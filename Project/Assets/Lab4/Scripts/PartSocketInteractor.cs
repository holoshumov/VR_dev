using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab4
{
    /// <summary>
    /// Монтажний паз: звичайний XRSocketInteractor, який фіксує лише деталь із потрібним ідентифікатором.
    /// Неправильну деталь сокет «бачить» (hover — щоб показати червоний індикатор і червоний «привид»),
    /// але не вибирає (select), тому вона не примагнічується.
    /// </summary>
    public class PartSocketInteractor : XRSocketInteractor
    {
        [Tooltip("Яку деталь приймає паз (AssemblyPart.partId).")]
        public string acceptedPartId = "Part";

        /// <summary>Чи підходить деталь до цього паза.</summary>
        public bool Accepts(IXRInteractable interactable)
        {
            return interactable is Component c && AssemblyPart.IdOf(c) == acceptedPartId;
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            return base.CanSelect(interactable) && Accepts(interactable);
        }

        // «Привид» неправильної деталі малюється червоним матеріалом (interactableCantHoverMeshMaterial).
        protected override Material GetHoveredInteractableMaterial(IXRHoverInteractable interactable)
        {
            return Accepts(interactable) ? base.GetHoveredInteractableMaterial(interactable) : interactableCantHoverMeshMaterial;
        }
    }
}
