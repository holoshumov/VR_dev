using UnityEngine;
using UnityEngine.UI;

namespace Lab1
{
    /// <summary>
    /// Показує на екрані кількість зібраних деталей і падінь у небезпечну зону.
    /// </summary>
    public class ScoreUI : MonoBehaviour
    {
        /// <summary>Текстовий елемент UI для виводу.</summary>
        public Text label;

        private GameManager manager;
        private int shownHits = -1;

        private void Awake()
        {
            if (label == null)
            {
                label = GetComponent<Text>();
            }
        }

        // Підписуємось у Start: до цього моменту Awake усіх об'єктів (і GameManager) уже виконано.
        private void Start()
        {
            manager = GameManager.Instance;
            if (manager != null)
            {
                manager.ScoreChanged += OnScoreChanged;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (manager != null)
            {
                manager.ScoreChanged -= OnScoreChanged;
            }
        }

        private void Update()
        {
            // Для падінь окремої події немає — перевіряємо зміну кожен кадр.
            if (manager != null && manager.HazardHits != shownHits)
            {
                Refresh();
            }
        }

        private void OnScoreChanged(int score)
        {
            Refresh();
        }

        private void Refresh()
        {
            if (label == null)
            {
                return;
            }

            int score = manager != null ? manager.Score : 0;
            int hits = manager != null ? manager.HazardHits : 0;
            shownHits = hits;
            label.text = $"Деталі: {score}   Падіння в небезпечну зону: {hits}";
        }
    }
}
