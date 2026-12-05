using System.Collections.Generic;
using System.IO;
using Lab2.EditorTools;
using Lab3;
using Lab3.EditorTools;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Object = UnityEngine.Object;

namespace Lab5.EditorTools
{
    /// <summary>
    /// Автоматична збірка лабораторної роботи №5 (REST API і телеметрія):
    /// ассет ApiConfig → копія VR-сцени Lab3 (цех, XR Origin, планшет з візардом) → дашборд телеметрії
    /// (World Space Canvas), ReportSender, підписаний на SafetyWizard.Completed, індикатор статусу на планшеті →
    /// Build Settings (сцена ДОДАЄТЬСЯ, сцени інших лаб лишаються).
    /// Запуск: меню "Lab5/Build All" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab5.EditorTools.Lab5Builder.BuildAll -quit
    /// </summary>
    public static class Lab5Builder
    {
        public const string RootFolder = "Assets/Lab5";
        public const string DataFolder = RootFolder + "/Data";
        public const string ScenesFolder = RootFolder + "/Scenes";
        public const string ScenePath = ScenesFolder + "/Lab5_Telemetry.unity";
        public const string ConfigPath = DataFolder + "/ApiConfig.asset";

        // Дашборд: 1600×1000 px × 0.001 = 1.6 × 1.0 м, ліворуч-попереду від старту (вільна частина цеху).
        public const float DashWidth = 1600f;
        public const float DashHeight = 1000f;
        public const float DashScale = 0.001f;
        public static readonly Vector3 DashboardPosition = new Vector3(-2.3f, 1.55f, -1.4f);
        /// <summary>Точка, з якої зручно дивитися на дашборд (і куди веде якір телепорту).</summary>
        public static readonly Vector3 DashboardViewPoint = new Vector3(-1.45f, 0f, -2.9f);

        private static readonly Color DividerColor = new Color(0.20f, 0.25f, 0.34f);

        [MenuItem("Lab5/Build All")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[Lab5] Збірку скасовано користувачем.");
                return;
            }

            Debug.Log("[Lab5] Початок збірки лабораторної роботи №5...");
            if (!File.Exists(Lab3Builder.ScenePath))
            {
                Debug.Log("[Lab5] Сцени Lab3 немає — спочатку будую її (Lab3Builder.BuildAll).");
                Lab3Builder.BuildAll();
            }

            EnsureFolder(DataFolder);
            EnsureFolder(ScenesFolder);
            ApiConfig config = CreateConfig();

            if (File.Exists(ScenePath))
                AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(Lab3Builder.ScenePath, ScenePath))
                throw new IOException("[Lab5] Не вдалося скопіювати сцену Lab3 у " + ScenePath);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildScene(config);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("[Lab5] Не вдалося зберегти сцену " + ScenePath);
            Debug.Log("[Lab5] Сцену збережено: " + ScenePath);

            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Lab5] Збірку завершено успішно.");
        }

        /// <summary>Додає сцену Lab5 у кінець Build Settings, не чіпаючи сцени інших лаб.</summary>
        public static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == ScenePath)
                {
                    s.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    Debug.Log("[Lab5] Сцена вже є в Build Settings.");
                    return;
                }
            }
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Lab5] Build Settings: додано " + ScenePath + " (усього сцен: " + scenes.Count + ").");
        }

        /// <summary>ApiConfig.asset (оновлюється «на місці», GUID не змінюється).</summary>
        private static ApiConfig CreateConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ApiConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ApiConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            config.baseUrl = "http://localhost:3000";
            config.timeoutSeconds = 5;
            config.refreshIntervalSeconds = 5f;
            config.debugQuery = "";
            EditorUtility.SetDirty(config);
            return config;
        }

        // =====================================================================
        // Сцена
        // =====================================================================

        private static void BuildScene(ApiConfig config)
        {
            XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
            if (origin == null || origin.Camera == null)
                throw new MissingComponentException("[Lab5] У сцені Lab3 немає XR Origin з камерою");
            Camera head = origin.Camera;

            var wizard = Object.FindFirstObjectByType<SafetyWizard>(FindObjectsInactive.Include);
            if (wizard == null)
                throw new MissingComponentException("[Lab5] У сцені Lab3 немає SafetyWizard");

            var root = new GameObject("Lab5 Telemetry Dashboard");
            root.transform.position = DashboardPosition;
            Vector3 away = DashboardPosition - (DashboardViewPoint + Vector3.up * DashboardPosition.y);
            away.y = 0f;
            root.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up); // лицем до глядача

            CreateStandPost(root.transform);
            Canvas canvas = Lab3Ui.CreateWorldCanvas("DashboardCanvas", root.transform, DashWidth, DashHeight, DashScale, head);
            Transform c = canvas.transform;
            Lab3Ui.CreateImage("Background", c, 0f, 0f, DashWidth, DashHeight, Lab3Ui.PanelColor, true);

            TelemetryDashboard dashboard = root.AddComponent<TelemetryDashboard>();
            dashboard.config = config;
            BuildTelemetrySection(dashboard, c);

            ReportSender sender = root.AddComponent<ReportSender>();
            sender.config = config;
            sender.wizard = wizard;
            NetworkStatusView dashReportView = BuildReportSection(sender, c);
            NetworkStatusView tabletView = BuildTabletReportStatus(wizard);
            sender.statusViews = tabletView != null ? new[] { dashReportView, tabletView } : new[] { dashReportView };

            ExchangeRatesWidget rates = root.AddComponent<ExchangeRatesWidget>();
            BuildRatesSection(rates, c);

            CreateDashboardAnchor();
            RetitleStandBoard();
            Debug.Log("[Lab5] Дашборд, ReportSender і індикатори створено.");
        }

        /// <summary>Стійка під дашбордом (щоб панель не «висіла в повітрі»).</summary>
        private static void CreateStandPost(Transform root)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.transform.SetParent(root, false);
            post.transform.localPosition = new Vector3(0f, -0.79f, 0.06f);
            post.transform.localScale = new Vector3(0.08f, 1.52f, 0.08f);
            var foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            foot.name = "Foot";
            foot.transform.SetParent(root, false);
            foot.transform.localPosition = new Vector3(0f, -1.53f, 0.06f);
            foot.transform.localScale = new Vector3(0.7f, 0.04f, 0.5f);
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "BackPlate";
            back.transform.SetParent(root, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.015f);
            back.transform.localScale = new Vector3(1.64f, 1.04f, 0.02f);

            Material dark = AssetDatabase.LoadAssetAtPath<Material>(Lab3Builder.MaterialsFolder + "/MachineDark.mat");
            foreach (GameObject go in new[] { post, foot, back })
            {
                if (dark != null)
                    go.GetComponent<Renderer>().sharedMaterial = dark;
            }
            Object.DestroyImmediate(back.GetComponent<Collider>()); // не перехоплює промінь UI
        }

        private static NetworkStatusView CreateStatusView(string name, Transform parent, float x, float y, float dot,
            float titleW, int titleSize, float messageW, int messageSize, bool withRetry, float retryX)
        {
            RectTransform rt = Lab3Ui.CreateRect(name, parent);
            Lab3Ui.Place(rt, 0f, 0f, DashWidth, DashHeight);
            var view = rt.gameObject.AddComponent<NetworkStatusView>();
            view.indicator = Lab3Ui.CreateImage("Indicator", rt, x, y + 4f, dot, dot, view.idleColor);
            view.titleText = Lab3Ui.CreateText("StatusTitle", rt, "ОЧІКУВАННЯ", x + dot + 16f, y, titleW, dot * 0.6f + 8f, titleSize,
                view.idleColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (messageW > 0f)
                view.messageText = Lab3Ui.CreateText("StatusMessage", rt, "Очікування", x + dot + 16f, y + dot * 0.6f + 8f, messageW, dot * 0.5f + 6f,
                    messageSize, Lab3Ui.MutedTextColor);
            if (withRetry)
            {
                view.retryButton = Lab3Ui.CreateButton("RetryButton", rt, "Повторити", retryX, y - 4f, 230f, 66f, Lab3Ui.ResetColor, 28);
                view.retryButton.gameObject.SetActive(false);
            }
            return view;
        }

        private static void BuildTelemetrySection(TelemetryDashboard d, Transform c)
        {
            // Шапка.
            Lab3Ui.CreateImage("Header", c, 0f, 0f, DashWidth, 90f, Lab3Ui.HeaderColor);
            Lab3Ui.CreateText("Title", c, "ТЕЛЕМЕТРІЯ ЦЕХУ  •  REST API", 24f, 10f, 900f, 70f, 42, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            d.serverText = Lab3Ui.CreateText("Server", c, "Сервер: http://localhost:3000", 900f, 15f, 676f, 60f, 24, Lab3Ui.MutedTextColor, TextAnchor.MiddleRight);

            // Індикатор GET-запитів.
            d.statusView = CreateStatusView("TelemetryStatus", c, 24f, 108f, 64f, 600f, 30, 1180f, 22, true, 1346f);

            // Список верстатів.
            Lab3Ui.CreateText("MachinesLabel", c, "Обладнання  (GET /api/machines)", 24f, 205f, 440f, 40f, 22, Lab3Ui.MutedTextColor);
            d.machineButtons = new Button[4];
            for (int i = 0; i < d.machineButtons.Length; i++)
                d.machineButtons[i] = Lab3Ui.CreateButton("Machine_" + (i + 1), c, "Верстат " + (i + 1), 24f, 250f + i * 90f, 440f, 78f, Lab3Ui.ButtonColor, 24);
            d.machineButtonColor = Lab3Ui.ButtonColor;
            d.machineSelectedColor = Lab3Ui.AccentColor;

            // Показники обраного верстата.
            d.machineTitleText = Lab3Ui.CreateText("MachineTitle", c, "Верстат не обрано", 490f, 205f, 1086f, 50f, 30, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            d.temperatureText = CreateTile(c, "Temperature", "Температура", 490f, out d.temperatureBar);
            d.rpmText = CreateTile(c, "Rpm", "Оберти шпинделя", 858f, out _);
            d.vibrationText = CreateTile(c, "Vibration", "Вібрація", 1226f, out d.vibrationBar);

            Lab3Ui.CreateText("StatusLabel", c, "Стан:", 490f, 482f, 110f, 56f, 30, Lab3Ui.MutedTextColor);
            d.machineStatusText = Lab3Ui.CreateText("MachineStatus", c, "—", 600f, 482f, 976f, 56f, 34, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            d.timestampText = Lab3Ui.CreateText("Timestamp", c, "Вимірювання: —", 490f, 540f, 1086f, 36f, 21, Lab3Ui.MutedTextColor);
            d.updatedText = Lab3Ui.CreateText("Updated", c, "Ще не оновлювалось", 490f, 576f, 1086f, 36f, 21, Lab3Ui.MutedTextColor);

            // Керування.
            d.refreshButton = Lab3Ui.CreateButton("RefreshButton", c, "Оновити", 24f, 622f, 440f, 74f, Lab3Ui.AccentColor, 30);
            d.autoRefreshToggle = Lab3Ui.CreateToggle("AutoRefreshToggle", c, "Автооновлення кожні 5 с", 490f, 632f, 640f, 54f, true, 26);

            Lab3Ui.CreateImage("Divider", c, 24f, 712f, DashWidth - 48f, 4f, DividerColor);
        }

        /// <summary>Плитка показника: підпис, велике значення, смуга (для температури й вібрації).</summary>
        private static Text CreateTile(Transform c, string name, string caption, float x, out RectTransform bar)
        {
            const float y = 265f, w = 350f, h = 200f;
            Lab3Ui.CreateImage(name + "Tile", c, x, y, w, h, Lab3Ui.HeaderColor);
            Lab3Ui.CreateText(name + "Caption", c, caption, x + 20f, y + 12f, w - 40f, 36f, 22, Lab3Ui.MutedTextColor);
            Text value = Lab3Ui.CreateText(name + "Value", c, "—", x + 20f, y + 56f, w - 40f, 80f, 50, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            bar = null;
            if (name != "Rpm")
            {
                Lab3Ui.CreateImage(name + "BarBack", c, x + 20f, y + 152f, w - 40f, 22f, new Color(0.05f, 0.06f, 0.09f));
                bar = Lab3Ui.CreateImage(name + "Bar", c, x + 20f, y + 152f, w - 40f, 22f, new Color(0.30f, 0.85f, 0.45f)).rectTransform;
                bar.localScale = new Vector3(0f, 1f, 1f);
            }
            return value;
        }

        private static NetworkStatusView BuildReportSection(ReportSender s, Transform c)
        {
            Lab3Ui.CreateText("ReportTitle", c, "Звіт інструктажу  →  POST /api/reports", 24f, 726f, 1000f, 48f, 28, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            NetworkStatusView view = CreateStatusView("ReportStatus", c, 24f, 784f, 48f, 500f, 24, 1000f, 20, false, 0f);
            s.resendButton = Lab3Ui.CreateButton("ResendButton", c, "Надіслати повторно", 1226f, 780f, 350f, 66f, Lab3Ui.ResetColor, 26);
            s.resultText = Lab3Ui.CreateText("ReportResult", c, "", 24f, 852f, 1552f, 70f, 22, Lab3Ui.TextColor, TextAnchor.UpperLeft);
            return view;
        }

        private static void BuildRatesSection(ExchangeRatesWidget w, Transform c)
        {
            w.loadButton = Lab3Ui.CreateButton("RatesButton", c, "Курси НБУ", 24f, 932f, 240f, 54f, Lab3Ui.ButtonColor, 22);
            RectTransform rt = Lab3Ui.CreateRect("RatesStatus", c);
            Lab3Ui.Place(rt, 0f, 0f, DashWidth, DashHeight);
            var view = rt.gameObject.AddComponent<NetworkStatusView>();
            view.indicator = Lab3Ui.CreateImage("Indicator", rt, 284f, 943f, 32f, 32f, view.idleColor);
            view.titleText = Lab3Ui.CreateText("StatusTitle", rt, "ОЧІКУВАННЯ", 328f, 932f, 260f, 54f, 20, view.idleColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            w.statusView = view;
            w.ratesText = Lab3Ui.CreateText("RatesText", c, "Друге джерело — публічне API НБУ (bank.gov.ua), потрібен інтернет",
                590f, 932f, 986f, 54f, 21, Lab3Ui.MutedTextColor);
        }

        /// <summary>Маленький індикатор «Звіт → сервер» у рядку прогресу на сторінці візарда планшета.</summary>
        private static NetworkStatusView BuildTabletReportStatus(SafetyWizard wizard)
        {
            Transform page = FindDeep(wizard.transform, "Page_Wizard");
            if (page == null)
            {
                Debug.LogWarning("[Lab5] Сторінку Page_Wizard на планшеті не знайдено — індикатор на планшеті пропущено.");
                return null;
            }
            RectTransform rt = Lab3Ui.CreateRect("ReportStatus", page);
            Lab3Ui.Place(rt, 0f, 0f, Lab3Builder.TabletWidth, 40f);
            var view = rt.gameObject.AddComponent<NetworkStatusView>();
            Lab3Ui.CreateText("Label", rt, "Звіт → сервер:", 540f, 0f, 220f, 40f, 20, Lab3Ui.MutedTextColor, TextAnchor.MiddleRight);
            view.indicator = Lab3Ui.CreateImage("Indicator", rt, 770f, 9f, 22f, 22f, view.idleColor);
            view.titleText = Lab3Ui.CreateText("StatusTitle", rt, "ОЧІКУВАННЯ", 800f, 0f, 190f, 40f, 20, view.idleColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            return view;
        }

        /// <summary>Якір телепорту перед дашбордом (префаб зі Starter Assets, як у Lab2/Lab3).</summary>
        private static void CreateDashboardAnchor()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab2Builder.TeleportAnchorPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[Lab5] Префаб Teleport Anchor не знайдено — якір біля дашборда пропущено.");
                return;
            }
            Transform parent = GameObject.Find("Teleport Anchors")?.transform;
            var anchorGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            anchorGo.name = "TeleportAnchor_Dashboard";
            Vector3 forward = DashboardPosition - DashboardViewPoint;
            forward.y = 0f;
            anchorGo.transform.SetPositionAndRotation(DashboardViewPoint, Quaternion.LookRotation(forward.normalized, Vector3.up));
            var anchor = anchorGo.GetComponent<TeleportationAnchor>();
            anchor.interactionLayers = Lab2Builder.TeleportInteractionLayer;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
            PrefabUtility.RecordPrefabInstancePropertyModifications(anchor);
        }

        /// <summary>Заголовок дошки на стенді (з Lab3) — тепер про лабу 5. Кнопки дошки лишаються.</summary>
        private static void RetitleStandBoard()
        {
            GameObject board = GameObject.Find("StandBoardCanvas");
            Transform title = board != null ? board.transform.Find("Title") : null;
            if (title != null && title.TryGetComponent(out Text text))
                text.text = "ЛАБОРАТОРНА 5 — REST API І ТЕЛЕМЕТРІЯ";
            Transform body = board != null ? board.transform.Find("Body") : null;
            if (body != null && body.TryGetComponent(out Text bodyText))
                bodyText.text =
                    "• Ліворуч — дашборд телеметрії: дані з mock-сервера (npm start у lab5/server)\n" +
                    "• Кнопки верстатів, «Оновити», автооновлення кожні 5 с, індикатор статусу\n" +
                    "• Пройдіть інструктаж на планшеті — звіт піде на сервер POST-запитом\n" +
                    "• Menu на лівому контролері (симулятор: M або U) — планшет оператора";
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
