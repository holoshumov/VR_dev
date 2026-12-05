using UnityEngine;

namespace Lab4
{
    /// <summary>
    /// «Паспорт» деталі: ідентифікатор, за яким монтажний паз вирішує, чи підходить деталь.
    /// Також пам'ятає стартову позицію на лотку — туди деталь повертається під час розбирання.
    /// </summary>
    public class AssemblyPart : MonoBehaviour
    {
        [Tooltip("Ідентифікатор деталі, напр. Shaft, Bearing, Gear.")]
        public string partId = "Part";

        [Tooltip("Назва для табло.")]
        public string displayName = "Деталь";

        public Vector3 StartPosition { get; private set; }
        public Quaternion StartRotation { get; private set; }

        private void Awake()
        {
            StartPosition = transform.position;
            StartRotation = transform.rotation;
        }

        /// <summary>Повертає деталь на лоток і гасить швидкість.</summary>
        public void ReturnToTray()
        {
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.position = StartPosition;
                rb.rotation = StartRotation;
            }
            transform.SetPositionAndRotation(StartPosition, StartRotation);
        }

        /// <summary>Ідентифікатор деталі на об'єкті (або null, якщо це не деталь вузла).</summary>
        public static string IdOf(Component c)
        {
            if (c == null)
                return null;
            var part = c.GetComponentInParent<AssemblyPart>();
            return part != null ? part.partId : null;
        }
    }
}
