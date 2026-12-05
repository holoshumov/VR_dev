using System;
using System.Collections;
using Lab3;
using UnityEngine;
using UnityEngine.UI;

namespace Lab5
{
    /// <summary>
    /// POST-частина лаби 5: коли візард інструктажу (Lab3.SafetyWizard) завершується, формує JSON-звіт
    /// (ReportBuilder) і надсилає його на POST /api/reports. Результат (id звіту або помилка) — на UI,
    /// при помилці доступна кнопка «Повторити» (надсилає той самий пакет ще раз).
    /// </summary>
    public class ReportSender : MonoBehaviour
    {
        public const string ReportsPath = "api/reports";

        public ApiConfig config;
        [Tooltip("Візард з лаби 3, на подію Completed якого підписуємось")]
        public SafetyWizard wizard;

        [Header("UI")]
        [Tooltip("Індикатори статусу (на дашборді і на планшеті) — показують один і той самий стан")]
        public NetworkStatusView[] statusViews = new NetworkStatusView[0];
        [Tooltip("Текст з результатом останньої відправки")]
        public Text resultText;
        [Tooltip("Кнопка «Надіслати повторно» (надсилає останній звіт ще раз)")]
        public Button resendButton;

        /// <summary>Стан POST-запиту (Idle → Loading → Success/Error).</summary>
        public NetworkStatus Status { get; } = new NetworkStatus();
        public ReportPayload LastPayload { get; private set; }
        public ApiResult<ReportCreatedResponse> LastResult { get; private set; }
        /// <summary>Подія після кожної відповіді (для тестів і журналу).</summary>
        public event Action<ApiResult<ReportCreatedResponse>> Sent;

        private ApiClient client;
        private Func<DateTime> clock = () => DateTime.UtcNow;
        private bool initialized;
        private bool subscribed;

        /// <summary>Підміна годинника (тести, скріншоти).</summary>
        public void SetClock(Func<DateTime> utcClock) => clock = utcClock ?? (() => DateTime.UtcNow);

        /// <summary>Створити клієнт заново (якщо змінили config під час гри).</summary>
        public void ResetClient() => client = null;

        private ApiClient Client => client ??= (config != null ? config.CreateClient() : new ApiClient(null));

        /// <summary>Прив'язати UI (ідемпотентно; викликається з Start, тестів і скриптів скріншотів).</summary>
        public void Initialize()
        {
            if (initialized)
                return;
            initialized = true;

            foreach (NetworkStatusView view in statusViews)
            {
                if (view == null)
                    continue;
                view.Bind(Status);
                if (view.retryButton != null)
                    view.retryButton.onClick.AddListener(Retry);
            }
            if (resendButton != null)
                resendButton.onClick.AddListener(Retry);
            Subscribe();
            ShowResult("Звіт буде надіслано на сервер після завершення інструктажу (планшет → «Інструктаж»).");
        }

        private void OnEnable() => Subscribe();

        private void Start() => Initialize();

        private void OnDisable()
        {
            if (wizard != null && subscribed)
                wizard.Completed -= OnWizardCompleted;
            subscribed = false;
        }

        private void Subscribe()
        {
            if (wizard == null || subscribed)
                return;
            wizard.Completed += OnWizardCompleted; // контракт лаби 3: подія з готовим WizardReport
            subscribed = true;
        }

        private void OnWizardCompleted(WizardReport report)
        {
            float threshold = wizard != null ? wizard.passThreshold : 0.75f;
            Send(ReportBuilder.FromWizard(report, threshold, clock()));
        }

        /// <summary>Надіслати пакет (запускає корутину). false — попередній запит ще в дорозі.</summary>
        public bool Send(ReportPayload payload)
        {
            if (payload == null || Status.IsLoading)
                return false;
            StartCoroutine(SendRoutine(payload));
            return true;
        }

        /// <summary>Повторити останню відправку (кнопка «Повторити»/«Надіслати повторно»).</summary>
        public void Retry()
        {
            if (LastPayload != null)
                Send(LastPayload);
        }

        /// <summary>Сама відправка — корутина: Loading → POST → Success/Error.</summary>
        public IEnumerator SendRoutine(ReportPayload payload)
        {
            Initialize();
            if (!Status.Begin("POST /" + ReportsPath))
                yield break;

            LastPayload = payload;
            ShowResult("Надсилаю звіт оператора «" + payload.userId + "»…");

            ApiResult<ReportCreatedResponse> result = null;
            yield return Client.Post<ReportPayload, ReportCreatedResponse>(ReportsPath, payload, r => result = r);
            LastResult = result;

            if (result.Success)
            {
                string id = result.Data.id;
                Status.Succeed("Звіт " + id + " збережено (HTTP " + result.StatusCode + ", " + result.ElapsedMs + " мс)");
                ShowResult("Звіт " + id + " прийнято сервером " + Short(result.Data.receivedAt) + "\n" +
                           payload.userId + ": правильно " + payload.correctAnswers + "/" + payload.totalQuestions +
                           ", помилок " + payload.mistakes + ", " + payload.durationSeconds.ToString("0.0") + " с, " +
                           (payload.passed ? "допущено" : "не допущено"));
            }
            else
            {
                Status.Complete(result);
                ShowResult("Звіт НЕ надіслано: " + result.Describe() + "\nНатисніть «Надіслати повторно».");
            }
            Sent?.Invoke(result);
        }

        private void ShowResult(string text)
        {
            if (resultText != null)
                resultText.text = text;
        }

        /// <summary>"2026-12-05T10:00:12.345Z" → "10:00:12".</summary>
        public static string Short(string iso)
        {
            if (DateTime.TryParse(iso, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out DateTime t))
                return t.ToLocalTime().ToString("HH:mm:ss");
            return iso ?? "";
        }
    }
}
