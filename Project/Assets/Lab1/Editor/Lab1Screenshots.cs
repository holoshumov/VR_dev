using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Lab1.EditorTools
{
    /// <summary>
    /// Робить скріншоти сцени для звіту (PNG 1920x1080) без запуску гри:
    /// тимчасова камера рендерить у RenderTexture, пікселі зчитуються в Texture2D і зберігаються у файл.
    /// Запуск: меню "Lab1/Capture Screenshots" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab1.EditorTools.Lab1Screenshots.Capture -quit
    /// (без -nographics, бо для рендерингу потрібна відеокарта).
    /// Screen Space Overlay UI на рендерах з камери не відображається — це очікувано.
    /// </summary>
    public static class Lab1Screenshots
    {
        private const int Width = 1920;
        private const int Height = 1080;

        [MenuItem("Lab1/Capture Screenshots")]
        public static void Capture()
        {
            if (!File.Exists(Lab1Builder.ScenePath))
                throw new FileNotFoundException("[Lab1] Сцену не знайдено, спочатку виконайте Lab1/Build All: " + Lab1Builder.ScenePath);

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[Lab1] Скріншоти скасовано користувачем.");
                return;
            }

            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab1/screenshots"));
            Directory.CreateDirectory(outputDir);

            EditorSceneManager.OpenScene(Lab1Builder.ScenePath, OpenSceneMode.Single);

            GameObject player = GameObject.FindWithTag(Tags.Player);
            if (player == null)
                player = GameObject.Find("Player");
            if (player == null)
                throw new MissingReferenceException("[Lab1] У сцені немає об'єкта Player");

            // Усі тимчасові об'єкти збираємо в список, щоб гарантовано прибрати їх наприкінці.
            var temporary = new List<GameObject>();

            // У редакторі шейдери компілюються асинхронно (спершу малюється «заглушка»),
            // тому на час зйомки вимикаємо асинхронну компіляцію.
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;

            try
            {
                // Тимчасові деталі на верстаку та стенді: у грі їх створює спавнер у Start,
                // а в режимі редагування Start не викликається.
                PlaceTemporaryDetails(temporary);

                // 01 — вигляд гравця: та сама позиція, що й у CinemachineFollow (Player + FollowOffset).
                Vector3 playerPos = player.transform.position;
                RenderShot(temporary, Path.Combine(outputDir, "01_game_view.png"),
                    playerPos + Lab1Builder.FollowOffset, playerPos, 60f);

                // 02 — загальний план: високо й під кутом, щоб було видно весь цех 20x20.
                RenderShot(temporary, Path.Combine(outputDir, "02_overview.png"),
                    new Vector3(0f, 20f, -17f), new Vector3(0f, 0f, 0.5f), 55f);

                // 03 — крупний план верстака та стенда з деталями.
                Vector3 benchCenter = (Lab1Builder.WorkbenchPosition + Lab1Builder.StandPosition) * 0.5f;
                RenderShot(temporary, Path.Combine(outputDir, "03_workbench.png"),
                    benchCenter + new Vector3(0f, 2.6f, -4.3f), benchCenter + new Vector3(0f, 1.1f, 0f), 60f);
            }
            finally
            {
                foreach (GameObject go in temporary)
                {
                    if (go != null)
                        Object.DestroyImmediate(go);
                }

                ShaderUtil.allowAsyncCompilation = asyncCompilation;

                // Перевідкриваємо сцену з диска, щоб відкинути всі тимчасові зміни (сцену НЕ зберігаємо).
                EditorSceneManager.OpenScene(Lab1Builder.ScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[Lab1] Скріншоти збережено в " + outputDir);
        }

        /// <summary>Ставить кілька екземплярів префаба Detail на верстак і стенд (лише для кадру).</summary>
        private static void PlaceTemporaryDetails(List<GameObject> temporary)
        {
            GameObject detailPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab1Builder.DetailPrefabPath);
            if (detailPrefab == null)
                throw new FileNotFoundException("[Lab1] Префаб не знайдено: " + Lab1Builder.DetailPrefabPath);

            Vector3 bench = Lab1Builder.WorkbenchPosition;
            Vector3 stand = Lab1Builder.StandPosition;
            float onTop = Lab1Builder.WorkbenchTopY + 0.43f; // деталь стоїть «монеткою»: радіус диска 0.3 + зуб

            Vector3[] positions =
            {
                new Vector3(bench.x - 0.9f, onTop, bench.z - 0.1f),
                new Vector3(bench.x, onTop, bench.z + 0.1f),
                new Vector3(bench.x + 0.6f, onTop, bench.z - 0.25f),
                new Vector3(stand.x - 0.5f, 0.53f, stand.z - 0.3f), // на основі стенда
            };

            for (int i = 0; i < positions.Length; i++)
            {
                var detail = (GameObject)PrefabUtility.InstantiatePrefab(detailPrefab);
                detail.name = "TEMP_Detail_" + (i + 1);
                detail.transform.position = positions[i];
                detail.transform.rotation = Quaternion.Euler(0f, -25f + i * 20f, 0f);
                temporary.Add(detail);
            }
        }

        /// <summary>Рендерить кадр тимчасовою камерою з позиції position, що дивиться на target, і зберігає PNG.</summary>
        private static void RenderShot(List<GameObject> temporary, string filePath, Vector3 position, Vector3 target, float fieldOfView)
        {
            var camGo = new GameObject("TEMP_ScreenshotCamera");
            temporary.Add(camGo);
            camGo.transform.position = position;
            camGo.transform.LookAt(target);

            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.aspect = (float)Width / Height;

            // Явно додаємо дані камери URP (якщо їх ще не додав сам пайплайн).
            if (camGo.GetComponent<UniversalAdditionalCameraData>() == null)
                camGo.AddComponent<UniversalAdditionalCameraData>();

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture previousActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                // Перший рендер «прогріває» пайплайн (тіні, буфери), другий — чистовий.
                cam.Render();
                cam.Render();

                // Зчитуємо пікселі з GPU у звичайну текстуру.
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                if (png == null || png.Length == 0)
                    throw new IOException("[Lab1] Не вдалося закодувати PNG: " + filePath);

                File.WriteAllBytes(filePath, png);
                Debug.Log("[Lab1] Скріншот: " + filePath);
            }
            finally
            {
                RenderTexture.active = previousActive;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
