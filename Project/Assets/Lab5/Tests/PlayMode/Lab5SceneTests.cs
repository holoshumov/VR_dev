using System.Collections;
using System.Collections.Generic;
using Lab3;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Lab5.Tests
{
    /// <summary>Сцена Lab5_Telemetry: дашборд, відправка звіту і індикатори з'єднані правильно.</summary>
    public class Lab5SceneTests
    {
        private const string SceneName = "Lab5_Telemetry";
        private const string ScenePath = "Assets/Lab5/Scenes/Lab5_Telemetry.unity";
        private Scene loadedScene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (loadedScene.IsValid() && loadedScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(loadedScene);
            loadedScene = default;
        }

        [UnityTest]
        public IEnumerator Scene_Lab5_HasDashboardReportSenderAndStatusIndicators()
        {
            if (SceneUtility.GetBuildIndexByScenePath(ScenePath) < 0)
                Assert.Ignore($"Сцени {ScenePath} немає в Build Settings. Спочатку запустіть Lab5Builder.BuildAll.");

            ApiClient.LogRequests = false; // сервер у тесті не запущено — не засмічуємо лог попередженнями
            try
            {
                SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
                yield return null;
                yield return null;
                loadedScene = SceneManager.GetSceneByPath(ScenePath);
                Assert.IsTrue(loadedScene.isLoaded, "Сцена не завантажилась.");

                Assert.AreEqual(1, FindAll<XROrigin>().Length, "Один XR Origin (з Lab2/Lab3).");

                // Дашборд (GET).
                TelemetryDashboard[] dashboards = FindAll<TelemetryDashboard>();
                Assert.AreEqual(1, dashboards.Length);
                TelemetryDashboard d = dashboards[0];
                Assert.IsNotNull(d.config, "ApiConfig не призначено.");
                StringAssert.StartsWith("http://", d.config.baseUrl);
                Assert.AreEqual(4, d.machineButtons.Length);
                foreach (var b in d.machineButtons)
                    Assert.IsNotNull(b);
                Assert.IsNotNull(d.refreshButton);
                Assert.IsNotNull(d.autoRefreshToggle);
                Assert.IsNotNull(d.temperatureText);
                Assert.IsNotNull(d.statusView);
                Assert.IsNotNull(d.statusView.retryButton, "Повтор після помилки.");
                Assert.AreNotEqual(NetworkState.Idle, d.Status.State, "Start одразу робить перший запит.");

                // Відправка звіту (POST) підписана на візард з лаби 3 саме в цій сцені.
                ReportSender[] senders = FindAll<ReportSender>();
                Assert.AreEqual(1, senders.Length);
                SafetyWizard[] wizards = FindAll<SafetyWizard>();
                Assert.AreEqual(1, wizards.Length);
                Assert.AreSame(wizards[0], senders[0].wizard);
                Assert.AreSame(d.config, senders[0].config, "Один ассет налаштувань.");
                Assert.GreaterOrEqual(senders[0].statusViews.Length, 2, "Індикатор на дашборді і на планшеті.");
                foreach (NetworkStatusView v in senders[0].statusViews)
                    Assert.AreSame(senders[0].Status, v.Status, v.name + ": не прив'язаний до статусу відправки.");

                // Усі кореневі Canvas — World Space з XR-raycaster.
                foreach (Canvas canvas in FindAll<Canvas>())
                {
                    Transform parent = canvas.transform.parent;
                    if (parent != null && parent.GetComponentInParent<Canvas>(true) != null)
                        continue;
                    Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode, canvas.name);
                    Assert.IsNotNull(canvas.GetComponent<TrackedDeviceGraphicRaycaster>(), canvas.name);
                    Assert.IsNotNull(canvas.worldCamera, canvas.name);
                }
                Assert.IsNotNull(GameObject.Find("TeleportAnchor_Dashboard"), "Якір телепорту біля дашборда.");
            }
            finally
            {
                ApiClient.LogRequests = true;
            }
        }

        private T[] FindAll<T>() where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in loadedScene.GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<T>(true));
            return result.ToArray();
        }
    }
}
