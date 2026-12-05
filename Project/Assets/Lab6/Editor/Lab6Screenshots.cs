using System.Collections.Generic;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using Object = UnityEngine.Object;

namespace Lab6.EditorTools
{
    /// <summary>
    /// Скріншоти для звіту без запуску мережі: тимчасова камера рендерить у RenderTexture (як у Lab2Screenshots).
    /// «Віддалений гравець» для кадру — екземпляр префаба PlayerAvatar, пофарбований так само, як у грі
    /// (PlayerAvatar.ApplyAppearance), і поставлений біля верстака з деталлю в руці.
    /// Запуск: Unity.exe -batchmode -projectPath ... -executeMethod Lab6.EditorTools.Lab6Screenshots.Capture -quit
    /// Сцена після зйомки перевідкривається з диска — тимчасові зміни не зберігаються.
    /// </summary>
    public static class Lab6Screenshots
    {
        private const int Width = 1920;
        private const int Height = 1080;

        [MenuItem("Lab6/Capture Screenshots")]
        public static void Capture()
        {
            if (!File.Exists(Lab6Builder.ScenePath))
                throw new FileNotFoundException("[Lab6] Сцену не знайдено, спочатку Lab6/Build All");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab6/screenshots"));
            Directory.CreateDirectory(outputDir);
            EditorSceneManager.OpenScene(Lab6Builder.ScenePath, OpenSceneMode.Single);

            var vignette = Object.FindFirstObjectByType<TunnelingVignetteController>();
            if (vignette != null)
                vignette.gameObject.SetActive(false);

            var temporary = new List<GameObject>();
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;

            try
            {
                XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
                origin.Camera.transform.position = Lab6Builder.RigStart + Vector3.up * 1.6f;
                Vector3 eye = Lab6Builder.RigStart + Vector3.up * 1.6f;

                // 01 — панель лобі очима гравця, стан «хост, 2 гравці».
                var lobby = Object.FindFirstObjectByType<LobbyUI>();
                lobby.statusText.text = "Хост | кімната «Цех-1» | гравців: 2\nМій номер: 0 | client connected id=1";
                RenderShot(Path.Combine(outputDir, "01_lobby_ui.png"), eye + new Vector3(-0.3f, 0f, 0.3f), Lab6Builder.LobbyPosition, 55f);

                // Віддалені гравці: клієнт 1 тримає шестерню над верстаком, клієнт 2 стоїть біля стенда.
                GameObject gear = GameObject.Find("Gear");
                Vector3 gearPos = new Vector3(-2.9f, 1.3f, 3.25f);
                gear.transform.position = gearPos;
                temporary.Add(PlaceAvatar(1, "Гравець 1", new Vector3(-2.9f, 0f, 4.1f), 180f,
                    gearPos + new Vector3(0.03f, 0.02f, 0.05f), new Vector3(-2.45f, 1.1f, 3.6f)));
                temporary.Add(PlaceAvatar(2, "Оператор 2", new Vector3(1.0f, 0f, 1.6f), 200f,
                    new Vector3(1.2f, 1.1f, 1.25f), new Vector3(0.65f, 1.15f, 1.3f)));

                // 02 — вигляд хоста: віддалені аватари і деталь, яку несе гравець 1.
                RenderShot(Path.Combine(outputDir, "02_host_view_remote_avatars.png"), eye, new Vector3(-0.8f, 1.2f, 2.2f), 70f);

                // 03 — крупно: аватар гравця 1 з деталлю в руці (колір і підпис).
                RenderShot(Path.Combine(outputDir, "03_remote_avatar_with_detail.png"), new Vector3(-2.2f, 1.65f, 1.4f), new Vector3(-2.85f, 1.45f, 3.6f), 55f);

                // 04 — загальний план цеху згори.
                RenderShot(Path.Combine(outputDir, "04_overview.png"), new Vector3(0f, 10f, -8.5f), new Vector3(0f, 0f, 1f), 60f);
            }
            finally
            {
                foreach (GameObject go in temporary)
                {
                    if (go != null)
                        Object.DestroyImmediate(go);
                }
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                EditorSceneManager.OpenScene(Lab6Builder.ScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[Lab6] Скріншоти збережено в " + outputDir);
        }

        /// <summary>Екземпляр префаба аватара з кольором/ім'ям гравця clientId, головою над точкою stand і руками в заданих точках.</summary>
        private static GameObject PlaceAvatar(ulong clientId, string displayName, Vector3 stand, float yaw, Vector3 rightHand, Vector3 leftHand)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab6Builder.AvatarPrefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var avatar = go.GetComponent<PlayerAvatar>();
            avatar.ApplyAppearance(clientId, displayName);

            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            avatar.head.SetPositionAndRotation(stand + Vector3.up * 1.65f, rotation);
            avatar.rightHand.SetPositionAndRotation(rightHand, rotation * Quaternion.Euler(20f, 0f, 0f));
            avatar.leftHand.SetPositionAndRotation(leftHand, rotation * Quaternion.Euler(20f, 0f, 0f));
            return go;
        }

        private static void RenderShot(string filePath, Vector3 position, Vector3 target, float fieldOfView)
        {
            var camGo = new GameObject("TEMP_ScreenshotCamera");
            camGo.transform.position = position;
            camGo.transform.LookAt(target);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.aspect = (float)Width / Height;
            camGo.AddComponent<UniversalAdditionalCameraData>();

            // Підписи аватарів повертаємо до камери (у грі це робить PlayerAvatar.LateUpdate).
            foreach (PlayerAvatar avatar in Object.FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None))
            {
                Transform label = avatar.nameLabel.transform;
                label.rotation = Quaternion.LookRotation(label.position - position);
            }

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                Debug.Log("[Lab6] Скріншот: " + filePath);
            }
            finally
            {
                RenderTexture.active = previous;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
