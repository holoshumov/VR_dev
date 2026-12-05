using Lab2;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab6
{
    /// <summary>
    /// Спільна деталь, яку бачать і можуть брати всі гравці.
    ///
    /// Як працює:
    /// 1. Гравець бере деталь (подія selectEntered від XRGrabInteractable) → RequestGrabRpc на сервер.
    /// 2. Сервер перевіряє, що деталь вільна (Lab6Rules.CanTakeOwnership), і робить гравця власником:
    ///    NetworkObject.ChangeOwnership(clientId). Номер того, хто тримає, — у NetworkVariable HolderClientId.
    /// 3. NetworkTransform (AuthorityMode = Owner) розсилає позицію деталі від власника всім іншим.
    /// 4. Фізику рахує лише власник: у нього Rigidbody звичайний, у решти — кінематичний
    ///    (позицію їм задає NetworkTransform, а гравітація не заважає).
    /// 5. Гравець відпускає деталь → ReleaseRpc: HolderClientId = NoHolder. Власником лишається він,
    ///    тож падіння/кидок після відпускання теж рахує він і розсилає іншим.
    /// Якщо деталь уже тримає інший гравець, сервер відмовляє, а наш клієнт сам відпускає її.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
    public class NetworkGrabbable : NetworkBehaviour
    {
        /// <summary>Хто тримає деталь у руці (Lab6Rules.NoHolder — ніхто).</summary>
        public readonly NetworkVariable<ulong> HolderClientId = new NetworkVariable<ulong>(
            Lab6Rules.NoHolder, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Скільки разів змінювався власник (для автотесту й тестів).</summary>
        public int OwnershipChanges { get; private set; }

        private XRGrabInteractable grab;
        private Rigidbody body;
        private ReturnToStart returnToStart;

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            returnToStart = GetComponent<ReturnToStart>();
        }

        private void OnEnable()
        {
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
        }

        public override void OnNetworkSpawn()
        {
            HolderClientId.OnValueChanged += OnHolderChanged;
            ApplyPhysicsAuthority();
        }

        public override void OnNetworkDespawn()
        {
            HolderClientId.OnValueChanged -= OnHolderChanged;
            // Без мережі деталь знову звичайна (як у Lab2).
            body.isKinematic = false;
            if (returnToStart != null)
                returnToStart.enabled = true;
        }

        // ---------- Події XRI (локальний гравець) ----------

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            if (!IsSpawned || args.interactorObject is XRSocketInteractor)
                return;
            Lab6Log.Info(name + ": local grab by client " + NetworkManager.LocalClientId + ", requesting ownership");
            RequestGrabRpc();
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            if (!IsSpawned || args.interactorObject is XRSocketInteractor)
                return;
            Lab6Log.Info(name + ": local release by client " + NetworkManager.LocalClientId + " pos=" + Lab6Log.V(transform.position));
            ReleaseRpc();
            ApplyPhysicsAuthority();
        }

        // ---------- RPC: виконуються на сервері ----------

        /// <summary>Клієнт просить зробити його власником деталі. InvokePermission.Everyone — викликати може не лише власник.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestGrabRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!Lab6Rules.CanTakeOwnership(HolderClientId.Value, sender))
            {
                Lab6Log.Info(name + ": grab DENIED for client " + sender + " (held by " + HolderClientId.Value + ")");
                return;
            }

            if (NetworkObject.OwnerClientId != sender)
                NetworkObject.ChangeOwnership(sender); // тепер позицію деталі розсилає цей клієнт
            HolderClientId.Value = sender;
            Lab6Log.Info(name + ": server gave ownership to client " + sender);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReleaseRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (Lab6Rules.CanRelease(HolderClientId.Value, sender))
            {
                HolderClientId.Value = Lab6Rules.NoHolder;
                Lab6Log.Info(name + ": released by client " + sender + ", owner stays " + OwnerClientId);
            }
        }

        // ---------- Реакція на зміни з мережі ----------

        private void OnHolderChanged(ulong previous, ulong current)
        {
            Lab6Log.Info(name + ": holder " + Describe(previous) + " -> " + Describe(current));

            // Деталь уже в чужій руці, а ми теж «тримаємо» її локально — відпускаємо (сервер відмовив).
            if (grab.isSelected && current != Lab6Rules.NoHolder && current != NetworkManager.LocalClientId)
            {
                IXRSelectInteractor interactor = grab.firstInteractorSelecting;
                if (interactor != null && !(interactor is XRSocketInteractor))
                    grab.interactionManager.SelectExit(interactor, (IXRSelectInteractable)grab);
            }
        }

        protected override void OnOwnershipChanged(ulong previous, ulong current)
        {
            base.OnOwnershipChanged(previous, current);
            OwnershipChanges++;
            Lab6Log.Info(name + ": owner " + previous + " -> " + current + " (local client " + NetworkManager.LocalClientId +
                         (IsOwner ? ", I am owner now" : "") + ")");
            ApplyPhysicsAuthority();
        }

        /// <summary>
        /// Фізику рахує лише власник. Поки деталь у руці, Rigidbody налаштовує XRGrabInteractable, тому тоді не втручаємось.
        /// ReturnToStart (з Lab2) теж працює тільки у власника, щоб копії не «повертали» деталь кожна по-своєму.
        /// </summary>
        private void ApplyPhysicsAuthority()
        {
            if (!IsSpawned)
                return;
            if (returnToStart != null)
                returnToStart.enabled = IsOwner;
            if (grab.isSelected)
                return;
            body.isKinematic = !IsOwner;
        }

        private static string Describe(ulong clientId)
        {
            return clientId == Lab6Rules.NoHolder ? "nobody" : clientId.ToString();
        }
    }
}
