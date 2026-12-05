using System;
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using Lab2.EditorTools;

namespace Lab4.EditorTools
{
    /// <summary>
    /// Налаштування XR для лабораторної 4 (відстеження рук). Спершу виконує все з Lab2 (OpenXR, симулятор, шейдери),
    /// потім додатково вмикає в OpenXR для Windows і Android:
    ///  - Hand Tracking Subsystem (XR Hands) — дає 26 суглобів кожної руки (XRHandSubsystem);
    ///  - Meta Hand Tracking Aim — промінь «прицілу» руки і щипок (pinch) як кнопка select;
    ///  - Hand Interaction Profile — стандартний профіль взаємодії руками (pinch / grasp / poke).
    /// Ідемпотентний. Меню "Lab4/Configure XR (Hands)" або -executeMethod Lab4.EditorTools.Lab4XRSetup.Configure
    /// </summary>
    public static class Lab4XRSetup
    {
        [MenuItem("Lab4/Configure XR (Hands)")]
        public static void Configure()
        {
            Lab2XRSetup.Configure();   // база з лабораторної 2 (не змінюємо її, лише викликаємо)

            ConfigureHandFeatures(BuildTargetGroup.Standalone);
            ConfigureHandFeatures(BuildTargetGroup.Android);
            ApplyHandVisualizerShaders();

            AssetDatabase.SaveAssets();
            Debug.Log("[Lab4] Відстеження рук у OpenXR увімкнено.");
        }

        private static void ConfigureHandFeatures(BuildTargetGroup group)
        {
            FeatureHelpers.RefreshFeatures(group);
            OpenXRSettings openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXR == null)
                throw new InvalidOperationException("[Lab4] Немає налаштувань OpenXR для " + group);

            EnableFeature<HandTracking>(openXR, group);
            EnableFeature<MetaHandTrackingAim>(openXR, group);
            EnableFeature<HandInteractionProfile>(openXR, group);
            EditorUtility.SetDirty(openXR);
        }

        private static void EnableFeature<T>(OpenXRSettings openXR, BuildTargetGroup group) where T : OpenXRFeature
        {
            T feature = openXR.GetFeature<T>();
            if (feature == null)
            {
                Debug.LogWarning("[Lab4] Фічу OpenXR не знайдено: " + typeof(T).Name + " (" + group + ")");
                return;
            }
            if (!feature.enabled)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
                Debug.Log("[Lab4] OpenXR фіча увімкнена: " + typeof(T).Name + " (" + group + ")");
            }
        }

        /// <summary>Чи увімкнені всі три фічі рук для платформи (для перевірок і тестів).</summary>
        public static bool AreHandFeaturesEnabled(BuildTargetGroup group)
        {
            OpenXRSettings openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXR == null)
                return false;
            var a = openXR.GetFeature<HandTracking>();
            var b = openXR.GetFeature<MetaHandTrackingAim>();
            var c = openXR.GetFeature<HandInteractionProfile>();
            return a != null && a.enabled && b != null && b.enabled && c != null && c.enabled;
        }

        /// <summary>
        /// Семпл HandVisualizer (XR Hands) має власний MaterialPipelineHandler (інший клас, ніж у Starter Assets),
        /// тому його матеріали переводимо на URP тут — так само, як Lab2XRSetup робить для Starter Assets.
        /// </summary>
        private static void ApplyHandVisualizerShaders()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Samples/XR Hands" }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null)
                    continue;
                SerializedProperty list = new SerializedObject(asset).FindProperty("m_ShaderContainers");
                if (list == null || !list.isArray)
                    continue;

                for (int i = 0; i < list.arraySize; i++)
                {
                    SerializedProperty item = list.GetArrayElementAtIndex(i);
                    var material = item.FindPropertyRelative("material")?.objectReferenceValue as Material;
                    if (material == null)
                        continue;
                    Shader shader = item.FindPropertyRelative("useSRPShaderName").boolValue
                        ? Shader.Find(item.FindPropertyRelative("scriptableRenderPipelineShaderName").stringValue)
                        : item.FindPropertyRelative("scriptableRenderPipelineShader").objectReferenceValue as Shader;
                    if (shader == null)
                        continue;
                    material.shader = shader;
                    EditorUtility.SetDirty(material);
                    AssetDatabase.SaveAssetIfDirty(material);
                    Debug.Log("[Lab4] " + material.name + " -> " + shader.name);
                }
            }
        }
    }
}
