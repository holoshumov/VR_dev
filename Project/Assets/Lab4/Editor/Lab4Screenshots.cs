using System.Collections.Generic;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Lab4.EditorTools
{
    /// <summary>
    /// Скріншоти сцени Lab4 для звіту (PNG 1920x1080) без шолома й без запуску гри, як у Lab2Screenshots:
    /// тимчасова камера рендерить у RenderTexture. Руки ставляться туди, де їх тримала б людина,
    /// а стани (деталь у пазі, неправильна деталь, жест) відтворюються тими самими методами, що й у грі.
    /// Запуск: меню "Lab4/Capture Screenshots" або -executeMethod Lab4.EditorTools.Lab4Screenshots.Capture
    /// Сцена після зйомки перевідкривається з диска (тимчасові зміни не зберігаються).
    /// </summary>
    public static class Lab4Screenshots
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const float EyeHeight = 1.6f;

        [MenuItem("Lab4/Capture Screenshots")]
        public static void Capture()
        {
            if (!File.Exists(Lab4Builder.ScenePath))
                throw new FileNotFoundException("[Lab4] Спочатку виконайте Lab4/Build All: " + Lab4Builder.ScenePath);
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab4/screenshots"));
            Directory.CreateDirectory(outputDir);
            EditorSceneManager.OpenScene(Lab4Builder.ScenePath, OpenSceneMode.Single);

            XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
            var temporary = new List<GameObject>();
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;

            try
            {
                PoseHands(origin);
                Vector3 eye = Lab4Builder.RigStart + Vector3.up * EyeHeight;

                // 01 — загальний план: верстак з лотком і монтажною плитою, пульт, табло жестів.
                RenderShot(temporary, Path.Combine(outputDir, "01_overview.png"), new Vector3(-0.3f, 3.6f, -1.6f), new Vector3(-1.6f, 0.9f, 3f), 55f);

                // 02 — вигляд з голови: дві руки (моделі XR Hands) над верстаком.
                RenderShot(temporary, Path.Combine(outputDir, "02_hands_rig_view.png"), eye, new Vector3(-1.85f, 1.05f, 2.6f), 75f);

                // 03 — монтажна станція до збирання: деталі на лотку, пази порожні (жовті).
                Vector3 stationCam = new Vector3(-2.15f, 1.75f, 1.65f);
                Vector3 stationTarget = new Vector3(-2.15f, 1.2f, 2.95f);
                RenderShot(temporary, Path.Combine(outputDir, "03_assembly_before.png"), stationCam, stationTarget, 55f);

                // 04 — неправильна деталь (шестерня) над пазом підшипника: червоний індикатор.
                AssemblyStation station = Object.FindFirstObjectByType<AssemblyStation>();
                AssemblySlot bearingSlot = FindSlot(station, "Bearing");
                Transform gear = GameObject.Find("Gear").transform;
                gear.position = bearingSlot.transform.position + new Vector3(0f, 0.06f, 0f);
                bearingSlot.SetVisualState(SlotVisualState.HoverWrong);
                SetStationText(station, 0, "Не та деталь: Gear");
                RenderShot(temporary, Path.Combine(outputDir, "04_assembly_wrong_part.png"), stationCam, stationTarget, 55f);

                // 05 — після збирання: усі деталі в пазах (зелене світіння), «Зібрано 3/3», лампа зелена.
                foreach (AssemblySlot slot in station.slots)
                {
                    Transform part = GameObject.Find(slot.AcceptedPartId).transform;
                    Transform attach = slot.socket.attachTransform;
                    part.SetPositionAndRotation(attach.position, attach.rotation);
                    slot.SetVisualState(SlotVisualState.Installed);
                }
                SetStationText(station, 3, "ВУЗОЛ ЗІБРАНО!");
                SetLamp(station.statusLamp, station.completeColor * 3f, station.completeColor);
                RenderShot(temporary, Path.Combine(outputDir, "05_assembly_after.png"), stationCam, stationTarget, 55f);

                // 06 — пульт для пальців: кнопки, тумблери (СВІТЛО увімкнено), слайдер.
                PokeToggleSwitch lightToggle = GameObject.Find("Toggle_Light").GetComponent<PokeToggleSwitch>();
                lightToggle.lever.localRotation = Quaternion.Euler(-lightToggle.leverAngle, 0f, 0f);
                SetLamp(lightToggle.stateLamp, new Color(0.2f, 0.95f, 0.3f) * 2f, new Color(0.2f, 0.95f, 0.3f));
                LampSwitch lamp = Object.FindFirstObjectByType<LampSwitch>();
                lamp.lampLight.enabled = true;
                SetLamp(lamp.bulb, lamp.onColor * 3f, lamp.onColor);
                Vector3 c = Lab4Builder.ConsoleCenter;
                RenderShot(temporary, Path.Combine(outputDir, "06_poke_panel.png"),
                    new Vector3(c.x, 1.45f, c.z - 0.6f), new Vector3(c.x, Lab4Builder.ConsoleTopY + 0.05f, c.z + 0.02f), 50f);

                // 07 — табло жестів: стан «великий палець вгору» (OK) / щипок.
                GestureDisplay display = Object.FindFirstObjectByType<GestureDisplay>();
                display.label.text = "ЖЕСТИ РУК\nЛіва: Щипок (щипок 0.97)\nПрава: Великий палець вгору (щипок 0.00)";
                display.SetLampColor(display.leftLamp, GestureDisplay.GestureColor(HandGesture.Pinch));
                display.SetLampColor(display.rightLamp, GestureDisplay.GestureColor(HandGesture.ThumbsUp));
                display.leftPinchBar.localScale = new Vector3(0.97f, 1f, 1f);
                display.okSign.SetActive(true);
                Vector3 b = Lab4Builder.GestureBoardPosition;
                RenderShot(temporary, Path.Combine(outputDir, "07_gesture_board.png"), b + new Vector3(0.3f, -0.1f, -1.4f), b, 45f);
            }
            finally
            {
                foreach (GameObject go in temporary)
                {
                    if (go != null)
                        Object.DestroyImmediate(go);
                }
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                EditorSceneManager.OpenScene(Lab4Builder.ScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[Lab4] Скріншоти збережено в " + outputDir);
        }

        /// <summary>Камера на висоті голови; руки — перед грудьми над верстаком; контролери ховаємо (у режимі рук їх не видно).</summary>
        private static void PoseHands(XROrigin origin)
        {
            if (origin == null)
                return;
            origin.transform.SetPositionAndRotation(Lab4Builder.RigStart, Quaternion.identity);
            origin.Camera.transform.position = Lab4Builder.RigStart + Vector3.up * EyeHeight;

            foreach (Transform t in origin.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Left Controller" || t.name == "Right Controller")
                    t.gameObject.SetActive(false);
                else if (t.name == "Left Hand")
                    PoseHand(t, Lab4Builder.RigStart + new Vector3(-0.2f, 1.15f, 0.42f), true);
                else if (t.name == "Right Hand")
                    PoseHand(t, Lab4Builder.RigStart + new Vector3(0.2f, 1.15f, 0.42f), false);
            }
        }

        private static void PoseHand(Transform hand, Vector3 position, bool left)
        {
            // У префабі моделі рук вимкнені — їх вмикає XRInputModalityManager, коли рука відстежується.
            // Для кадру вмикаємо модель для Quest (варіант для Android XR лишаємо вимкненим).
            foreach (Transform t in hand.GetComponentsInChildren<Transform>(true))
                t.gameObject.SetActive(!t.name.Contains("Android"));
            hand.gameObject.SetActive(true);
            // Долоня донизу, пальці вперед і трохи до центру.
            hand.SetPositionAndRotation(position, Quaternion.Euler(10f, left ? 15f : -15f, 0f));
        }

        private static AssemblySlot FindSlot(AssemblyStation station, string partId)
        {
            foreach (AssemblySlot slot in station.slots)
            {
                if (slot.AcceptedPartId == partId)
                    return slot;
            }
            throw new KeyNotFoundException("[Lab4] Немає паза для " + partId);
        }

        private static void SetStationText(AssemblyStation station, int installed, string message)
        {
            station.progressLabel.text = "МОНТАЖ ВУЗЛА\nЗібрано " + installed + "/" + station.slots.Count + "\n" + message;
        }

        private static void SetLamp(Renderer renderer, Color emission, Color baseColor)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", baseColor);
            block.SetColor("_EmissionColor", emission);
            renderer.SetPropertyBlock(block);
        }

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
            camGo.AddComponent<UniversalAdditionalCameraData>();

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
                Debug.Log("[Lab4] Скріншот: " + filePath);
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
