using UnityEditor;
using UnityEngine;

namespace Lab5.EditorTools
{
    /// <summary>
    /// Службове: примусовий реімпорт тек лаб, якщо скопійована тека Library «губить» скрипти
    /// (у сценах з'являються Missing Script, FindObjectOfType не бачить компонентів). Файли проєкту не змінюються.
    /// Запуск: Unity.exe -batchmode -projectPath ... -executeMethod Lab5.EditorTools.Lab5Reimport.ReimportLabs -quit
    /// </summary>
    public static class Lab5Reimport
    {
        private static readonly string[] Folders =
        {
            "Assets/Lab1", "Assets/Lab2", "Assets/Lab3", "Assets/Lab5", "Assets/Samples"
        };

        [MenuItem("Lab5/Reimport Lab Folders")]
        public static void ReimportLabs()
        {
            foreach (string folder in Folders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                    continue;
                Debug.Log("[Lab5] Реімпорт " + folder);
                AssetDatabase.ImportAsset(folder, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
            }
            AssetDatabase.Refresh();
            Debug.Log("[Lab5] Реімпорт завершено.");
        }
    }
}
