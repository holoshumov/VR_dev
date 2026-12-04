using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lab1.EditorTools
{
    /// <summary>
    /// Збірка виконуваного файлу гри для Windows (64-bit).
    /// Запуск: меню "Lab1/Build Windows" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab1.EditorTools.Lab1Build.BuildWindows -quit
    /// Результат: VR_dev/Builds/Lab1/Lab1.exe
    /// </summary>
    public static class Lab1Build
    {
        [MenuItem("Lab1/Build Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(Lab1Builder.ScenePath))
                Fail("Сцену не знайдено, спочатку виконайте Lab1/Build All: " + Lab1Builder.ScenePath);

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Lab1/Lab1.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { Lab1Builder.ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            Debug.Log("[Lab1] Збірка гри в " + exePath + " ...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
                Fail("Збірка не вдалася: " + summary.result + ", помилок: " + summary.totalErrors);

            Debug.Log("[Lab1] Збірку завершено: " + summary.outputPath +
                      " (" + (summary.totalSize / (1024 * 1024)) + " МБ, " + summary.totalTime + ")");
        }

        /// <summary>
        /// Обробка помилки: у batchmode завершуємо Unity з кодом 1 (щоб скрипт/CI побачив провал),
        /// в інтерактивному редакторі — кидаємо виняток.
        /// </summary>
        private static void Fail(string message)
        {
            Debug.LogError("[Lab1] " + message);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException("[Lab1] " + message);
        }
    }
}
