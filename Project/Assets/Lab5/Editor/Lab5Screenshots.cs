using System;
using System.IO;
using Lab2.EditorTools;
using Lab3;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using Object = UnityEngine.Object;

namespace Lab5.EditorTools
{
    /// <summary>
    /// Скріншоти лаби 5 (PNG 1920×1080) з РЕАЛЬНИМИ запитами до mock-сервера, без Play Mode:
    /// скрипт сам запускає node server.js (порт 3000), виконує корутини дашборда синхронно (EditorRequestRunner)
    /// і рендерить камеру в RenderTexture, як у Lab2/Lab3. Стани «помилка з'єднання», «HTTP 503», «тайм-аут»
    /// отримані справжніми запитами (сервер зупинено / ?fail=503 / ?delay=7000). Стан «завантаження» —
    /// момент між Begin і відповіддю (його неможливо «зловити» синхронно, тому він виставляється викликом Begin).
    /// Запуск: меню "Lab5/Capture Screenshots" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab5.EditorTools.Lab5Screenshots.Capture -quit
    /// </summary>
    public static class Lab5Screenshots
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const float EyeHeight = 1.6f;
        private const int Port = 3000;

        [MenuItem("Lab5/Capture Screenshots")]
        public static void Capture()
        {
            if (!File.Exists(Lab5Builder.ScenePath))
                throw new FileNotFoundException("[Lab5] Сцену не знайдено, спочатку виконайте Lab5/Build All: " + Lab5Builder.ScenePath);
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (LocalMockServer.IsPortOpen(Port))
                throw new InvalidOperationException("[Lab5] Порт " + Port + " уже зайнятий — зупиніть свій npm start перед скріншотами.");

            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab5/screenshots"));
            string logPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Logs/lab5-server-screenshots.log"));
            string reportsFile = Path.Combine(Path.GetTempPath(), "lab5-screenshots-reports.json");
            Directory.CreateDirectory(outputDir);
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            if (File.Exists(reportsFile))
                File.Delete(reportsFile);

            EditorSceneManager.OpenScene(Lab5Builder.ScenePath, OpenSceneMode.Single);
            XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
            var dashboard = Object.FindFirstObjectByType<TelemetryDashboard>();
            var sender = Object.FindFirstObjectByType<ReportSender>();
            var rates = Object.FindFirstObjectByType<ExchangeRatesWidget>();
            var wizard = Object.FindFirstObjectByType<SafetyWizard>();
            var panel = Object.FindFirstObjectByType<SpatialPanel>();
            var form = Object.FindFirstObjectByType<SettingsForm>();
            if (origin == null || dashboard == null || sender == null || wizard == null || panel == null || form == null)
                throw new MissingReferenceException("[Lab5] У сцені бракує XR Origin / TelemetryDashboard / ReportSender / SafetyWizard / SpatialPanel");

            var vignette = Object.FindFirstObjectByType<TunnelingVignetteController>();
            if (vignette != null)
                vignette.gameObject.SetActive(false);

            ApiConfig config = dashboard.config;
            string savedQuery = config.debugQuery;
            int savedTimeout = config.timeoutSeconds;
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            LocalMockServer server = null;
            string serverLog = "";

            try
            {
                server = StartServer(reportsFile);
                Transform head = origin.Camera.transform;
                Vector3 dashFront = Lab5Builder.DashboardViewPoint + (Lab5Builder.DashboardPosition - Lab5Builder.DashboardViewPoint) * 0.15f;
                Vector3 dashLook = Lab5Builder.DashboardPosition + Vector3.down * 0.05f;

                dashboard.Initialize();
                // sender.Initialize() не викликаємо до кінця візарда: інакше подія Completed запустила б корутину в редакторі.
                if (rates != null)
                {
                    rates.Initialize();
                    EditorRequestRunner.Run(rates.LoadRoutine(), 20000); // інтернет може бути відсутній — тоді індикатор червоний
                }

                // 01 — живі дані: список верстатів + телеметрія токарного верстата.
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                PoseHead(origin, dashFront, dashLook);
                ShotFromHead(outputDir, "01_dashboard_live_lathe.png", head, 62f);

                // 02 — інший верстат (кнопка зі списку) і ще одне оновлення: значення змінились.
                dashboard.SetSelected(1);
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                ShotFromHead(outputDir, "02_dashboard_mill_selected.png", head, 62f);
                dashboard.SetSelected(2);
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                ShotFromHead(outputDir, "03_dashboard_press_selected.png", head, 62f);
                dashboard.SetSelected(0);

                // 04 — стан «завантаження» (жовтий): запит почався, відповіді ще немає.
                dashboard.Status.Begin("GET /api/machines/lathe-01/telemetry");
                ShotFromHead(outputDir, "04_status_loading.png", head, 62f);
                dashboard.Status.Succeed("скинуто після скріншота");

                // 05 — HTTP-помилка: сервер відповідає 503 (?fail=503).
                config.debugQuery = "fail=503";
                dashboard.ResetClient();
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                ShotFromHead(outputDir, "05_status_http_error_503.png", head, 62f);

                // 06 — тайм-аут: сервер «думає» 7 с, а клієнт чекає 2 с (?delay=7000, timeout=2).
                config.debugQuery = "delay=7000";
                config.timeoutSeconds = 2;
                dashboard.ResetClient();
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                ShotFromHead(outputDir, "06_status_timeout.png", head, 62f);
                config.debugQuery = savedQuery;
                config.timeoutSeconds = savedTimeout;
                dashboard.ResetClient();

                // 07 — сервер зупинено: connection refused → «НЕМАЄ З'ЄДНАННЯ» + кнопка «Повторити».
                serverLog += server.Output;
                server.Dispose();
                server = null;
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                ShotFromHead(outputDir, "07_status_connection_refused.png", head, 62f);

                // 08 — «Повторити» після запуску сервера: знову успіх.
                server = StartServer(reportsFile);
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                ShotFromHead(outputDir, "08_status_retry_success.png", head, 62f);

                // 09–10 — візард інструктажу на планшеті → звіт POST /api/reports → 201 + id.
                DateTime t0 = new DateTime(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc);
                int tick = 0;
                wizard.saveReportToFile = false;
                wizard.SetClock(() => t0.AddSeconds(5 * tick++));
                form.Initialize();
                WorkshopSettings settings = WorkshopSettings.Defaults();
                settings.operatorName = "Голошумов В.";
                form.SetValues(settings);
                sender.SetClock(() => t0.AddMinutes(1));

                Vector3 start = Lab2Builder.RigStart;
                PoseHead(origin, start, start + new Vector3(0f, 1.25f, 1f));
                panel.ShowPage(1);
                panel.PlaceInFrontOfHead();
                panel.panelRoot.SetActive(true);
                wizard.StartWizard();
                wizard.Next();
                wizard.SubmitAnswer(1); // одна помилка
                wizard.SubmitAnswer(0);
                for (int i = 0; i < 3; i++)
                {
                    wizard.Next();
                    wizard.SubmitAnswer(wizard.Machine.Current.correctOption);
                }
                wizard.Next(); // «Завершити» → Lab3 формує WizardReport
                // У редакторі корутини не крутяться, тому відправку, яку в грі запускає подія Completed,
                // виконуємо тим самим кодом синхронно.
                ReportPayload payload = ReportBuilder.FromWizard(wizard.LastReport, wizard.passThreshold, t0.AddMinutes(1));
                EditorRequestRunner.Run(sender.SendRoutine(payload));
                Debug.Log("[Lab5] Надісланий JSON:\n" + JsonUtility.ToJson(payload, true));
                ShotFromHead(outputDir, "09_tablet_wizard_report_sent.png", head, 60f);

                panel.Close();
                PoseHead(origin, dashFront, dashLook);
                ShotFromHead(outputDir, "10_dashboard_report_post_success.png", head, 62f);

                // 11 — сервер недоступний під час відправки: помилка + «Надіслати повторно».
                serverLog += server.Output;
                server.Dispose();
                server = null;
                EditorRequestRunner.Run(sender.SendRoutine(payload));
                ShotFromHead(outputDir, "11_report_post_error.png", head, 62f);

                // 12 — загальний план: дашборд ліворуч, стенд і верстат праворуч.
                server = StartServer(reportsFile);
                EditorRequestRunner.Run(dashboard.RefreshRoutine());
                EditorRequestRunner.Run(sender.SendRoutine(payload)); // повтор — звіт R-0002
                Shot(outputDir, "12_overview.png", new Vector3(-0.2f, 3.2f, -6.3f), new Vector3(-1.2f, 1.1f, 0.2f), 65f);
            }
            finally
            {
                if (server != null)
                {
                    serverLog += server.Output;
                    server.Dispose();
                }
                File.WriteAllText(logPath, serverLog);
                config.debugQuery = savedQuery;
                config.timeoutSeconds = savedTimeout;
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                EditorSceneManager.OpenScene(Lab5Builder.ScenePath, OpenSceneMode.Single); // відкидаємо тимчасові зміни
            }

            Debug.Log("[Lab5] Скріншоти збережено в " + outputDir + "; журнал сервера: " + logPath);
        }

        private static LocalMockServer StartServer(string reportsFile)
        {
            LocalMockServer server = LocalMockServer.Start(Port, reportsFile);
            if (!server.WaitUntilListening(15000))
                throw new InvalidOperationException("[Lab5] Mock-сервер не запустився:\n" + server.Output);
            return server;
        }


        private static void PoseHead(XROrigin origin, Vector3 feet, Vector3 lookAt)
        {
            feet.y = 0f;
            origin.transform.position = feet;
            Transform head = origin.Camera.transform;
            head.position = feet + Vector3.up * EyeHeight;
            head.rotation = Quaternion.LookRotation(lookAt - head.position, Vector3.up);

            Vector3 flat = head.forward;
            flat.y = 0f;
            Quaternion yaw = Quaternion.LookRotation(flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.forward);
            foreach (Transform child in origin.transform.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Left Controller")
                    child.SetPositionAndRotation(feet + yaw * new Vector3(-0.22f, 1.2f, 0.3f), yaw * Quaternion.Euler(25f, 0f, 0f));
                else if (child.name == "Right Controller")
                    child.SetPositionAndRotation(feet + yaw * new Vector3(0.22f, 1.2f, 0.3f), yaw * Quaternion.Euler(25f, 0f, 0f));
            }
        }

        private static void ShotFromHead(string dir, string file, Transform head, float fov) =>
            Shot(dir, file, head.position, head.position + head.forward, fov);

        private static void Shot(string dir, string file, Vector3 position, Vector3 target, float fov)
        {
            Canvas.ForceUpdateCanvases();

            var camGo = new GameObject("TEMP_ScreenshotCamera");
            camGo.transform.position = position;
            camGo.transform.LookAt(target);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.aspect = (float)Width / Height;
            camGo.AddComponent<UniversalAdditionalCameraData>();

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                string path = Path.Combine(dir, file);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log("[Lab5] Скріншот: " + path);
            }
            finally
            {
                RenderTexture.active = previous;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
