using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lab4.EditorTools
{
    /// <summary>
    /// Збірка сцени Lab4 під Windows (64-bit) з OpenXR (руки працюють при OpenXR-рантаймі з hand tracking:
    /// Quest Link або Meta XR Simulator). Результат: VR_dev/Builds/Lab4/Lab4.exe
    /// Запуск: меню "Lab4/Build Windows" або -executeMethod Lab4.EditorTools.Lab4Build.BuildWindows
    /// </summary>
    public static class Lab4Build
    {
        [MenuItem("Lab4/Build Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(Lab4Builder.ScenePath))
                Fail("Сцену не знайдено, спочатку виконайте Lab4/Build All: " + Lab4Builder.ScenePath);

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Lab4/Lab4.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { Lab4Builder.ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            Debug.Log("[Lab4] Збірка гри в " + exePath + " ...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                Fail("Збірка не вдалася: " + summary.result + ", помилок: " + summary.totalErrors);

            Debug.Log("[Lab4] Збірку завершено: " + summary.outputPath +
                      " (" + (summary.totalSize / (1024 * 1024)) + " МБ, " + summary.totalTime + ")");
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Lab4] " + message);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException("[Lab4] " + message);
        }
    }
}
