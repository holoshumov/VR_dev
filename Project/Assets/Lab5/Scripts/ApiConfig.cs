using UnityEngine;

namespace Lab5
{
    /// <summary>
    /// Налаштування підключення до REST API (ScriptableObject — ассет Assets/Lab5/Data/ApiConfig.asset).
    /// Адресу сервера змінюють в Inspector без перекомпіляції коду; один ассет спільний для дашборда і відправки звіту.
    /// </summary>
    [CreateAssetMenu(fileName = "ApiConfig", menuName = "Lab5/API Config")]
    public class ApiConfig : ScriptableObject
    {
        [Tooltip("Базова адреса mock-сервера (lab5/server, npm start)")]
        public string baseUrl = "http://localhost:3000";

        [Tooltip("Тайм-аут одного запиту, секунд (UnityWebRequest.timeout)")]
        [Min(1)] public int timeoutSeconds = 5;

        [Tooltip("Період автооновлення телеметрії, секунд")]
        [Min(1f)] public float refreshIntervalSeconds = 5f;

        [Tooltip("Додатковий query до кожного запиту для демонстрації станів, напр. delay=2000 або fail=1. Порожньо — вимкнено")]
        public string debugQuery = "";

        /// <summary>Створити клієнт з цими налаштуваннями.</summary>
        public ApiClient CreateClient() => new ApiClient(baseUrl, timeoutSeconds, debugQuery);
    }
}
