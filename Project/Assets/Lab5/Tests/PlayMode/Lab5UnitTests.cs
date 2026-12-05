using System;
using System.Collections;
using System.Collections.Generic;
using Lab3;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lab5.Tests
{
    /// <summary>
    /// Тести лаби 5 без сервера:
    /// - JSON (де)серіалізація моделей через JsonUtility;
    /// - формування звіту з Lab3.WizardReport (ReportBuilder);
    /// - автомат мережевого статусу (NetworkStatus) і його відображення (NetworkStatusView);
    /// - ApiClient: адреси, помилка з'єднання (неправильний порт) → стан Error у UI.
    /// </summary>
    public class Lab5UnitTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
            {
                if (o != null)
                    Object.Destroy(o);
            }
            created.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            created.Add(o);
            return o;
        }

        // =====================================================================
        // JSON
        // =====================================================================

        [Test]
        public void Json_Telemetry_ParsesServerResponse()
        {
            const string json = "{\"machineId\":\"lathe-01\",\"name\":\"Токарний верстат ТВ-16\",\"temperature\":51.5," +
                                "\"rpm\":598,\"vibration\":1.37,\"status\":\"running\",\"timestamp\":\"2026-12-05T03:34:40.263Z\",\"extra\":1}";

            Assert.IsTrue(JsonParser.TryParse(json, out TelemetryData t, out string error), error);
            Assert.AreEqual("lathe-01", t.machineId);
            Assert.AreEqual("Токарний верстат ТВ-16", t.name, "Кирилиця (UTF-8) має розбиратися.");
            Assert.AreEqual(51.5f, t.temperature, 1e-4f);
            Assert.AreEqual(598, t.rpm);
            Assert.AreEqual(1.37f, t.vibration, 1e-4f);
            Assert.AreEqual("running", t.status);
            Assert.AreEqual("2026-12-05T03:34:40.263Z", t.timestamp);
        }

        [Test]
        public void Json_MachineList_WrapperParses_TopLevelArrayIsRejected()
        {
            const string json = "{\"machines\":[{\"id\":\"lathe-01\",\"name\":\"A\",\"type\":\"lathe\",\"location\":\"L\"}," +
                                "{\"id\":\"mill-02\",\"name\":\"B\",\"type\":\"mill\",\"location\":\"L\"}],\"count\":2}";
            Assert.IsTrue(JsonParser.TryParse(json, out MachineListResponse list, out _));
            Assert.AreEqual(2, list.count);
            Assert.AreEqual(2, list.machines.Count);
            Assert.AreEqual("mill-02", list.machines[1].id);

            // JsonUtility не вміє масив на верхньому рівні — TryParse повертає помилку, а не виняток.
            Assert.IsFalse(JsonParser.TryParse("[{\"id\":\"x\"}]", out MachineListResponse _, out string error));
            StringAssert.Contains("масив", error);
            Assert.IsFalse(JsonParser.TryParse("", out MachineListResponse _, out _));
            Assert.IsFalse(JsonParser.TryParse("<html>not json</html>", out MachineListResponse _, out _));

            // Обхід: загорнути масив в об'єкт (так розбирається відповідь НБУ).
            const string nbu = "[{\"r030\":840,\"txt\":\"Долар США\",\"rate\":41.95,\"cc\":\"USD\",\"exchangedate\":\"05.12.2026\"}," +
                               "{\"r030\":978,\"txt\":\"Євро\",\"rate\":48.7,\"cc\":\"EUR\",\"exchangedate\":\"05.12.2026\"}]";
            Assert.IsTrue(JsonParser.TryParse(JsonParser.WrapArray(nbu), out NbuRateList rates, out _));
            Assert.AreEqual(2, rates.items.Count);
            Assert.AreEqual("USD 41.95 грн  •  EUR 48.70 грн  (НБУ на 05.12.2026)",
                ExchangeRatesWidget.Format(rates, new[] { "USD", "EUR" }).Replace(',', '.'));
        }

        [Test]
        public void Json_ReportPayload_RoundTrip_HasAllFieldsForServer()
        {
            var payload = new ReportPayload
            {
                userId = "Голошумов В.",
                startedAtUtc = "2026-12-05T09:00:00Z",
                sentAtUtc = "2026-12-05T09:01:00Z",
                durationSeconds = 42.5f,
                totalQuestions = 4,
                correctAnswers = 3,
                mistakes = 1,
                score = 0.75f,
                passed = true,
                stepLog = new List<string> { "[00:00] Старт", "[00:42] Завершено" },
                source = ReportBuilder.Source,
                platform = "WindowsEditor"
            };

            string json = JsonUtility.ToJson(payload);
            foreach (string key in new[] { "userId", "startedAtUtc", "durationSeconds", "totalQuestions", "correctAnswers", "mistakes", "stepLog", "passed" })
                StringAssert.Contains("\"" + key + "\"", json, "Сервер перевіряє поле " + key);
            StringAssert.Contains("\"stepLog\":[\"[00:00] Старт\"", json, "List<string> серіалізується як JSON-масив.");

            var back = JsonUtility.FromJson<ReportPayload>(json);
            Assert.AreEqual(payload.userId, back.userId);
            Assert.AreEqual(payload.durationSeconds, back.durationSeconds);
            Assert.AreEqual(payload.correctAnswers, back.correctAnswers);
            Assert.AreEqual(payload.passed, back.passed);
            CollectionAssert.AreEqual(payload.stepLog, back.stepLog);

            Assert.IsTrue(JsonParser.TryParse("{\"id\":\"R-0007\",\"receivedAt\":\"2026-12-05T09:01:00.5Z\",\"totalReports\":7}",
                out ReportCreatedResponse created, out _));
            Assert.AreEqual("R-0007", created.id);
            Assert.AreEqual("Звіт не знайдено", JsonParser.ErrorFromBody("{\"error\":\"Звіт не знайдено\"}", "fallback"));
            Assert.AreEqual("fallback", JsonParser.ErrorFromBody("Internal Server Error", "fallback"));
        }

        // =====================================================================
        // ReportBuilder
        // =====================================================================

        [Test]
        public void ReportBuilder_CopiesWizardReport_ComputesScoreAndPassed()
        {
            var report = new WizardReport
            {
                userId = "  operator-7 ",
                startedAtUtc = "2026-12-05T10:00:00Z",
                durationSeconds = 63.27f,
                totalQuestions = 4,
                correctAnswers = 3,
                mistakes = 2,
                stepLog = new List<string> { "a", "b" }
            };
            DateTime sent = new DateTime(2026, 12, 5, 10, 1, 5, DateTimeKind.Utc);

            ReportPayload p = ReportBuilder.FromWizard(report, 0.75f, sent, "TestPlatform");

            Assert.AreEqual("operator-7", p.userId, "Пробіли обрізаються.");
            Assert.AreEqual("2026-12-05T10:00:00Z", p.startedAtUtc);
            Assert.AreEqual("2026-12-05T10:01:05Z", p.sentAtUtc);
            Assert.AreEqual(63.3f, p.durationSeconds, 1e-4f, "Тривалість округлюється до 0.1 с.");
            Assert.AreEqual(4, p.totalQuestions);
            Assert.AreEqual(3, p.correctAnswers);
            Assert.AreEqual(2, p.mistakes);
            Assert.AreEqual(0.75f, p.score, 1e-4f);
            Assert.IsTrue(p.passed, "3 з 4 = 75 % ≥ порогу 0.75.");
            Assert.AreEqual("TestPlatform", p.platform);
            Assert.AreEqual(ReportBuilder.Source, p.source);
            CollectionAssert.AreEqual(report.stepLog, p.stepLog);
            Assert.AreNotSame(report.stepLog, p.stepLog, "Журнал копіюється, а не ділиться.");

            Assert.IsFalse(ReportBuilder.FromWizard(report, 0.9f, sent).passed, "Вищий поріг — не допущено.");

            var empty = new WizardReport { userId = "", correctAnswers = 9, totalQuestions = 2, durationSeconds = -1f, stepLog = null };
            ReportPayload e = ReportBuilder.FromWizard(empty, 0.75f, sent);
            Assert.AreEqual(ReportBuilder.AnonymousUser, e.userId, "Порожній userId сервер відхилить — підставляємо anonymous.");
            Assert.AreEqual(2, e.correctAnswers, "Не більше, ніж питань.");
            Assert.AreEqual(0f, e.durationSeconds);
            Assert.AreEqual("2026-12-05T10:01:05Z", e.startedAtUtc);
            Assert.IsNotNull(e.stepLog);
            Assert.Throws<ArgumentNullException>(() => ReportBuilder.FromWizard(null, 0.75f, sent));
        }

        [Test]
        public void ReportBuilder_FromRealWizardRun_MatchesStateMachine()
        {
            DateTime t0 = new DateTime(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc);
            int calls = 0;
            var machine = new WizardStateMachine(WizardStateMachine.CreateDefaultSafetySteps(), () => t0.AddSeconds(3 * calls++));
            machine.Start("Тестовий оператор");
            machine.Next();
            machine.Submit(3); // помилка
            machine.Submit(0);
            for (int i = 0; i < 3; i++)
            {
                machine.Next();
                machine.Submit(machine.Current.correctOption);
            }
            machine.Next();
            Assert.IsTrue(machine.IsFinished);

            ReportPayload p = ReportBuilder.FromWizard(machine.Report, 0.75f, t0.AddMinutes(1));
            Assert.AreEqual("Тестовий оператор", p.userId);
            Assert.AreEqual(4, p.totalQuestions);
            Assert.AreEqual(3, p.correctAnswers);
            Assert.AreEqual(1, p.mistakes);
            Assert.IsTrue(p.passed);
            Assert.Greater(p.durationSeconds, 0f);
            Assert.AreEqual(machine.Report.stepLog.Count, p.stepLog.Count);
            StringAssert.Contains("Завершено", p.stepLog[p.stepLog.Count - 1]);
        }

        // =====================================================================
        // NetworkStatus (автомат станів)
        // =====================================================================

        [Test]
        public void NetworkStatus_Transitions_IdleLoadingSuccessErrorRetry()
        {
            var s = new NetworkStatus();
            var seen = new List<NetworkState>();
            s.Changed += x => seen.Add(x.State);

            Assert.AreEqual(NetworkState.Idle, s.State);
            Assert.IsFalse(s.Succeed("x"), "Без запиту успіху бути не може.");
            Assert.IsFalse(s.Fail(ApiErrorKind.Timeout, "x"));

            Assert.IsTrue(s.Begin("GET /a"));
            Assert.AreEqual(NetworkState.Loading, s.State);
            Assert.IsTrue(s.IsLoading);
            Assert.IsFalse(s.Begin("GET /b"), "Другий запит паралельно не запускається.");
            Assert.AreEqual("GET /a", s.Operation);

            Assert.IsTrue(s.Succeed("200 OK"));
            Assert.AreEqual(NetworkState.Success, s.State);
            Assert.IsFalse(s.Succeed("ще раз"), "Запізніла відповідь ігнорується.");

            Assert.IsTrue(s.Begin("GET /a"));
            Assert.AreEqual(1, s.Attempt, "Після успіху — знову перша спроба.");
            Assert.IsTrue(s.Fail(ApiErrorKind.ConnectionError, "refused"));
            Assert.AreEqual(NetworkState.Error, s.State);
            Assert.IsTrue(s.CanRetry);
            Assert.AreEqual(ApiErrorKind.ConnectionError, s.ErrorKind);

            Assert.IsTrue(s.Begin("GET /a"), "Повтор після помилки.");
            Assert.AreEqual(2, s.Attempt);
            StringAssert.Contains("спроба 2", s.Message);
            Assert.IsFalse(s.CanRetry);
            Assert.IsTrue(s.Fail(ApiErrorKind.None, "?"));
            Assert.AreEqual(ApiErrorKind.ConnectionError, s.ErrorKind, "Fail без типу = помилка з'єднання.");

            s.Reset();
            Assert.AreEqual(NetworkState.Idle, s.State);
            Assert.AreEqual(1, s.SuccessCount);
            Assert.AreEqual(2, s.ErrorCount);
            CollectionAssert.AreEqual(new[]
            {
                NetworkState.Loading, NetworkState.Success, NetworkState.Loading, NetworkState.Error,
                NetworkState.Loading, NetworkState.Error, NetworkState.Idle
            }, seen);
        }

        [Test]
        public void NetworkStatus_CompleteFromApiResult_AndTitles()
        {
            var s = new NetworkStatus();
            s.Begin("GET /x");
            s.Complete(ApiResult<TelemetryData>.Ok(new TelemetryData(), 200, "{}", 12));
            Assert.AreEqual(NetworkState.Success, s.State);
            StringAssert.Contains("200 OK, 12 мс", s.Message);

            s.Begin("GET /x");
            s.Complete(ApiResult<TelemetryData>.Fail(ApiErrorKind.HttpError, "Верстат не знайдено", 404));
            Assert.AreEqual(NetworkState.Error, s.State);
            Assert.AreEqual(ApiErrorKind.HttpError, s.ErrorKind);
            Assert.AreEqual("HTTP 404: Верстат не знайдено", s.Message);

            Assert.AreEqual("ТАЙМ-АУТ", NetworkStatus.Title(NetworkState.Error, ApiErrorKind.Timeout));
            Assert.AreEqual("НЕМАЄ З'ЄДНАННЯ", NetworkStatus.Title(NetworkState.Error, ApiErrorKind.ConnectionError));
            Assert.AreEqual("ПОМИЛКА HTTP", NetworkStatus.Title(NetworkState.Error, ApiErrorKind.HttpError));
            Assert.AreEqual("ЗАВАНТАЖЕННЯ", NetworkStatus.Title(NetworkState.Loading));
            Assert.AreEqual("УСПІХ", NetworkStatus.Title(NetworkState.Success));
            StringAssert.StartsWith("Сервер недоступний", ApiResult<int>.DescribeError(ApiErrorKind.ConnectionError, 0, "Cannot connect"));
            StringAssert.StartsWith("Тайм-аут", ApiResult<int>.DescribeError(ApiErrorKind.Timeout, 0, ""));
        }

        [Test]
        public void NetworkStatusView_ColorsTextAndRetryFollowState()
        {
            var go = Track(new GameObject("StatusView"));
            var view = go.AddComponent<NetworkStatusView>();
            view.indicator = NewChild<Image>(go, "Indicator");
            view.titleText = NewChild<Text>(go, "Title");
            view.messageText = NewChild<Text>(go, "Message");
            view.retryButton = NewChild<Button>(go, "Retry");

            var s = new NetworkStatus();
            view.Bind(s);
            Assert.AreEqual(view.idleColor, view.indicator.color);
            Assert.IsFalse(view.retryButton.gameObject.activeSelf);

            s.Begin("GET /api/machines");
            Assert.AreEqual("ЗАВАНТАЖЕННЯ", view.titleText.text);
            Assert.AreEqual(view.loadingColor, view.titleText.color);
            StringAssert.Contains("GET /api/machines", view.messageText.text);

            s.Fail(ApiErrorKind.Timeout, "Тайм-аут: сервер не відповів");
            Assert.AreEqual(view.errorColor, view.indicator.color);
            Assert.AreEqual("ТАЙМ-АУТ", view.titleText.text);
            Assert.IsTrue(view.retryButton.gameObject.activeSelf, "При помилці з'являється «Повторити».");

            s.Begin("GET /api/machines");
            s.Succeed("ok");
            Assert.AreEqual(view.successColor, view.indicator.color);
            Assert.IsFalse(view.retryButton.gameObject.activeSelf);
        }

        // =====================================================================
        // ApiClient
        // =====================================================================

        [Test]
        public void ApiClient_BuildUrl_BaseTrimmed_DebugQueryAppended()
        {
            var c = new ApiClient("http://localhost:3000/ ", 5);
            Assert.AreEqual("http://localhost:3000/api/machines", c.BuildUrl("/api/machines"));
            Assert.AreEqual("http://localhost:3000/api/machines", c.BuildUrl("api/machines"));

            var d = new ApiClient("http://localhost:3000", 0, "?delay=2000");
            Assert.AreEqual(1, d.TimeoutSeconds, "Тайм-аут щонайменше 1 с.");
            Assert.AreEqual("http://localhost:3000/api/health?delay=2000", d.BuildUrl("api/health"));
            Assert.AreEqual("http://localhost:3000/api/x?a=1&delay=2000", d.BuildUrl("api/x?a=1"));
            Assert.AreEqual("https://bank.gov.ua/x?json&delay=2000", d.BuildUrl("https://bank.gov.ua/x?json"));

            Assert.AreEqual("http://localhost:3000", new ApiClient(null).BaseUrl, "Порожня адреса → типова.");
        }

        /// <summary>Помилковий шлях: на порту 1 ніхто не слухає → ConnectionError, без винятків.</summary>
        [UnityTest]
        public IEnumerator ApiClient_WrongPort_ReturnsConnectionError()
        {
            var client = new ApiClient("http://127.0.0.1:1", 5);
            ApiResult<HealthResponse> result = null;
            yield return client.Get<HealthResponse>("api/health", r => result = r);

            Assert.IsNotNull(result);
            Assert.IsFalse(result.Success);
            Assert.AreEqual(ApiErrorKind.ConnectionError, result.ErrorKind, result.ToString());
            Assert.AreEqual(0, result.StatusCode, "Відповіді не було — коду немає.");
            StringAssert.StartsWith("Сервер недоступний", result.Describe());
            Assert.AreEqual("GET", result.Method);
            StringAssert.Contains("127.0.0.1:1/api/health", result.Url);
        }

        /// <summary>Дашборд з неправильним портом: індикатор червоний «НЕМАЄ З'ЄДНАННЯ» і кнопка «Повторити».</summary>
        [UnityTest]
        public IEnumerator Dashboard_WrongPort_ShowsErrorStateAndRetry()
        {
            var config = Track(ScriptableObject.CreateInstance<ApiConfig>());
            config.baseUrl = "http://127.0.0.1:1";
            config.timeoutSeconds = 5;
            config.refreshIntervalSeconds = 60f;

            var go = Track(new GameObject("Dashboard"));
            go.SetActive(false);
            var dashboard = go.AddComponent<TelemetryDashboard>();
            dashboard.config = config;
            var viewGo = new GameObject("Status");
            viewGo.transform.SetParent(go.transform, false);
            var view = viewGo.AddComponent<NetworkStatusView>();
            view.indicator = NewChild<Image>(viewGo, "Indicator");
            view.titleText = NewChild<Text>(viewGo, "Title");
            view.retryButton = NewChild<Button>(viewGo, "Retry");
            dashboard.statusView = view;
            dashboard.updatedText = NewChild<Text>(go, "Updated");
            go.SetActive(true); // Start → перший запит

            yield return WaitUntil(() => dashboard.Status.State == NetworkState.Error, 15f);

            Assert.AreEqual(NetworkState.Error, dashboard.Status.State, dashboard.Status.Message);
            Assert.AreEqual(ApiErrorKind.ConnectionError, dashboard.Status.ErrorKind);
            Assert.AreEqual("НЕМАЄ З'ЄДНАННЯ", view.titleText.text);
            Assert.AreEqual(view.errorColor, view.titleText.color);
            Assert.IsTrue(view.retryButton.gameObject.activeSelf);
            Assert.AreEqual(0, dashboard.Machines.Count);
            StringAssert.Contains("застарілі", dashboard.updatedText.text);

            // «Повторити» запускає новий запит (спроба 2) і знову завершується помилкою.
            view.retryButton.onClick.Invoke();
            Assert.AreEqual(NetworkState.Loading, dashboard.Status.State);
            Assert.AreEqual(2, dashboard.Status.Attempt);
            yield return WaitUntil(() => dashboard.Status.State == NetworkState.Error, 15f);
            Assert.AreEqual(2, dashboard.Status.ErrorCount);
        }

        /// <summary>Підписка на Lab3.SafetyWizard.Completed: завершення візарда одразу запускає POST.</summary>
        [UnityTest]
        public IEnumerator ReportSender_WizardCompleted_StartsPost_ErrorWhenServerDown()
        {
            var config = Track(ScriptableObject.CreateInstance<ApiConfig>());
            config.baseUrl = "http://127.0.0.1:1";

            var go = Track(new GameObject("Wizard+Sender"));
            go.SetActive(false);
            var wizard = go.AddComponent<SafetyWizard>();
            wizard.saveReportToFile = false;
            var sender = go.AddComponent<ReportSender>();
            sender.config = config;
            sender.wizard = wizard;
            sender.resultText = NewChild<Text>(go, "Result");
            go.SetActive(true);
            yield return null; // Start → Initialize і підписка

            wizard.StartWizard();
            wizard.Next();
            for (int i = 0; i < wizard.Machine.TotalQuestions; i++)
            {
                wizard.SubmitAnswer(wizard.Machine.Current.correctOption);
                wizard.Next();
            }
            Assert.IsTrue(wizard.IsFinished);

            Assert.AreEqual(NetworkState.Loading, sender.Status.State, "Completed → Send → Loading.");
            Assert.IsNotNull(sender.LastPayload);
            Assert.AreEqual(wizard.LastReport.correctAnswers, sender.LastPayload.correctAnswers);
            Assert.IsTrue(sender.LastPayload.passed);

            yield return WaitUntil(() => !sender.Status.IsLoading, 15f);
            Assert.AreEqual(NetworkState.Error, sender.Status.State);
            Assert.AreEqual(ApiErrorKind.ConnectionError, sender.LastResult.ErrorKind);
            StringAssert.Contains("НЕ надіслано", sender.resultText.text);
        }

        // ---------- Допоміжні ----------

        public static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float end = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < end)
                yield return null;
        }

        private static T NewChild<T>(GameObject parent, string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            if (typeof(T) == typeof(Button))
                go.AddComponent<Image>();
            var component = go.AddComponent<T>();
            if (component is Button button)
                button.targetGraphic = go.GetComponent<Image>();
            return component;
        }
    }
}
