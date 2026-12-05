using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Lab5
{
    /// <summary>
    /// Необов'язкове друге джерело даних — реальне публічне API НБУ (курси валют, без ключа):
    /// https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?json
    /// Відповідь — JSON-МАСИВ, тому перед JsonUtility його загортаємо в {"items": [...]} (JsonParser.WrapArray).
    /// Потрібен інтернет; без нього індикатор покаже помилку з'єднання — на роботу дашборда це не впливає.
    /// </summary>
    public class ExchangeRatesWidget : MonoBehaviour
    {
        public const string NbuUrl = "https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?json";

        public string url = NbuUrl;
        public string[] currencies = { "USD", "EUR" };
        [Min(1)] public int timeoutSeconds = 8;

        public Button loadButton;
        public Text ratesText;
        public NetworkStatusView statusView;

        public NetworkStatus Status { get; } = new NetworkStatus();
        public NbuRateList LastRates { get; private set; }

        private bool initialized;

        public void Initialize()
        {
            if (initialized)
                return;
            initialized = true;
            if (loadButton != null)
                loadButton.onClick.AddListener(Load);
            if (statusView != null)
            {
                statusView.Bind(Status);
                if (statusView.retryButton != null)
                    statusView.retryButton.onClick.AddListener(Load);
            }
        }

        private void Start() => Initialize();

        /// <summary>Кнопка «Курси НБУ».</summary>
        public void Load()
        {
            if (!Status.IsLoading)
                StartCoroutine(LoadRoutine());
        }

        public IEnumerator LoadRoutine()
        {
            Initialize();
            if (!Status.Begin("GET bank.gov.ua"))
                yield break;

            var client = new ApiClient(url, timeoutSeconds);
            ApiResult<NbuRateList> result = null;
            yield return client.Get<NbuRateList>(url, r => result = r, JsonParser.WrapArray);

            if (result.Success)
            {
                LastRates = result.Data;
                if (ratesText != null)
                    ratesText.text = Format(result.Data, currencies);
                Status.Succeed("НБУ: " + result.Describe());
            }
            else
            {
                Status.Complete(result);
            }
        }

        /// <summary>"USD 41.95 • EUR 48.70 (на 05.12.2026)".</summary>
        public static string Format(NbuRateList list, string[] codes)
        {
            var sb = new StringBuilder();
            string date = "";
            foreach (string code in codes)
            {
                NbuRate rate = list.items.Find(r => r.cc == code);
                if (rate == null)
                    continue;
                if (sb.Length > 0)
                    sb.Append("  •  ");
                sb.Append(code).Append(' ').Append(rate.rate.ToString("0.00")).Append(" грн");
                date = rate.exchangedate;
            }
            if (sb.Length == 0)
                return "Курсів " + string.Join(", ", codes) + " у відповіді немає";
            return sb + (string.IsNullOrEmpty(date) ? "" : "  (НБУ на " + date + ")");
        }
    }
}
