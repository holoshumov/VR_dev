using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lab5
{
    /// <summary>
    /// GET-частина лаби 5: дашборд телеметрії на World Space Canvas.
    /// 1) GET /api/machines — список верстатів → кнопки зліва;
    /// 2) GET /api/machines/{id}/telemetry — показники обраного верстата → великі цифри і смуги;
    /// 3) автооновлення кожні N секунд (перемикач) + кнопка «Оновити»; помилка → індикатор червоний і «Повторити».
    /// </summary>
    public class TelemetryDashboard : MonoBehaviour
    {
        public ApiConfig config;
        public NetworkStatusView statusView;

        [Header("Список верстатів (слоти-кнопки; зайві ховаються)")]
        public Button[] machineButtons = new Button[0];
        public Color machineButtonColor = new Color(0.22f, 0.27f, 0.36f);
        public Color machineSelectedColor = new Color(0.15f, 0.45f, 0.85f);

        [Header("Показники")]
        public Text machineTitleText;
        public Text temperatureText;
        public Text rpmText;
        public Text vibrationText;
        public Text machineStatusText;
        public Text timestampText;
        [Tooltip("Смуги: localScale.x = частка від максимуму (pivot зліва)")]
        public RectTransform temperatureBar;
        public RectTransform vibrationBar;
        public float maxTemperature = 100f;
        public float maxVibration = 6f;

        [Header("Керування")]
        public Button refreshButton;
        public Toggle autoRefreshToggle;
        public Text updatedText;
        public Text serverText;

        [Header("Кольори статусу верстата")]
        public Color runningColor = new Color(0.30f, 0.85f, 0.45f);
        public Color idleColor = new Color(0.65f, 0.70f, 0.78f);
        public Color warningColor = new Color(1.00f, 0.60f, 0.15f);

        public NetworkStatus Status { get; } = new NetworkStatus();
        public List<MachineInfo> Machines { get; } = new List<MachineInfo>();
        public string SelectedId { get; private set; }
        public TelemetryData LastTelemetry { get; private set; }
        public int RefreshCount { get; private set; }

        private ApiClient client;
        private bool initialized;
        private bool refreshQueued;
        private float nextRefreshTime;

        private ApiClient Client => client ??= (config != null ? config.CreateClient() : new ApiClient(null));
        private float Interval => config != null ? config.refreshIntervalSeconds : 5f;
        public bool AutoRefresh => autoRefreshToggle == null || autoRefreshToggle.isOn;

        /// <summary>Створити клієнт заново (якщо змінили адресу в config).</summary>
        public void ResetClient() => client = null;

        /// <summary>Прив'язати кнопки й індикатор (ідемпотентно).</summary>
        public void Initialize()
        {
            if (initialized)
                return;
            initialized = true;

            if (statusView != null)
            {
                statusView.Bind(Status);
                if (statusView.retryButton != null)
                    statusView.retryButton.onClick.AddListener(Retry);
            }
            for (int i = 0; i < machineButtons.Length; i++)
            {
                int index = i; // копія для лямбди
                if (machineButtons[i] != null)
                {
                    machineButtons[i].onClick.AddListener(() => SelectMachine(index));
                    machineButtons[i].gameObject.SetActive(false); // покажемо, коли прийде список
                }
            }
            if (refreshButton != null)
                refreshButton.onClick.AddListener(RequestRefresh);
            if (autoRefreshToggle != null)
                autoRefreshToggle.onValueChanged.AddListener(on => { if (on) nextRefreshTime = Time.unscaledTime; });
            if (serverText != null)
                serverText.text = "Сервер: " + Client.BaseUrl;
        }

        private void Start()
        {
            Initialize();
            RequestRefresh();
        }

        private void Update()
        {
            if (Status.IsLoading)
                return;
            if (AutoRefresh && Time.unscaledTime >= nextRefreshTime)
                RequestRefresh();
        }

        /// <summary>Кнопка «Оновити»: новий запит (якщо зараз іде запит — оновимо одразу після нього).</summary>
        public void RequestRefresh()
        {
            if (Status.IsLoading)
            {
                refreshQueued = true;
                return;
            }
            StartCoroutine(RefreshRoutine());
        }

        /// <summary>Кнопка «Повторити» після помилки: спочатку список (якщо його ще немає), потім телеметрія.</summary>
        public void Retry() => RequestRefresh();

        /// <summary>Кнопка верстата: обрати і одразу оновити.</summary>
        public void SelectMachine(int index)
        {
            if (SetSelected(index))
                RequestRefresh();
        }

        /// <summary>Лише обрати верстат (без запиту). false — немає такого індексу.</summary>
        public bool SetSelected(int index)
        {
            if (index < 0 || index >= Machines.Count)
                return false;
            SelectedId = Machines[index].id;
            HighlightSelected();
            return true;
        }

        /// <summary>Одне оновлення: (список верстатів, якщо ще немає) → телеметрія обраного.</summary>
        public IEnumerator RefreshRoutine()
        {
            Initialize();
            bool needList = Machines.Count == 0;
            string operation = needList ? "GET /api/machines" : "GET /api/machines/" + SelectedId + "/telemetry";
            if (!Status.Begin(operation))
                yield break;

            if (needList)
            {
                ApiResult<MachineListResponse> list = null;
                yield return Client.Get<MachineListResponse>("api/machines", r => list = r);
                if (!list.Success)
                {
                    Finish(list);
                    yield break;
                }
                ApplyMachines(list.Data);
            }

            if (string.IsNullOrEmpty(SelectedId))
            {
                Status.Fail(ApiErrorKind.ParseError, "Сервер повернув порожній список верстатів");
                ScheduleNext();
                yield break;
            }

            ApiResult<TelemetryData> telemetry = null;
            yield return Client.Get<TelemetryData>("api/machines/" + SelectedId + "/telemetry", r => telemetry = r);
            if (telemetry.Success)
                ApplyTelemetry(telemetry.Data);
            Finish(telemetry);
        }

        private void Finish<T>(ApiResult<T> result)
        {
            if (result.Success)
            {
                RefreshCount++;
                Status.Succeed("Дані отримано: " + result.Describe());
            }
            else
            {
                Status.Complete(result);
                if (updatedText != null)
                    updatedText.text = "Дані застарілі — останнє оновлення не вдалося";
            }
            ScheduleNext();
        }

        private void ScheduleNext()
        {
            nextRefreshTime = Time.unscaledTime + Interval;
            if (refreshQueued)
            {
                refreshQueued = false;
                StartCoroutine(RefreshRoutine());
            }
        }

        /// <summary>Заповнити кнопки списком верстатів (публічний — для тестів).</summary>
        public void ApplyMachines(MachineListResponse response)
        {
            Machines.Clear();
            if (response != null && response.machines != null)
                Machines.AddRange(response.machines);

            for (int i = 0; i < machineButtons.Length; i++)
            {
                Button button = machineButtons[i];
                if (button == null)
                    continue;
                bool visible = i < Machines.Count;
                button.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                Text label = button.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = Machines[i].name;
            }

            if (Machines.Count > 0 && Machines.Find(m => m.id == SelectedId) == null)
                SelectedId = Machines[0].id;
            HighlightSelected();
        }

        /// <summary>Показати телеметрію на панелі (публічний — для тестів).</summary>
        public void ApplyTelemetry(TelemetryData data)
        {
            LastTelemetry = data;
            if (data == null)
                return;

            MachineInfo info = Machines.Find(m => m.id == data.machineId);
            SetText(machineTitleText, (string.IsNullOrEmpty(data.name) ? data.machineId : data.name) +
                                      (info != null && !string.IsNullOrEmpty(info.location) ? "   •   " + info.location : ""));
            SetText(temperatureText, data.temperature.ToString("0.0") + " °C");
            SetText(rpmText, data.rpm + (data.machineId != null && data.machineId.StartsWith("press") ? " ход/хв" : " об/хв"));
            SetText(vibrationText, data.vibration.ToString("0.00") + " мм/с");
            SetText(machineStatusText, StatusLabel(data.status));
            if (machineStatusText != null)
                machineStatusText.color = StatusColor(data.status);
            SetText(timestampText, "Вимірювання: " + ReportSender.Short(data.timestamp) + " (час сервера, " + data.timestamp + ")");
            SetText(updatedText, "Оновлено " + System.DateTime.Now.ToString("HH:mm:ss") +
                                 (AutoRefresh ? " • авто кожні " + Interval.ToString("0") + " с" : " • автооновлення вимкнено"));

            SetBar(temperatureBar, data.temperature / maxTemperature, data.status == "warning" ? warningColor : runningColor);
            SetBar(vibrationBar, data.vibration / maxVibration, data.vibration >= 4.5f ? warningColor : runningColor);
        }

        public static string StatusLabel(string status)
        {
            switch (status)
            {
                case "running": return "ПРАЦЮЄ";
                case "idle": return "ПРОСТІЙ";
                case "warning": return "УВАГА: ПЕРЕГРІВ / ВІБРАЦІЯ";
                default: return string.IsNullOrEmpty(status) ? "—" : status.ToUpperInvariant();
            }
        }

        public Color StatusColor(string status)
        {
            switch (status)
            {
                case "running": return runningColor;
                case "warning": return warningColor;
                default: return idleColor;
            }
        }

        private void HighlightSelected()
        {
            for (int i = 0; i < machineButtons.Length && i < Machines.Count; i++)
            {
                Button button = machineButtons[i];
                if (button != null && button.targetGraphic != null)
                    button.targetGraphic.color = Machines[i].id == SelectedId ? machineSelectedColor : machineButtonColor;
            }
        }

        private static void SetBar(RectTransform bar, float fraction, Color color)
        {
            if (bar == null)
                return;
            Vector3 scale = bar.localScale;
            scale.x = Mathf.Clamp01(fraction);
            bar.localScale = scale;
            var image = bar.GetComponent<Image>();
            if (image != null)
                image.color = color;
        }

        private static void SetText(Text text, string value)
        {
            if (text != null)
                text.text = value;
        }
    }
}
