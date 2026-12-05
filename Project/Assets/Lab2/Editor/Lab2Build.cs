using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lab2.EditorTools
{
    /// <summary>
    /// Збірка VR-сцени під Windows (64-bit) з OpenXR.
    /// Для запуску .exe потрібен OpenXR-рантайм (Meta Quest Link / Meta Horizon Link або Meta XR Simulator);
    /// без нього гра відкриється, але XR не ініціалізується.
    /// Запуск: меню "Lab2/Build Windows" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab2.EditorTools.Lab2Build.BuildWindows -quit
    /// Результат: VR_dev/Builds/Lab2/Lab2.exe
    /// </summary>
    public static class Lab2Build
    {
        [MenuItem("Lab2/Build Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(Lab2Builder.ScenePath))
                Fail("Сцену не знайдено, спочатку виконайте Lab2/Build All: " + Lab2Builder.ScenePath);

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Lab2/Lab2.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { Lab2Builder.ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            Debug.Log("[Lab2] Збірка гри в " + exePath + " ...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
                Fail("Збірка не вдалася: " + summary.result + ", помилок: " + summary.totalErrors);

            Debug.Log("[Lab2] Збірку завершено: " + summary.outputPath +
                      " (" + (summary.totalSize / (1024 * 1024)) + " МБ, " + summary.totalTime + ")");
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Lab2] " + message);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException("[Lab2] " + message);
        }
    }
}
