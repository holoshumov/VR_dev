using UnityEngine;

namespace Lab1
{
    /// <summary>
    /// Деталь, яку збирає гравець. Додає очки в GameManager і зникає.
    /// </summary>
    public class Collectible : MonoBehaviour
    {
        /// <summary>Скільки очок дає деталь.</summary>
        public int value = 1;

        // Захист від подвійного збору: Destroy спрацьовує лише в кінці кадру,
        // а тригер за цей час може викликатися ще раз.
        private bool collected;

        /// <summary>Зібрати деталь: додати очки і знищити об'єкт.</summary>
        public void Collect()
        {
            if (collected)
            {
                return;
            }

            collected = true;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddScore(value);
            }

            Destroy(gameObject);
        }
    }
}
