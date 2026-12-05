using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Lab6
{
    /// <summary>
    /// Мережевий аватар гравця: голова + дві руки + підпис з ім'ям.
    /// Префаб PlayerAvatar зареєстровано як Player Prefab у NetworkManager, тому сервер створює (spawn) його
    /// для кожного гравця автоматично і робить цього гравця власником (Owner).
    ///
    /// Синхронізація: на Head, LeftHand і RightHand стоїть NetworkTransform з AuthorityMode = Owner.
    /// Власник щокадру копіює в них позиції свого XR Origin (камера й контролери), а NetworkTransform
    /// розсилає зміни іншим гравцям (з інтерполяцією). У чужих копіях ці трансформи лише приймають дані.
    /// </summary>
    public class PlayerAvatar : NetworkBehaviour
    {
        /// <summary>Усі аватари, що зараз є в мережевій сесії (для лобі й автотесту).</summary>
        public static readonly List<PlayerAvatar> All = new List<PlayerAvatar>();

        public Transform head;
        public Transform leftHand;
        public Transform rightHand;
        public TextMesh nameLabel;
        [Tooltip("Рендерери, які фарбуються в колір гравця")]
        public Renderer[] coloredRenderers;
        [Tooltip("Ховати власний аватар (щоб голова не закривала камеру)")]
        public bool hideOwnAvatar = true;

        /// <summary>Ім'я гравця. Пише сервер (бере з даних під'єднання), читають усі.</summary>
        public readonly NetworkVariable<FixedString32Bytes> PlayerName = new NetworkVariable<FixedString32Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private MaterialPropertyBlock block;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public override void OnNetworkSpawn()
        {
            All.Add(this);

            if (IsServer && NetworkSessionManager.Instance != null)
                PlayerName.Value = new FixedString32Bytes(NetworkSessionManager.Instance.GetPlayerName(OwnerClientId));

            PlayerName.OnValueChanged += OnNameChanged;
            ApplyAppearance(OwnerClientId, PlayerName.Value.ToString());

            // Свій аватар не показуємо: у VR користувач бачить свої контролери, а голова закрила б камеру.
            if (IsOwner && hideOwnAvatar)
                SetVisible(false);

            Lab6Log.Info("avatar spawned owner=" + OwnerClientId + " name='" + PlayerName.Value + "' local=" + IsOwner);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            PlayerName.OnValueChanged -= OnNameChanged;
            Lab6Log.Info("avatar despawned owner=" + OwnerClientId);
        }

        private void OnNameChanged(FixedString32Bytes previous, FixedString32Bytes current)
        {
            ApplyAppearance(OwnerClientId, current.ToString());
        }

        /// <summary>Колір (за номером гравця) і підпис. Публічний — щоб показати аватар без мережі (скріншот).</summary>
        public void ApplyAppearance(ulong clientId, string displayName)
        {
            Color color = Lab6Rules.AvatarColor(clientId);
            block ??= new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            if (coloredRenderers != null)
            {
                foreach (Renderer r in coloredRenderers)
                {
                    if (r != null)
                        r.SetPropertyBlock(block);
                }
            }

            if (nameLabel != null)
            {
                nameLabel.text = string.IsNullOrEmpty(displayName) ? Lab6Rules.DefaultPlayerName(clientId) : displayName;
                nameLabel.color = color;
            }
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                r.enabled = visible;
        }

        private void LateUpdate()
        {
            // Власник: аватар повторює локальний XR Origin. NetworkTransform помітить зміну і розішле її.
            if (IsSpawned && IsOwner && LocalXRRig.Instance != null)
            {
                Copy(LocalXRRig.Instance.head, head);
                Copy(LocalXRRig.Instance.leftHand, leftHand);
                Copy(LocalXRRig.Instance.rightHand, rightHand);
            }

            // Підпис завжди повернутий до камери (білборд).
            Camera cam = Camera.main;
            if (nameLabel != null && cam != null)
                nameLabel.transform.rotation = Quaternion.LookRotation(nameLabel.transform.position - cam.transform.position);
        }

        private static void Copy(Transform source, Transform target)
        {
            if (source != null && target != null)
                target.SetPositionAndRotation(source.position, source.rotation);
        }
    }
}
