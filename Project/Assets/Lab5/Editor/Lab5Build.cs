using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lab5.EditorTools
{
    /// <summary>
    /// Збірка сцени Lab5 під Windows (64-bit) з OpenXR, як у Lab2–Lab3.
    /// Запуск: меню "Lab5/Build Windows" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab5.EditorTools.Lab5Build.BuildWindows -quit
    /// Результат: VR_dev/Builds/Lab5/Lab5.exe (не в git).
    /// </summary>
    public static class Lab5Build
    {
        [MenuItem("Lab5/Build Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(Lab5Builder.ScenePath))
                Fail("Сцену не знайдено, спочатку виконайте Lab5/Build All: " + Lab5Builder.ScenePath);

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Lab5/Lab5.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { Lab5Builder.ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            Debug.Log("[Lab5] Збірка гри в " + exePath + " ...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
                Fail("Збірка не вдалася: " + summary.result + ", помилок: " + summary.totalErrors);

            Debug.Log("[Lab5] Збірку завершено: " + summary.outputPath +
                      " (" + (summary.totalSize / (1024 * 1024)) + " МБ, " + summary.totalTime + ")");
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Lab5] " + message);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException("[Lab5] " + message);
        }
    }
}
