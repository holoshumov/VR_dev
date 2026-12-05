using UnityEngine;

namespace Lab2
{
    /// <summary>
    /// Повертає деталь на стартове місце, якщо її кинули за межі цеху
    /// (випала крізь підлогу або відлетіла дуже далеко). Так деталь не губиться після кидка.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ReturnToStart : MonoBehaviour
    {
        [Tooltip("Нижче цієї висоти деталь вважається втраченою.")]
        public float minHeight = -2f;

        [Tooltip("Далі цієї відстані від старту деталь вважається втраченою.")]
        public float maxDistance = 25f;

        /// <summary>Скільки разів деталь повертали на місце.</summary>
        public int ReturnCount { get; private set; }

        /// <summary>Стартова позиція (запам'ятовується в Awake).</summary>
        public Vector3 StartPosition { get; private set; }

        private Quaternion startRotation;
        private Rigidbody rb;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            StartPosition = transform.position;
            startRotation = transform.rotation;
        }

        // Перевірка у FixedUpdate, бо деталь рухає фізика.
        private void FixedUpdate()
        {
            if (IsLost())
                ResetToStart();
        }

        /// <summary>Чи вилетіла деталь за межі.</summary>
        public bool IsLost()
        {
            return transform.position.y < minHeight ||
                   Vector3.Distance(transform.position, StartPosition) > maxDistance;
        }

        /// <summary>Ставить деталь на стартове місце і гасить її швидкість.</summary>
        public void ResetToStart()
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;  // у Unity 6 velocity перейменовано на linearVelocity
                rb.angularVelocity = Vector3.zero;
            }

            rb.position = StartPosition;
            rb.rotation = startRotation;
            transform.SetPositionAndRotation(StartPosition, startRotation);
            ReturnCount++;
            Debug.Log("[Lab2] Деталь повернуто на місце: " + name);
        }
    }
}
