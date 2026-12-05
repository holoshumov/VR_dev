using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lab5.Tests
{
    /// <summary>
    /// Інтеграційні тести з СПРАВЖНІМ mock-сервером: тест сам запускає node lab5/server/server.js
    /// на окремому порту (3057) з тимчасовим файлом звітів і виконує реальні GET/POST через ApiClient.
    /// Якщо Node.js або npm install відсутні — тести пропускаються (Assert.Ignore), а не падають.
    /// </summary>
    public class Lab5ServerIntegrationTests
    {
        private const int Port = 3057;
        private LocalMockServer server;
        private string reportsFile;
        private string skipReason;

        private string BaseUrl => "http://127.0.0.1:" + Port;

        [OneTimeSetUp]
        public void StartServer()
        {
            if (LocalMockServer.FindNode() == null)
            {
                skipReason = "Node.js не знайдено в PATH — інтеграційні тести пропущено.";
                return;
            }
            if (!LocalMockServer.IsInstalled())
            {
                skipReason = "Не виконано npm install у lab5/server — інтеграційні тести пропущено.";
                return;
            }
            if (LocalMockServer.IsPortOpen(Port))
            {
                skipReason = "Порт " + Port + " зайнятий іншим процесом.";
                return;
            }

            reportsFile = Path.Combine(Path.GetTempPath(), "lab5-test-reports-" + System.Diagnostics.Process.GetCurrentProcess().Id + ".json");
            if (File.Exists(reportsFile))
                File.Delete(reportsFile);
            server = LocalMockServer.Start(Port, reportsFile);
            if (!server.WaitUntilListening(15000))
                skipReason = "Mock-сервер не запустився:\n" + server.Output;
        }

        [OneTimeTearDown]
        public void StopServer()
        {
            if (server != null)
            {
                Debug.Log("[Lab5][tests] Журнал mock-сервера:\n" + server.Output);
                server.Dispose();
            }
            if (reportsFile != null && File.Exists(reportsFile))
                File.Delete(reportsFile);
        }

        [SetUp]
        public void RequireServer()
        {
            if (skipReason != null)
                Assert.Ignore(skipReason);
        }

        [UnityTest]
        public IEnumerator Get_Health_MachinesAndTelemetry_RealServer()
        {
            var client = new ApiClient(BaseUrl, 5);

            ApiResult<HealthResponse> health = null;
            yield return client.Get<HealthResponse>("api/health", r => health = r);
            Assert.IsTrue(health.Success, health.ToString());
            Assert.AreEqual(200, health.StatusCode);
            Assert.AreEqual("ok", health.Data.status);

            ApiResult<MachineListResponse> list = null;
            yield return client.Get<MachineListResponse>("api/machines", r => list = r);
            Assert.IsTrue(list.Success, list.ToString());
            Assert.AreEqual(3, list.Data.machines.Count);
            Assert.AreEqual("lathe-01", list.Data.machines[0].id);
            StringAssert.Contains("Токарний", list.Data.machines[0].name);

            ApiResult<TelemetryData> first = null;
            yield return client.Get<TelemetryData>("api/machines/lathe-01/telemetry", r => first = r);
            Assert.IsTrue(first.Success, first.ToString());
            TelemetryData t = first.Data;
            Assert.AreEqual("lathe-01", t.machineId);
            Assert.That(t.temperature, Is.InRange(20f, 100f));
            Assert.That(t.vibration, Is.InRange(0f, 10f));
            Assert.That(t.rpm, Is.GreaterThanOrEqualTo(0));
            CollectionAssert.Contains(new[] { "running", "idle", "warning" }, t.status);
            Assert.IsFalse(string.IsNullOrEmpty(t.timestamp));

            // Дані динамічні: через якийсь час — новий timestamp.
            yield return new WaitForSecondsRealtime(0.05f);
            ApiResult<TelemetryData> second = null;
            yield return client.Get<TelemetryData>("api/machines/lathe-01/telemetry", r => second = r);
            Assert.IsTrue(second.Success);
            Assert.AreNotEqual(t.timestamp, second.Data.timestamp);
        }

        [UnityTest]
        public IEnumerator Get_UnknownMachine_Http404_WithServerMessage()
        {
            var client = new ApiClient(BaseUrl, 5);
            ApiResult<TelemetryData> r = null;
            yield return client.Get<TelemetryData>("api/machines/no-such/telemetry", x => r = x);

            Assert.AreEqual(ApiErrorKind.HttpError, r.ErrorKind);
            Assert.AreEqual(404, r.StatusCode);
            StringAssert.Contains("no-such", r.ErrorMessage, "Повідомлення взято з JSON {\"error\": ...}.");
        }

        [UnityTest]
        public IEnumerator DebugQuery_Fail503_IsHttpError_Delay_IsTimeout()
        {
            ApiResult<HealthResponse> failed = null;
            yield return new ApiClient(BaseUrl, 5, "fail=503").Get<HealthResponse>("api/health", r => failed = r);
            Assert.AreEqual(ApiErrorKind.HttpError, failed.ErrorKind);
            Assert.AreEqual(503, failed.StatusCode);

            ApiResult<HealthResponse> slow = null;
            float t0 = Time.realtimeSinceStartup;
            yield return new ApiClient(BaseUrl, 1, "delay=4000").Get<HealthResponse>("api/health", r => slow = r);
            Assert.AreEqual(ApiErrorKind.Timeout, slow.ErrorKind, slow.ToString());
            Assert.Less(Time.realtimeSinceStartup - t0, 3.5f, "Клієнт не чекає довше за свій тайм-аут.");
        }

        [UnityTest]
        public IEnumerator Dashboard_RefreshesFromServer_ShowsTelemetryAndSwitchesMachine()
        {
            var config = ScriptableObject.CreateInstance<ApiConfig>();
            config.baseUrl = BaseUrl;
            config.refreshIntervalSeconds = 60f;
            var go = new GameObject("Dashboard");
            go.SetActive(false);
            try
            {
                var d = go.AddComponent<TelemetryDashboard>();
                d.config = config;
                d.machineButtons = new[] { NewButton(go, "M1"), NewButton(go, "M2"), NewButton(go, "M3"), NewButton(go, "M4") };
                d.temperatureText = NewText(go, "Temp");
                d.rpmText = NewText(go, "Rpm");
                d.vibrationText = NewText(go, "Vib");
                d.machineStatusText = NewText(go, "Status");
                d.machineTitleText = NewText(go, "Title");
                go.SetActive(true); // Start → GET /api/machines → GET telemetry

                yield return Lab5UnitTests.WaitUntil(() => d.RefreshCount > 0 || d.Status.State == NetworkState.Error, 15f);
                Assert.AreEqual(NetworkState.Success, d.Status.State, d.Status.Message);
                Assert.AreEqual(3, d.Machines.Count);
                Assert.AreEqual("lathe-01", d.SelectedId);
                Assert.IsTrue(d.machineButtons[2].gameObject.activeSelf);
                Assert.IsFalse(d.machineButtons[3].gameObject.activeSelf, "Зайвий слот прихований.");
                Assert.AreEqual(d.machineSelectedColor, d.machineButtons[0].targetGraphic.color);
                StringAssert.EndsWith("°C", d.temperatureText.text);
                StringAssert.Contains("об/хв", d.rpmText.text);
                StringAssert.Contains("Токарний", d.machineTitleText.text);

                d.machineButtons[1].onClick.Invoke(); // кнопка «Фрезерний»
                yield return Lab5UnitTests.WaitUntil(() => d.RefreshCount > 1, 15f);
                Assert.AreEqual("mill-02", d.LastTelemetry.machineId);
                Assert.AreEqual(d.machineSelectedColor, d.machineButtons[1].targetGraphic.color);
                Assert.AreEqual(d.machineButtonColor, d.machineButtons[0].targetGraphic.color);
            }
            finally
            {
                Object.Destroy(go);
                Object.Destroy(config);
            }
        }

        [UnityTest]
        public IEnumerator Post_Report_Returns201_StoredOnServer()
        {
            var config = ScriptableObject.CreateInstance<ApiConfig>();
            config.baseUrl = BaseUrl;
            var go = new GameObject("Sender");
            try
            {
                var sender = go.AddComponent<ReportSender>();
                sender.config = config;
                sender.resultText = NewText(go, "Result");
                var report = new Lab3.WizardReport
                {
                    userId = "integration-test",
                    startedAtUtc = "2026-12-05T10:00:00Z",
                    durationSeconds = 31.4f,
                    totalQuestions = 4,
                    correctAnswers = 4,
                    mistakes = 0,
                    stepLog = { "[00:00] Старт", "[00:31] Завершено" }
                };
                ReportPayload payload = ReportBuilder.FromWizard(report, 0.75f, System.DateTime.UtcNow);

                yield return sender.SendRoutine(payload);

                ApiResult<ReportCreatedResponse> r = sender.LastResult;
                Assert.IsTrue(r.Success, r.ToString());
                Assert.AreEqual(201, r.StatusCode);
                Assert.IsTrue(Regex.IsMatch(r.Data.id, @"^R-\d{4}$"), r.Data.id);
                Assert.AreEqual(NetworkState.Success, sender.Status.State);
                StringAssert.Contains(r.Data.id, sender.resultText.text);

                // Звіт справді збережено: є в GET /api/reports і у файлі на диску.
                ApiResult<ReportListResponse> list = null;
                yield return new ApiClient(BaseUrl).Get<ReportListResponse>("api/reports", x => list = x);
                Assert.IsTrue(list.Success);
                ReportPayloadWithId stored = list.Data.reports.Find(x => x.id == r.Data.id);
                Assert.IsNotNull(stored);
                Assert.AreEqual("integration-test", stored.userId);
                Assert.AreEqual(4, stored.correctAnswers);
                Assert.AreEqual(2, stored.stepLog.Count);
                StringAssert.Contains(r.Data.id, File.ReadAllText(reportsFile));
            }
            finally
            {
                Object.Destroy(go);
                Object.Destroy(config);
            }
        }

        [UnityTest]
        public IEnumerator Post_InvalidReport_Http400_WithValidationMessage()
        {
            var bad = new ReportPayload { userId = "x", startedAtUtc = "not a date", totalQuestions = 1, correctAnswers = 5 };
            ApiResult<ReportCreatedResponse> r = null;
            yield return new ApiClient(BaseUrl).Post<ReportPayload, ReportCreatedResponse>("api/reports", bad, x => r = x);

            Assert.AreEqual(ApiErrorKind.HttpError, r.ErrorKind);
            Assert.AreEqual(400, r.StatusCode);
            StringAssert.Contains("correctAnswers", r.ErrorMessage);
            StringAssert.Contains("startedAtUtc", r.ErrorMessage);
        }

        // ---------- Моделі лише для перевірки GET /api/reports ----------

        [System.Serializable]
        private class ReportPayloadWithId : ReportPayload
        {
            public string id;
            public string receivedAt;
        }

        [System.Serializable]
        private class ReportListResponse
        {
            public System.Collections.Generic.List<ReportPayloadWithId> reports = new System.Collections.Generic.List<ReportPayloadWithId>();
            public int count;
        }

        private static Text NewText(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go.AddComponent<Text>();
        }

        private static Button NewButton(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var image = go.AddComponent<Image>();
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            NewText(go, "Label");
            return button;
        }
    }
}
