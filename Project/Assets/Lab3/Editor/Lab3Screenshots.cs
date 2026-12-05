using System;
using System.Collections.Generic;
using System.IO;
using Lab2.EditorTools;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using Object = UnityEngine.Object;

namespace Lab3.EditorTools
{
    /// <summary>
    /// Скріншоти сцени Lab3 (PNG 1920×1080) без Play Mode і без шолома — як у Lab2:
    /// тимчасова камера рендерить у RenderTexture. Усі Canvas у сцені — World Space, тому потрапляють у кадр
    /// (Screen Space Overlay камера не рендерила б). Стан UI (відкритий планшет, картка, кроки візарда)
    /// виставляється викликом тих самих публічних методів, що й у грі. Після зйомки сцена перевідкривається з диска.
    /// Запуск: меню "Lab3/Capture Screenshots" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab3.EditorTools.Lab3Screenshots.Capture -quit
    /// </summary>
    public static class Lab3Screenshots
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const float EyeHeight = 1.6f;

        [MenuItem("Lab3/Capture Screenshots")]
        public static void Capture()
        {
            if (!File.Exists(Lab3Builder.ScenePath))
                throw new FileNotFoundException("[Lab3] Сцену не знайдено, спочатку виконайте Lab3/Build All: " + Lab3Builder.ScenePath);
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab3/screenshots"));
            Directory.CreateDirectory(outputDir);

            EditorSceneManager.OpenScene(Lab3Builder.ScenePath, OpenSceneMode.Single);

            XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
            var panel = Object.FindFirstObjectByType<SpatialPanel>();
            var form = Object.FindFirstObjectByType<SettingsForm>();
            var wizard = Object.FindFirstObjectByType<SafetyWizard>();
            var card = Object.FindFirstObjectByType<InfoCard>();
            if (origin == null || panel == null || form == null || wizard == null || card == null)
                throw new MissingReferenceException("[Lab3] У сцені бракує XR Origin / SpatialPanel / SettingsForm / SafetyWizard / InfoCard");

            var vignette = Object.FindFirstObjectByType<TunnelingVignetteController>();
            if (vignette != null)
                vignette.gameObject.SetActive(false);

            Transform head = origin.Camera.transform;
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;

            try
            {
                form.Initialize(); // слухачі UI + типові/збережені значення
                form.SetValues(WorkshopSettings.Defaults());

                Vector3 start = Lab2Builder.RigStart;
                Vector3 machineView = Lab3Builder.AnchorMachine;

                // 01 — загальний план: верстат (праворуч), стенд з UI, верстак.
                Shot(outputDir, "01_overview.png", new Vector3(-1.5f, 7.5f, -8.5f), new Vector3(1f, 0.8f, 1.5f), 55f);

                // 02 — стенд з World Space Canvas (його натискають променем здалеку).
                PoseHead(origin, new Vector3(2.1f, 0f, 1.2f), Lab2Builder.StandPosition + Vector3.up * 1.7f);
                ShotFromHead(outputDir, "02_stand_board_ray_ui.png", head, 60f);

                // 03 — планшет відкрито перед головою: форма з типовими значеннями.
                PoseHead(origin, start, start + new Vector3(0f, 1.25f, 1f));
                panel.ShowPage(0);
                OpenPanel(panel);
                ShotFromHead(outputDir, "03_tablet_settings_form.png", head, 60f);

                // 04 — верстат з типовими налаштуваннями (без планшета).
                panel.Close();
                PoseHead(origin, machineView, Lab3Builder.MachinePosition + Vector3.up * 1.1f);
                ShotFromHead(outputDir, "04_machine_default.png", head, 60f);

                // 05 — змінені значення форми і їх вплив на сцену: 900 об/хв, латунь, маячок, світло 45 %.
                var changed = new WorkshopSettings
                {
                    operatorName = "Голошумов В.",
                    machineOn = true,
                    spindleRpm = 900f,
                    lightIntensity = 0.45f,
                    beaconOn = true,
                    infoCardsOn = true,
                    materialIndex = 2
                };
                form.SetValues(changed);
                PoseHead(origin, machineView, Lab3Builder.MachinePosition + Vector3.up * 1.0f);
                ShotFromHead(outputDir, "05_machine_settings_applied.png", head, 60f);
                PoseHead(origin, machineView + new Vector3(-0.1f, 0f, 0f), Lab3Builder.MachinePosition + new Vector3(0f, 0.75f, 0f));
                panel.ShowPage(0);
                OpenPanel(panel);
                ShotFromHead(outputDir, "06_tablet_form_changed.png", head, 70f);
                panel.Close();

                // 07 — картка верстата (наведення променем на верстат).
                form.SetValues(WorkshopSettings.Defaults());
                ShowCardFor("Machine", card);
                PoseHead(origin, machineView + new Vector3(-0.2f, 0f, -0.3f), Lab3Builder.MachinePosition + Vector3.up * 1.45f);
                ShotFromHead(outputDir, "07_info_card_machine.png", head, 65f);

                // 08 — картка деталі (шестерня на верстаку).
                ShowCardFor("Gear", card);
                Vector3 bench = Lab2Builder.AnchorWorkbench;
                GameObject gear = GameObject.Find("Gear");
                PoseHead(origin, bench + new Vector3(-0.6f, 0f, -0.3f), gear.transform.position + Vector3.up * 0.3f);
                ShotFromHead(outputDir, "08_info_card_gear.png", head, 60f);

                // 09 — картка верстака.
                ShowCardFor("Workbench", card);
                PoseHead(origin, bench + new Vector3(0f, 0f, -0.9f), Lab2Builder.WorkbenchPosition + Vector3.up * 1.5f);
                ShotFromHead(outputDir, "09_info_card_workbench.png", head, 65f);
                card.Hide();

                // 10–14 — візард: не розпочато → інформаційний крок → помилка → правильна відповідь → результат.
                DateTime t0 = new DateTime(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc);
                int tick = 0;
                wizard.saveReportToFile = false;
                wizard.SetClock(() => t0.AddSeconds(4 * tick++));
                form.SetValues(changed); // ім'я оператора для звіту

                PoseHead(origin, start, start + new Vector3(0f, 1.25f, 1f));
                panel.ShowPage(1);
                OpenPanel(panel);
                wizard.Render();
                ShotFromHead(outputDir, "10_wizard_not_started.png", head, 60f);

                wizard.StartWizard();
                ShotFromHead(outputDir, "11_wizard_step_info.png", head, 60f);

                wizard.Next();
                wizard.SubmitAnswer(1); // помилка: «Рукавички»
                ShotFromHead(outputDir, "12_wizard_wrong_answer.png", head, 60f);

                wizard.SubmitAnswer(0); // правильно: «Захисні окуляри»
                ShotFromHead(outputDir, "13_wizard_correct_answer.png", head, 60f);

                // Решта питань — правильно з першої спроби.
                wizard.Next();
                AnswerCorrect(wizard);
                wizard.Next();
                AnswerCorrect(wizard);
                wizard.Next();
                AnswerCorrect(wizard);
                wizard.Next(); // «Завершити» → результат
                ShotFromHead(outputDir, "14_wizard_result.png", head, 60f);
                Debug.Log("[Lab3] Звіт для скріншота: " + JsonUtility.ToJson(wizard.LastReport));

                // 15 — сторінка «Довідка».
                panel.ShowPage(2);
                ShotFromHead(outputDir, "15_tablet_help.png", head, 60f);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                EditorSceneManager.OpenScene(Lab3Builder.ScenePath, OpenSceneMode.Single); // відкидаємо тимчасові зміни
            }

            Debug.Log("[Lab3] Скріншоти збережено в " + outputDir);
        }

        private static void AnswerCorrect(SafetyWizard wizard)
        {
            WizardStepData step = wizard.Machine.Current;
            wizard.SubmitAnswer(step.correctOption);
        }

        private static void OpenPanel(SpatialPanel panel)
        {
            panel.PlaceInFrontOfHead();
            panel.panelRoot.SetActive(true);
        }

        /// <summary>Імітує наведення на об'єкт: той самий виклик, що робить InfoCardTrigger при hover.</summary>
        private static void ShowCardFor(string objectName, InfoCard card)
        {
            GameObject go = GameObject.Find(objectName);
            var trigger = go != null ? go.GetComponent<InfoCardTrigger>() : null;
            if (trigger == null)
                throw new MissingReferenceException("[Lab3] Немає InfoCardTrigger на " + objectName);
            trigger.ShowCard();
        }

        /// <summary>XR Origin стоїть у feet, голова (камера) на висоті очей дивиться на lookAt.</summary>
        private static void PoseHead(XROrigin origin, Vector3 feet, Vector3 lookAt)
        {
            origin.transform.position = feet;
            Transform head = origin.Camera.transform;
            head.position = feet + Vector3.up * EyeHeight;
            head.rotation = Quaternion.LookRotation(lookAt - head.position, Vector3.up);

            // Контролери — приблизно в руках (у грі їх ставить трекінг).
            Vector3 flat = head.forward;
            flat.y = 0f;
            Quaternion yaw = Quaternion.LookRotation(flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.forward);
            PoseController(origin.transform, "Left Controller", feet + yaw * new Vector3(-0.22f, 1.2f, 0.3f), yaw);
            PoseController(origin.transform, "Right Controller", feet + yaw * new Vector3(0.22f, 1.2f, 0.3f), yaw);

            // Картка стежить за головою в LateUpdate; у редакторі оновлюємо вручну.
            foreach (InfoCard card in Object.FindObjectsByType<InfoCard>(FindObjectsSortMode.None))
                card.UpdatePose();
        }

        private static void PoseController(Transform rigRoot, string name, Vector3 position, Quaternion yaw)
        {
            foreach (Transform child in rigRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    child.SetPositionAndRotation(position, yaw * Quaternion.Euler(25f, 0f, 0f));
                    return;
                }
            }
        }

        private static void ShotFromHead(string dir, string file, Transform head, float fov)
        {
            Shot(dir, file, head.position, head.position + head.forward, fov);
        }

        private static void Shot(string dir, string file, Vector3 position, Vector3 target, float fov)
        {
            Canvas.ForceUpdateCanvases(); // перебудувати UI (тексти, кольори кнопок) перед рендером

            var camGo = new GameObject("TEMP_ScreenshotCamera");
            camGo.transform.position = position;
            camGo.transform.LookAt(target);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fov;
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
                string path = Path.Combine(dir, file);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log("[Lab3] Скріншот: " + path);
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
