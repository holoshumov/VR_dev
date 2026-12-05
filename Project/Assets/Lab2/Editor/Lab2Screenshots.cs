using System.Collections.Generic;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using Object = UnityEngine.Object;

namespace Lab2.EditorTools
{
    /// <summary>
    /// Скріншоти VR-сцени для звіту (PNG 1920x1080) без запуску гри і без шолома:
    /// тимчасова камера рендерить у RenderTexture, пікселі зберігаються у файл (як у Lab1Screenshots).
    /// Для кадрів «з очей користувача» камера ставиться на висоту голови 1.6 м, а контролери — туди, де були б руки.
    /// Запуск: меню "Lab2/Capture Screenshots" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab2.EditorTools.Lab2Screenshots.Capture -quit
    /// Сцена після зйомки перевідкривається з диска, тобто тимчасові зміни не зберігаються.
    /// </summary>
    public static class Lab2Screenshots
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const float EyeHeight = 1.6f;

        [MenuItem("Lab2/Capture Screenshots")]
        public static void Capture()
        {
            if (!File.Exists(Lab2Builder.ScenePath))
                throw new FileNotFoundException("[Lab2] Сцену не знайдено, спочатку виконайте Lab2/Build All: " + Lab2Builder.ScenePath);

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab2/screenshots"));
            Directory.CreateDirectory(outputDir);

            EditorSceneManager.OpenScene(Lab2Builder.ScenePath, OpenSceneMode.Single);

            XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
            if (origin == null)
                throw new MissingReferenceException("[Lab2] У сцені немає XR Origin");

            // Віньєтка — напівсфера навколо камери-голови; у режимі редагування її не налаштовано, тому ховаємо.
            var vignette = Object.FindFirstObjectByType<TunnelingVignetteController>();
            if (vignette != null)
                vignette.gameObject.SetActive(false);

            var temporary = new List<GameObject>();
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false; // шейдери компілюються одразу, без «заглушок»

            try
            {
                // 01 — загальний план цеху згори: телепорт-точки, верстак, стенд, XR Origin.
                PoseRig(origin, Lab2Builder.RigStart, 0f);
                RenderShot(temporary, Path.Combine(outputDir, "01_overview.png"),
                    new Vector3(0f, 11f, -9.5f), new Vector3(0f, 0f, 1.2f), 60f);

                // 02 — вигляд з камери XR Origin на старті (висота голови 1.6 м).
                Vector3 eye = Lab2Builder.RigStart + Vector3.up * EyeHeight;
                RenderShot(temporary, Path.Combine(outputDir, "02_xr_view_start.png"),
                    eye, new Vector3(0f, 0.9f, 3f), 70f);

                // 03 — після телепорту до верстака: вигляд з голови на деталі та сокет.
                Vector3 anchor = Lab2Builder.AnchorWorkbench;
                PoseRig(origin, anchor, 0f);
                RenderShot(temporary, Path.Combine(outputDir, "03_xr_view_workbench.png"),
                    anchor + Vector3.up * EyeHeight,
                    new Vector3(Lab2Builder.WorkbenchPosition.x, 0.85f, Lab2Builder.WorkbenchPosition.z), 70f);

                // 04 і 05 — сокет крупно: порожній (жовтий) і з встановленою шестернею (зелений).
                Vector3 snap = Lab2Builder.SnapZonePosition;
                Vector3 closeCam = snap + new Vector3(-0.25f, 0.45f, -0.6f);
                Vector3 closeTarget = snap + new Vector3(0f, 0.08f, 0f);
                RenderShot(temporary, Path.Combine(outputDir, "04_snap_zone_empty.png"), closeCam, closeTarget, 45f);

                ShowGearInSocket();
                RenderShot(temporary, Path.Combine(outputDir, "05_snap_zone_occupied.png"), closeCam, closeTarget, 45f);
            }
            finally
            {
                foreach (GameObject go in temporary)
                {
                    if (go != null)
                        Object.DestroyImmediate(go);
                }

                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                EditorSceneManager.OpenScene(Lab2Builder.ScenePath, OpenSceneMode.Single); // відкидаємо тимчасові зміни
            }

            Debug.Log("[Lab2] Скріншоти збережено в " + outputDir);
        }

        /// <summary>
        /// Ставить XR Origin у точку position з поворотом yaw, камеру — на висоту голови,
        /// контролери — приблизно туди, де людина тримає руки (у грі це робить трекінг).
        /// </summary>
        private static void PoseRig(XROrigin origin, Vector3 position, float yaw)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            origin.transform.SetPositionAndRotation(position, rotation);
            origin.Camera.transform.position = position + Vector3.up * EyeHeight;

            PoseController(origin.transform, "Left Controller", position + rotation * new Vector3(-0.22f, 1.15f, 0.35f), rotation);
            PoseController(origin.transform, "Right Controller", position + rotation * new Vector3(0.22f, 1.15f, 0.35f), rotation);
        }

        private static void PoseController(Transform rigRoot, string name, Vector3 position, Quaternion rigRotation)
        {
            Transform controller = FindDeep(rigRoot, name);
            if (controller == null)
                return;

            // Контролер трохи нахилений донизу, як у руці.
            controller.SetPositionAndRotation(position, rigRotation * Quaternion.Euler(25f, 0f, 0f));
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }
            return null;
        }

        /// <summary>Імітує результат роботи сокета: шестерня в точці кріплення, індикатор зелений.</summary>
        private static void ShowGearInSocket()
        {
            GameObject gear = GameObject.Find("Gear");
            var feedback = Object.FindFirstObjectByType<SnapZoneFeedback>();
            if (gear == null || feedback == null)
                throw new MissingReferenceException("[Lab2] У сцені немає Gear або SnapZoneFeedback");

            Transform attach = feedback.socket.attachTransform;
            gear.transform.SetPositionAndRotation(attach.position, attach.rotation);

            var block = new MaterialPropertyBlock();
            feedback.indicator.GetPropertyBlock(block);
            block.SetColor("_BaseColor", feedback.occupiedColor);
            feedback.indicator.SetPropertyBlock(block);
        }

        /// <summary>Рендерить кадр тимчасовою камерою з position у бік target і зберігає PNG.</summary>
        private static void RenderShot(List<GameObject> temporary, string filePath, Vector3 position, Vector3 target, float fieldOfView)
        {
            var camGo = new GameObject("TEMP_ScreenshotCamera");
            temporary.Add(camGo);
            camGo.transform.position = position;
            camGo.transform.LookAt(target);

            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.aspect = (float)Width / Height;
            if (camGo.GetComponent<UniversalAdditionalCameraData>() == null)
                camGo.AddComponent<UniversalAdditionalCameraData>();

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture previousActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render(); // перший рендер «прогріває» пайплайн
                cam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                Debug.Log("[Lab2] Скріншот: " + filePath);
            }
            finally
            {
                RenderTexture.active = previousActive;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
