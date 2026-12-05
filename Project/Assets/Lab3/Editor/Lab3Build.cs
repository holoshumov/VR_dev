using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lab3.EditorTools
{
    /// <summary>
    /// Збірка сцени Lab3 під Windows (64-bit) з OpenXR, як у Lab2.
    /// Запуск: меню "Lab3/Build Windows" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab3.EditorTools.Lab3Build.BuildWindows -quit
    /// Результат: VR_dev/Builds/Lab3/Lab3.exe (не в git).
    /// </summary>
    public static class Lab3Build
    {
        [MenuItem("Lab3/Build Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(Lab3Builder.ScenePath))
                Fail("Сцену не знайдено, спочатку виконайте Lab3/Build All: " + Lab3Builder.ScenePath);

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Lab3/Lab3.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { Lab3Builder.ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            Debug.Log("[Lab3] Збірка гри в " + exePath + " ...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
                Fail("Збірка не вдалася: " + summary.result + ", помилок: " + summary.totalErrors);

            Debug.Log("[Lab3] Збірку завершено: " + summary.outputPath +
                      " (" + (summary.totalSize / (1024 * 1024)) + " МБ, " + summary.totalTime + ")");
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Lab3] " + message);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException("[Lab3] " + message);
        }
    }
}
