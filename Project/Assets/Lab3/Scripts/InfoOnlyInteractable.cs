using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab3
{
    /// <summary>
    /// XRSimpleInteractable, який можна лише «наводити» (hover), але не вибирати (select).
    /// Потрібен для верстака: деталі лежать прямо на стільниці, і звичайний Simple Interactable
    /// «перехоплював» би Grip (рука вибрала б верстак замість деталі). Так картка верстака
    /// показується при наведенні, а хапаються, як і в Lab2, лише деталі.
    /// </summary>
    public class InfoOnlyInteractable : XRSimpleInteractable
    {
        public override bool IsSelectableBy(IXRSelectInteractor interactor)
        {
            return false;
        }
    }
}
