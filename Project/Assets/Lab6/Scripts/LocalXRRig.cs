using UnityEngine;

namespace Lab6
{
    /// <summary>
    /// Мітка на локальному XR Origin: звідки мережевий аватар бере позиції голови й рук.
    /// XR Origin НЕ мережевий — у кожної копії гри він свій (керується своїм шоломом/симулятором).
    /// Мережевим є лише аватар (PlayerAvatar), який щокадру копіює ці три трансформи.
    /// </summary>
    public class LocalXRRig : MonoBehaviour
    {
        public static LocalXRRig Instance { get; private set; }

        [Tooltip("Камера (голова) — Main Camera всередині XR Origin")]
        public Transform head;
        [Tooltip("Лівий контролер (Left Controller)")]
        public Transform leftHand;
        [Tooltip("Правий контролер (Right Controller)")]
        public Transform rightHand;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Переносить гравця в точку появи. CharacterController треба вимкнути на час переносу,
        /// інакше він «поверне» XR Origin на старе місце.
        /// </summary>
        public void MoveTo(Vector3 position)
        {
            var controller = GetComponent<CharacterController>();
            if (controller != null)
                controller.enabled = false;

            transform.position = position;

            if (controller != null)
                controller.enabled = true;
        }
    }
}
