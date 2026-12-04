using System;
using UnityEngine;

namespace Lab1
{
    /// <summary>
    /// Зберігає стан гри: рахунок зібраних деталей і кількість падінь у небезпечну зону.
    /// Доступний з будь-якого скрипта через GameManager.Instance (патерн «одинак», singleton).
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        /// <summary>Поточний екземпляр менеджера на сцені.</summary>
        public static GameManager Instance { get; private set; }

        /// <summary>Кількість зібраних деталей (очки).</summary>
        public int Score { get; private set; }

        /// <summary>Скільки разів гравець потрапив у небезпечну зону.</summary>
        public int HazardHits { get; private set; }

        /// <summary>Подія: рахунок змінився (передається нове значення).</summary>
        public event Action<int> ScoreChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Lab1] На сцені більше одного GameManager — використовується останній.");
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            // Знімаємо посилання, лише якщо воно вказує саме на цей об'єкт.
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Додає очки і повідомляє підписників (наприклад, UI).</summary>
        public void AddScore(int amount)
        {
            Score += amount;
            ScoreChanged?.Invoke(Score);
        }

        /// <summary>Фіксує одне потрапляння гравця в небезпечну зону.</summary>
        public void RegisterHazardHit()
        {
            HazardHits++;
            Debug.Log("[Lab1] Падіння в небезпечну зону: " + HazardHits);
        }

        /// <summary>Скидає рахунок і лічильник падінь до нуля.</summary>
        public void ResetState()
        {
            Score = 0;
            HazardHits = 0;
            ScoreChanged?.Invoke(Score);
        }
    }
}
