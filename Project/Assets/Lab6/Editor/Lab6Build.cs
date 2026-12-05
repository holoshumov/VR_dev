using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lab6.EditorTools
{
    /// <summary>
    /// Збірка під Windows (64-bit): Builds/Lab6/Lab6.exe. Сцена Lab6 — перша (вона відкривається при запуску),
    /// решта сцен з Build Settings додаються після неї.
    /// Запуск: меню "Lab6/Build Windows" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab6.EditorTools.Lab6Build.BuildWindows -quit
    /// Приклади запуску збірки: Lab6.exe -host | Lab6.exe -client 127.0.0.1 | Lab6.exe -host -autotest
    /// </summary>
    public static class Lab6Build
    {
        [MenuItem("Lab6/Build Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(Lab6Builder.ScenePath))
                Fail("Сцену не знайдено, спочатку виконайте Lab6/Build All: " + Lab6Builder.ScenePath);

            var scenes = new List<string> { Lab6Builder.ScenePath };
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && scene.path != Lab6Builder.ScenePath && File.Exists(scene.path))
                    scenes.Add(scene.path);
            }

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Lab6/Lab6.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            Debug.Log("[Lab6] Збірка гри в " + exePath + ", сцени: " + string.Join(", ", scenes));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                Fail("Збірка не вдалася: " + summary.result + ", помилок: " + summary.totalErrors);

            Debug.Log("[Lab6] Збірку завершено: " + summary.outputPath + " (" + (summary.totalSize / (1024 * 1024)) + " МБ, " + summary.totalTime + ")");
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Lab6] " + message);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new BuildFailedException("[Lab6] " + message);
        }
    }
}
