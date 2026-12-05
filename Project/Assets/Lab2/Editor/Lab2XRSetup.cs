using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using Object = UnityEngine.Object;

namespace Lab2.EditorTools
{
    /// <summary>
    /// Налаштування XR для лабораторної 2 (те саме, що вручну в Project Settings → XR Plug-in Management):
    /// 1) Standalone (Windows) і Android: провайдер OpenXR, «Initialize XR on Startup»;
    /// 2) OpenXR: профіль контролерів Oculus Touch (+ Meta Quest Touch Plus), для Android — фіча «Meta Quest Support»;
    /// 3) XR Interaction Simulator з семплів XRI — автоматично з'являється в Play Mode у редакторі
    ///    (Project Settings → XR Plug-in Management → XR Interaction Toolkit → Use XR Interaction Simulator in scenes);
    /// 4) Android Player Settings під Quest (ARM64, IL2CPP, мінімум API 32) — на майбутнє, для тесту на шоломі.
    /// Ідемпотентний: повторний запуск нічого не ламає. Запуск: меню "Lab2/Configure XR" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab2.EditorTools.Lab2XRSetup.Configure -quit
    /// </summary>
    public static class Lab2XRSetup
    {
        private const string OpenXRLoaderType = "UnityEngine.XR.OpenXR.OpenXRLoader";
        private const string XRSettingsFolder = "Assets/XR";
        private const string GeneralSettingsPath = XRSettingsFolder + "/XRGeneralSettingsPerBuildTarget.asset";

        // Налаштування XR Interaction Simulator (внутрішній клас XRI, тому працюємо через SerializedObject).
        private const string SimulatorSettingsTypeName =
            "UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRDeviceSimulatorSettings, Unity.XR.Interaction.Toolkit";
        private const string SimulatorSettingsPath = "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset";
        public const string SimulatorPrefabPath =
            "Assets/Samples/XR Interaction Toolkit/3.3.2/XR Interaction Simulator/XR Interaction Simulator.prefab";

        [MenuItem("Lab2/Configure XR")]
        public static void Configure()
        {
            Debug.Log("[Lab2] Налаштування XR Plug-in Management / OpenXR ...");

            XRGeneralSettingsPerBuildTarget perTarget = GetOrCreateGeneralSettings();
            ConfigureTarget(perTarget, BuildTargetGroup.Standalone);
            ConfigureTarget(perTarget, BuildTargetGroup.Android);
            EditorUtility.SetDirty(perTarget);

            ConfigureOpenXRFeatures(BuildTargetGroup.Standalone, false);
            ConfigureOpenXRFeatures(BuildTargetGroup.Android, true);

            ConfigureInteractionSimulator();
            ApplyStarterAssetsShaders();
            ConfigureAndroidPlayer();

            AssetDatabase.SaveAssets();
            Debug.Log("[Lab2] XR налаштовано.");
        }

        /// <summary>Знаходить або створює головний ассет XR Plug-in Management (налаштування для кожної платформи).</summary>
        private static XRGeneralSettingsPerBuildTarget GetOrCreateGeneralSettings()
        {
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);

            if (perTarget == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
                if (guids.Length > 0)
                    perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            if (perTarget == null)
            {
                if (!AssetDatabase.IsValidFolder(XRSettingsFolder))
                    AssetDatabase.CreateFolder("Assets", "XR");

                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, GeneralSettingsPath);
                Debug.Log("[Lab2] Створено " + GeneralSettingsPath);
            }

            // Реєструємо ассет у EditorBuildSettings, щоб його бачили XR Management і збірка.
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            return perTarget;
        }

        /// <summary>Вмикає провайдер OpenXR для платформи та ініціалізацію XR під час запуску.</summary>
        private static void ConfigureTarget(XRGeneralSettingsPerBuildTarget perTarget, BuildTargetGroup group)
        {
            if (!perTarget.HasSettingsForBuildTarget(group))
                perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            XRGeneralSettings settings = perTarget.SettingsForBuildTarget(group);
            settings.InitManagerOnStart = true;

            XRManagerSettings manager = settings.AssignedSettings;
            if (!HasLoader(manager, OpenXRLoaderType))
            {
                if (!XRPackageMetadataStore.AssignLoader(manager, OpenXRLoaderType, group))
                    throw new InvalidOperationException("[Lab2] Не вдалося призначити OpenXR для " + group);
                Debug.Log("[Lab2] OpenXR увімкнено для " + group);
            }

            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(manager);
        }

        /// <summary>Чи є вже в списку провайдерів завантажувач потрібного типу.</summary>
        private static bool HasLoader(XRManagerSettings manager, string loaderTypeName)
        {
            foreach (XRLoader loader in manager.activeLoaders)
            {
                if (loader != null && loader.GetType().FullName == loaderTypeName)
                    return true;
            }
            return false;
        }

        /// <summary>Вмикає профілі контролерів Quest і (для Android) фічу Meta Quest Support.</summary>
        private static void ConfigureOpenXRFeatures(BuildTargetGroup group, bool isAndroid)
        {
            FeatureHelpers.RefreshFeatures(group); // знаходить усі фічі OpenXR у проєкті

            OpenXRSettings openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXR == null)
                throw new InvalidOperationException("[Lab2] Немає налаштувань OpenXR для " + group);

            EnableFeature<OculusTouchControllerProfile>(openXR, group);
            EnableFeature<MetaQuestTouchPlusControllerProfile>(openXR, group);
            if (isAndroid)
                EnableFeature<MetaQuestFeature>(openXR, group);

            EditorUtility.SetDirty(openXR);
        }

        private static void EnableFeature<T>(OpenXRSettings openXR, BuildTargetGroup group) where T : OpenXRFeature
        {
            T feature = openXR.GetFeature<T>();
            if (feature == null)
            {
                Debug.LogWarning("[Lab2] Фічу OpenXR не знайдено: " + typeof(T).Name + " (" + group + ")");
                return;
            }

            if (!feature.enabled)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
                Debug.Log("[Lab2] OpenXR фіча увімкнена: " + typeof(T).Name + " (" + group + ")");
            }
        }

        /// <summary>
        /// Аналог галочки «Use XR Interaction Simulator in scenes»: у Play Mode в редакторі (тільки там!)
        /// у сцену автоматично додається префаб XR Interaction Simulator, і шоломом/контролерами можна керувати мишею та клавіатурою.
        /// </summary>
        public static void ConfigureInteractionSimulator()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[Lab2] Не знайдено префаб симулятора: " + SimulatorPrefabPath + " (імпортуйте семпл XR Interaction Simulator)");
                return;
            }

            Type settingsType = Type.GetType(SimulatorSettingsTypeName);
            if (settingsType == null)
            {
                Debug.LogWarning("[Lab2] Не знайдено тип " + SimulatorSettingsTypeName);
                return;
            }

            Object asset = AssetDatabase.LoadAssetAtPath(SimulatorSettingsPath, settingsType);
            if (asset == null)
            {
                EnsureFolder(Path.GetDirectoryName(SimulatorSettingsPath)?.Replace('\\', '/'));
                asset = ScriptableObject.CreateInstance(settingsType);
                AssetDatabase.CreateAsset(asset, SimulatorSettingsPath);
            }

            var so = new SerializedObject(asset);
            so.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab").boolValue = true;
            so.FindProperty("m_AutomaticallyInstantiateInEditorOnly").boolValue = true; // у збірку .exe симулятор не потрапляє
            so.FindProperty("m_UseClassic").boolValue = false;                        // новий XR Interaction Simulator
            so.FindProperty("m_SimulatorPrefab").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            Debug.Log("[Lab2] XR Interaction Simulator увімкнено для Play Mode у редакторі.");
        }

        /// <summary>
        /// Матеріали Starter Assets збережені зі стандартним шейдером Built-in (у URP вони рожеві).
        /// MaterialPipelineHandler зі семпла сам підміняє шейдер на URP при відкритті редактора;
        /// тут робимо те саме явно і зберігаємо, щоб це працювало й у batchmode та у збірці.
        /// </summary>
        public static void ApplyStarterAssetsShaders()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MaterialPipelineHandler"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var handler = AssetDatabase.LoadAssetAtPath<MaterialPipelineHandler>(path);
                if (handler == null)
                    continue;

                // Список «матеріал -> шейдер URP» зберігається в приватному полі m_ShaderContainers, читаємо його через SerializedObject.
                SerializedProperty list = new SerializedObject(handler).FindProperty("m_ShaderContainers");
                for (int i = 0; i < list.arraySize; i++)
                {
                    SerializedProperty item = list.GetArrayElementAtIndex(i);
                    var material = item.FindPropertyRelative("material").objectReferenceValue as Material;
                    if (material == null)
                        continue;

                    Shader urpShader = item.FindPropertyRelative("useSRPShaderName").boolValue
                        ? Shader.Find(item.FindPropertyRelative("scriptableRenderPipelineShaderName").stringValue)
                        : item.FindPropertyRelative("scriptableRenderPipelineShader").objectReferenceValue as Shader;

                    if (urpShader == null)
                        continue;

                    // Не порівнюємо з поточним шейдером: семпл міг уже підмінити його в пам'яті при завантаженні редактора,
                    // але не записати на диск. Тому завжди позначаємо матеріал зміненим і зберігаємо.

                    material.shader = urpShader;
                    EditorUtility.SetDirty(material);
                    AssetDatabase.SaveAssetIfDirty(material); // одразу записуємо .mat на диск
                    Debug.Log("[Lab2] " + material.name + " -> " + urpShader.name);
                }
            }
        }

        /// <summary>Мінімальні налаштування Android під Meta Quest (на випадок тесту на шоломі).</summary>
        private static void ConfigureAndroidPlayer()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel32)
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
