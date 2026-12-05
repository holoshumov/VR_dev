using System.Collections.Generic;
using System.IO;
using Lab2.EditorTools;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Object = UnityEngine.Object;

namespace Lab3.EditorTools
{
    /// <summary>
    /// Автоматична збірка лабораторної роботи №3 (просторовий UI):
    /// матеріали і картки обладнання (ScriptableObject) → копія VR-сцени Lab2 → верстат, планшет, картки,
    /// стенд з UI → Build Settings (сцена ДОДАЄТЬСЯ, сцени інших лаб лишаються).
    /// Запуск: меню "Lab3/Build All" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab3.EditorTools.Lab3Builder.BuildAll -quit
    /// Ідемпотентний: повторний запуск перезаписує сцену, ассети оновлюються «на місці» (GUID не змінюються).
    /// </summary>
    public static class Lab3Builder
    {
        public const string RootFolder = "Assets/Lab3";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string DataFolder = RootFolder + "/Data";
        public const string ScenesFolder = RootFolder + "/Scenes";
        public const string ScenePath = ScenesFolder + "/Lab3_SpatialUI.unity";

        // Розкладка (метри, світові координати). Решта цеху — з Lab2 (Lab2Builder).
        public static readonly Vector3 MachinePosition = new Vector3(3.4f, 0f, 0.2f);
        public const float MachineYaw = -90f; // передня (операторська) сторона дивиться до центру цеху (−X)
        public static readonly Vector3 AnchorMachine = new Vector3(1.9f, 0f, 0.2f);
        public static readonly Vector3 TabletStart = new Vector3(0f, 1.45f, -3.5f);

        // Планшет: 1000×700 px × 0.0005 = 0.5 × 0.35 м.
        public const float TabletWidth = 1000f;
        public const float TabletHeight = 700f;
        public const float TabletScale = 0.0005f;

        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Lab3/Build All")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[Lab3] Збірку скасовано користувачем.");
                return;
            }

            Debug.Log("[Lab3] Початок збірки лабораторної роботи №3...");

            // Сцена Lab3 — копія VR-цеху з Lab2 (XR Origin, телепортація, деталі, сокет).
            if (!File.Exists(Lab2Builder.ScenePath))
            {
                Debug.Log("[Lab3] Сцени Lab2 немає — спочатку будую її (Lab2Builder.BuildAll).");
                Lab2Builder.BuildAll();
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(DataFolder);
            EnsureFolder(ScenesFolder);
            CreateMaterials();
            Dictionary<string, EquipmentInfo> infos = CreateEquipmentInfos();

            if (File.Exists(ScenePath))
                AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(Lab2Builder.ScenePath, ScenePath))
                throw new IOException("[Lab3] Не вдалося скопіювати сцену Lab2 у " + ScenePath);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildScene(infos);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("[Lab3] Не вдалося зберегти сцену " + ScenePath);
            Debug.Log("[Lab3] Сцену збережено: " + ScenePath);

            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Lab3] Збірку завершено успішно.");
        }

        /// <summary>Додає сцену Lab3 у кінець Build Settings, не чіпаючи сцени інших лаб.</summary>
        public static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == ScenePath)
                {
                    s.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    Debug.Log("[Lab3] Сцена вже є в Build Settings.");
                    return;
                }
            }
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Lab3] Build Settings: додано " + ScenePath + " (усього сцен: " + scenes.Count + ").");
        }

        // =====================================================================
        // Матеріали і дані карток
        // =====================================================================

        private static void CreateMaterials()
        {
            Materials.Clear();
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null)
                throw new System.InvalidOperationException("[Lab3] Шейдер не знайдено: " + LitShaderName);

            CreateMaterial(lit, "MachineBody", new Color(0.24f, 0.44f, 0.40f), 0.2f, 0.45f);
            CreateMaterial(lit, "MachineDark", new Color(0.16f, 0.17f, 0.19f), 0.6f, 0.5f);
            CreateMaterial(lit, "Chrome", new Color(0.78f, 0.79f, 0.82f), 0.9f, 0.8f);
            CreateMaterial(lit, "Steel", new Color(0.55f, 0.58f, 0.62f), 0.8f, 0.6f);
            CreateMaterial(lit, "Aluminium", new Color(0.86f, 0.88f, 0.92f), 0.7f, 0.7f);
            CreateMaterial(lit, "Brass", new Color(0.85f, 0.63f, 0.22f), 0.9f, 0.7f);
            CreateMaterial(lit, "EmergencyRed", new Color(0.85f, 0.08f, 0.08f), 0.1f, 0.5f);
            CreateMaterial(lit, "DisplayPanel", new Color(0.05f, 0.07f, 0.09f), 0.1f, 0.8f);
            Material lamp = CreateMaterial(lit, "BeaconLamp", new Color(1f, 0.55f, 0.05f), 0f, 0.6f);
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor", new Color(1f, 0.5f, 0.05f) * 2.5f);
            lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(lamp);
        }

        private static Material CreateMaterial(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            Materials[name] = mat;
            return mat;
        }

        private static Material Mat(string name)
        {
            if (!Materials.TryGetValue(name, out Material mat) || mat == null)
                throw new KeyNotFoundException("[Lab3] Матеріал не створено: " + name);
            return mat;
        }

        /// <summary>Ассети EquipmentInfo (ScriptableObject) для верстата, верстака і чотирьох деталей.</summary>
        private static Dictionary<string, EquipmentInfo> CreateEquipmentInfos()
        {
            Color machineColor = new Color(0.20f, 0.70f, 0.55f);
            Color benchColor = new Color(0.85f, 0.60f, 0.25f);
            Color detailColor = new Color(0.30f, 0.60f, 1.00f);

            return new Dictionary<string, EquipmentInfo>
            {
                ["Machine"] = CreateInfo("Machine_Lathe", "Токарний верстат ТВ-16",
                    "Навчальний токарно-гвинторізний верстат для обробки тіл обертання (вали, втулки, болти).",
                    machineColor,
                    ("Найбільший діаметр обробки", "320 мм"), ("Відстань між центрами", "750 мм"),
                    ("Оберти шпинделя", "0–1000 об/хв"), ("Потужність двигуна", "1,5 кВт"), ("Маса", "490 кг")),
                ["Workbench"] = CreateInfo("Workbench", "Слюсарний верстак",
                    "Робоче місце для складання і перевірки деталей. Праворуч — жовта зона встановлення (сокет з Lab2).",
                    benchColor,
                    ("Стільниця", "3,0 × 1,2 м, дерево"), ("Висота", "0,98 м"), ("Навантаження", "до 300 кг")),
                ["Gear"] = CreateInfo("Detail_Gear", "Шестерня Z8",
                    "Прямозуба шестерня з 8 зубцями. Встановлюється в зону складання на верстаку.",
                    detailColor,
                    ("Модуль", "m = 2"), ("Діаметр", "160 мм"), ("Матеріал", "сталь 45"), ("Маса", "0,4 кг")),
                ["Bolt"] = CreateInfo("Detail_Bolt", "Болт М30",
                    "Болт з шестигранною головкою для кріплення кожуха верстата.",
                    detailColor,
                    ("Різьба", "M30 × 3,5"), ("Довжина", "120 мм"), ("Клас міцності", "8.8"), ("Маса", "0,2 кг")),
                ["Wrench"] = CreateInfo("Detail_Wrench", "Гайковий ключ 30 мм",
                    "Ріжковий ключ для затягування болтів М30.",
                    detailColor,
                    ("Розмір зіву", "30 мм"), ("Довжина", "280 мм"), ("Матеріал", "Cr-V сталь"), ("Маса", "0,3 кг")),
                ["Housing"] = CreateInfo("Detail_Housing", "Корпус підшипника",
                    "Литий корпус під підшипник шпинделя.",
                    detailColor,
                    ("Розмір", "120 × 120 × 120 мм"), ("Матеріал", "чавун СЧ20"), ("Маса", "0,5 кг")),
            };
        }

        private static EquipmentInfo CreateInfo(string file, string title, string description, Color accent,
            params (string name, string value)[] specs)
        {
            string path = DataFolder + "/" + file + ".asset";
            var info = AssetDatabase.LoadAssetAtPath<EquipmentInfo>(path);
            if (info == null)
            {
                info = ScriptableObject.CreateInstance<EquipmentInfo>();
                AssetDatabase.CreateAsset(info, path);
            }

            info.equipmentName = title;
            info.description = description;
            info.accentColor = accent;
            info.specs = new List<EquipmentInfo.Spec>();
            foreach ((string name, string value) in specs)
                info.specs.Add(new EquipmentInfo.Spec(name, value));
            EditorUtility.SetDirty(info);
            return info;
        }

        // =====================================================================
        // Сцена
        // =====================================================================

        private static void BuildScene(Dictionary<string, EquipmentInfo> infos)
        {
            XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
            if (origin == null || origin.Camera == null)
                throw new MissingComponentException("[Lab3] У сцені Lab2 немає XR Origin з камерою");
            Camera head = origin.Camera;

            // Світло цеху запам'ятовуємо ДО того, як додамо лампу-маячок (вона керується окремо).
            Light[] workshopLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);

            GameObject machine = CreateMachine(out MachineSpindle spindle, out GameObject beacon, out Renderer workpiece, out TextMesh display);
            CreateMachineAnchor();

            InfoCard card = CreateInfoCard(head);
            AddInfoTriggers(machine, infos, card);

            var controllerGo = new GameObject("Workshop Controller");
            var workshop = controllerGo.AddComponent<WorkshopController>();
            workshop.lights = workshopLights;
            workshop.baseIntensities = new float[workshopLights.Length];
            for (int i = 0; i < workshopLights.Length; i++)
                workshop.baseIntensities[i] = workshopLights[i].intensity;
            workshop.spindle = spindle;
            workshop.beacon = beacon;
            workshop.workpiece = workpiece;
            workshop.workpieceMaterials = new[] { Mat("Steel"), Mat("Aluminium"), Mat("Brass") };
            workshop.machineDisplay = display;
            workshop.infoCard = card;
            workshop.Apply(WorkshopSettings.Defaults()); // стан сцени в редакторі = типові налаштування

            SpatialPanel panel = CreateTablet(head, workshop);
            CreateStandBoard(panel, head);

            Debug.Log("[Lab3] Об'єкти сцени створено.");
        }

        // ---------------- Верстат ----------------

        /// <summary>
        /// Токарний верстат з примітивів. Локальна вісь X — уздовж станини, оператор стоїть з боку +Z.
        /// Шпиндель з патроном і заготовкою обертається (MachineSpindle), на бабці — маячок і табло.
        /// </summary>
        private static GameObject CreateMachine(out MachineSpindle spindle, out GameObject beacon, out Renderer workpiece, out TextMesh display)
        {
            var root = new GameObject("Machine");
            root.transform.SetPositionAndRotation(MachinePosition, Quaternion.Euler(0f, MachineYaw, 0f));
            Transform t = root.transform;

            Material body = Mat("MachineBody");
            Material dark = Mat("MachineDark");
            Material chrome = Mat("Chrome");

            CreatePart(PrimitiveType.Cube, "Cabinet_Left", t, new Vector3(-0.6f, 0.4f, 0f), new Vector3(0.5f, 0.8f, 0.55f), body);
            CreatePart(PrimitiveType.Cube, "Cabinet_Right", t, new Vector3(0.65f, 0.4f, 0f), new Vector3(0.4f, 0.8f, 0.55f), body);
            CreatePart(PrimitiveType.Cube, "Bed", t, new Vector3(0f, 0.89f, 0f), new Vector3(1.8f, 0.18f, 0.45f), dark);
            CreatePart(PrimitiveType.Cube, "Headstock", t, new Vector3(-0.65f, 1.19f, 0f), new Vector3(0.45f, 0.42f, 0.5f), body);
            CreatePart(PrimitiveType.Cube, "Tailstock", t, new Vector3(0.65f, 1.1f, 0f), new Vector3(0.2f, 0.25f, 0.3f), body);
            CreatePart(PrimitiveType.Cube, "Carriage", t, new Vector3(0.1f, 1.04f, 0.05f), new Vector3(0.18f, 0.12f, 0.38f), dark);
            CreatePart(PrimitiveType.Cube, "ToolPost", t, new Vector3(0.1f, 1.13f, -0.02f), new Vector3(0.07f, 0.07f, 0.12f), chrome);

            // Шпиндель: обертається навколо локальної осі X разом з патроном, кулачками і заготовкою.
            var spindleGo = new GameObject("Spindle");
            spindleGo.transform.SetParent(t, false);
            spindleGo.transform.localPosition = new Vector3(-0.4f, 1.2f, 0f);
            spindle = spindleGo.AddComponent<MachineSpindle>();
            spindle.localAxis = Vector3.right;

            CreatePart(PrimitiveType.Cylinder, "Chuck", spindleGo.transform, new Vector3(0.02f, 0f, 0f), new Vector3(0.22f, 0.04f, 0.22f), chrome,
                false, new Vector3(0f, 0f, 90f));
            for (int i = 0; i < 3; i++)
            {
                Quaternion around = Quaternion.Euler(i * 120f, 0f, 0f);
                CreatePart(PrimitiveType.Cube, "Jaw_" + (i + 1), spindleGo.transform, new Vector3(0.07f, 0f, 0f) + around * new Vector3(0f, 0.065f, 0f),
                    new Vector3(0.05f, 0.05f, 0.035f), dark, false, new Vector3(i * 120f, 0f, 0f));
            }
            GameObject piece = CreatePart(PrimitiveType.Cylinder, "Workpiece", spindleGo.transform, new Vector3(0.28f, 0f, 0f),
                new Vector3(0.05f, 0.2f, 0.05f), Mat("Steel"), false, new Vector3(0f, 0f, 90f));
            workpiece = piece.GetComponent<Renderer>();

            // Пульт: табло (TextMesh) і аварійна кнопка на передній стінці бабки.
            CreatePart(PrimitiveType.Cube, "DisplayPanel", t, new Vector3(-0.65f, 1.22f, 0.26f), new Vector3(0.36f, 0.26f, 0.02f), Mat("DisplayPanel"), false);
            display = CreateLabel("Display", t, new Vector3(-0.65f, 1.24f, 0.275f), "", 0.045f, new Color(0.3f, 1f, 0.5f));
            display.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // читається з боку оператора (+Z)
            CreatePart(PrimitiveType.Cylinder, "EmergencyStop", t, new Vector3(-0.47f, 1.06f, 0.27f), new Vector3(0.06f, 0.015f, 0.06f),
                Mat("EmergencyRed"), false, new Vector3(90f, 0f, 0f));

            // Сигнальна лампа (маячок): помаранчеве світло, що обертається.
            beacon = new GameObject("Beacon");
            beacon.transform.SetParent(t, false);
            beacon.transform.localPosition = new Vector3(-0.78f, 1.40f, -0.15f);
            CreatePart(PrimitiveType.Cylinder, "Post", beacon.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.04f, 0.04f, 0.04f), dark, false);
            var lampGo = CreatePart(PrimitiveType.Cylinder, "Lamp", beacon.transform, new Vector3(0f, 0.13f, 0f), new Vector3(0.09f, 0.06f, 0.09f),
                Mat("BeaconLamp"), false);
            var rotor = lampGo.AddComponent<MachineSpindle>();
            rotor.localAxis = Vector3.up;
            rotor.rpm = 60f;
            rotor.visualScale = 1f;
            var lightGo = new GameObject("BeaconLight");
            lightGo.transform.SetParent(lampGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0.6f, 0f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = UnityEngine.LightType.Point;
            light.color = new Color(1f, 0.5f, 0.05f);
            light.range = 3f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;

            CreateLabel("Label_Machine", t, new Vector3(0f, 1.75f, 0.1f), "ТОКАРНИЙ ВЕРСТАТ ТВ-16", 0.07f, new Color(0.05f, 0.30f, 0.25f))
                .transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // Інтерактивність: промінь/рука наводиться на верстат → картка; тригер — закріпити картку.
            root.AddComponent<XRSimpleInteractable>();
            return root;
        }

        /// <summary>Точка телепорту перед верстатом (префаб зі Starter Assets, як у Lab2).</summary>
        private static void CreateMachineAnchor()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab2Builder.TeleportAnchorPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[Lab3] Префаб Teleport Anchor не знайдено — точку біля верстата пропущено.");
                return;
            }

            Transform parent = GameObject.Find("Teleport Anchors")?.transform;
            var anchorGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            anchorGo.name = "TeleportAnchor_Machine";
            Vector3 forward = MachinePosition - AnchorMachine;
            forward.y = 0f;
            anchorGo.transform.SetPositionAndRotation(AnchorMachine, Quaternion.LookRotation(forward.normalized, Vector3.up));

            var anchor = anchorGo.GetComponent<TeleportationAnchor>();
            anchor.interactionLayers = Lab2Builder.TeleportInteractionLayer;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
            PrefabUtility.RecordPrefabInstancePropertyModifications(anchor);
        }

        // ---------------- Інформаційні картки ----------------

        /// <summary>Спільна спливаюча картка: World Space Canvas 600×380 px × 0.001 = 0.6 × 0.38 м.</summary>
        private static InfoCard CreateInfoCard(Camera head)
        {
            var root = new GameObject("InfoCard");
            var card = root.AddComponent<InfoCard>();
            card.head = head.transform;

            Canvas canvas = Lab3Ui.CreateWorldCanvas("InfoCardCanvas", root.transform, 600f, 380f, 0.0012f, head);
            Transform c = canvas.transform;
            Lab3Ui.CreateImage("Background", c, 0f, 0f, 600f, 380f, Lab3Ui.PanelColor);
            card.accentBar = Lab3Ui.CreateImage("Accent", c, 0f, 0f, 14f, 380f, new Color(0.2f, 0.7f, 0.55f));
            card.titleText = Lab3Ui.CreateText("Title", c, "Назва", 34f, 14f, 470f, 56f, 34, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            card.descriptionText = Lab3Ui.CreateText("Description", c, "Опис", 34f, 72f, 540f, 96f, 22, Lab3Ui.MutedTextColor, TextAnchor.UpperLeft);
            card.specsText = Lab3Ui.CreateText("Specs", c, "• Характеристика: значення", 34f, 172f, 540f, 160f, 23, Lab3Ui.TextColor, TextAnchor.UpperLeft);
            card.hintText = Lab3Ui.CreateText("Hint", c, "Тригер на об'єкті — закріпити картку", 34f, 338f, 470f, 32f, 18, new Color(0.55f, 0.6f, 0.7f));
            card.closeButton = Lab3Ui.CreateButton("CloseButton", c, "X", 520f, 14f, 64f, 56f, new Color(0.45f, 0.18f, 0.18f), 30);

            card.cardRoot = canvas.gameObject;
            canvas.gameObject.SetActive(false); // спочатку прихована
            return card;
        }

        /// <summary>InfoCardTrigger на верстаті, верстаку і деталях Lab2.</summary>
        private static void AddInfoTriggers(GameObject machine, Dictionary<string, EquipmentInfo> infos, InfoCard card)
        {
            AddTrigger(machine, infos["Machine"], card, 0.25f);

            // Верстак: лише наведення (InfoOnlyInteractable), щоб Grip хапав деталі, а не верстак.
            GameObject bench = GameObject.Find("Workbench");
            if (bench != null)
            {
                if (bench.GetComponent<InfoOnlyInteractable>() == null)
                    bench.AddComponent<InfoOnlyInteractable>();
                AddTrigger(bench, infos["Workbench"], card, 0.45f);
            }
            else
            {
                Debug.LogWarning("[Lab3] Workbench не знайдено.");
            }

            foreach (string detail in new[] { "Gear", "Bolt", "Wrench", "Housing" })
            {
                GameObject go = GameObject.Find(detail);
                if (go == null || go.GetComponent<XRGrabInteractable>() == null)
                {
                    Debug.LogWarning("[Lab3] Деталь не знайдено: " + detail);
                    continue;
                }
                AddTrigger(go, infos[detail], card, 0.25f);
            }
        }

        private static void AddTrigger(GameObject go, EquipmentInfo info, InfoCard card, float height)
        {
            var trigger = go.AddComponent<InfoCardTrigger>();
            trigger.info = info;
            trigger.card = card;
            trigger.heightAboveObject = height;
        }

        // ---------------- Планшет ----------------

        /// <summary>
        /// Планшет оператора: World Space Canvas 0.5 × 0.35 м з вкладками «Налаштування», «Інструктаж», «Довідка».
        /// На корені (завжди активний) — SpatialPanel, SettingsForm, SafetyWizard; Canvas вмикається/вимикається.
        /// </summary>
        private static SpatialPanel CreateTablet(Camera head, WorkshopController workshop)
        {
            var root = new GameObject("Lab3 Tablet");
            root.transform.SetPositionAndRotation(TabletStart, Quaternion.identity);

            var panel = root.AddComponent<SpatialPanel>();
            panel.head = head.transform;
            panel.toggleAction = new InputActionProperty(CreateToggleAction());

            Canvas canvas = Lab3Ui.CreateWorldCanvas("TabletCanvas", root.transform, TabletWidth, TabletHeight, TabletScale, head);
            Transform c = canvas.transform;
            panel.panelRoot = canvas.gameObject;

            // Фон і шапка.
            Lab3Ui.CreateImage("Background", c, 0f, 0f, TabletWidth, TabletHeight, Lab3Ui.PanelColor, true);
            Lab3Ui.CreateImage("Header", c, 0f, 0f, TabletWidth, 80f, Lab3Ui.HeaderColor);
            Lab3Ui.CreateText("Title", c, "ПЛАНШЕТ ОПЕРАТОРА ЦЕХУ", 24f, 10f, 640f, 60f, 34, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            panel.followToggle = Lab3Ui.CreateToggle("FollowToggle", c, "Слідувати", 640f, 18f, 250f, 46f, true, 26);
            panel.closeButton = Lab3Ui.CreateButton("CloseButton", c, "X", 910f, 10f, 70f, 60f, new Color(0.45f, 0.18f, 0.18f), 32);

            // Вкладки.
            string[] tabNames = { "Налаштування", "Інструктаж", "Довідка" };
            panel.tabButtons = new Button[tabNames.Length];
            for (int i = 0; i < tabNames.Length; i++)
                panel.tabButtons[i] = Lab3Ui.CreateButton("Tab_" + i, c, tabNames[i], 20f + i * 245f, 92f, 230f, 58f, Lab3Ui.ButtonColor, 28);

            // Сторінки (область під вкладками: y = 165..695).
            panel.pages = new GameObject[3];
            panel.pages[0] = CreatePage("Page_Settings", c).gameObject;
            panel.pages[1] = CreatePage("Page_Wizard", c).gameObject;
            panel.pages[2] = CreatePage("Page_Help", c).gameObject;

            SettingsForm form = BuildSettingsPage(root, panel.pages[0].transform, workshop);
            BuildWizardPage(root, panel.pages[1].transform, form);
            BuildHelpPage(panel.pages[2].transform);

            panel.ShowPage(0);
            canvas.gameObject.SetActive(false); // відкривається за кнопкою меню
            return panel;
        }

        private static RectTransform CreatePage(string name, Transform canvas)
        {
            RectTransform page = Lab3Ui.CreateRect(name, canvas);
            Lab3Ui.Place(page, 0f, 165f, TabletWidth, 530f);
            return page;
        }

        /// <summary>
        /// Дія Input System «відкрити/закрити планшет». У XRI Starter Assets дії Menu немає, тому вона вбудована
        /// в компонент: кнопка Menu лівого контролера, Menu/B правого і клавіша U (запасний варіант для симулятора).
        /// </summary>
        private static InputAction CreateToggleAction()
        {
            var action = new InputAction("Toggle Tablet", InputActionType.Button);
            action.AddBinding("<XRController>{LeftHand}/{MenuButton}");
            action.AddBinding("<XRController>{RightHand}/{MenuButton}");
            action.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            action.AddBinding("<Keyboard>/u");
            return action;
        }

        private static SettingsForm BuildSettingsPage(GameObject root, Transform page, WorkshopController workshop)
        {
            var form = root.AddComponent<SettingsForm>();
            form.workshop = workshop;
            Color label = Lab3Ui.TextColor;

            Lab3Ui.CreateText("Label_Operator", page, "Ім'я оператора", 24f, 8f, 290f, 56f, 28, label);
            form.operatorInput = Lab3Ui.CreateInputField("OperatorInput", page, "Введіть ім'я...", 320f, 8f, 450f, 56f);

            form.machineToggle = Lab3Ui.CreateToggle("MachineToggle", page, "Верстат увімкнено", 24f, 80f, 460f, 52f, true);
            form.beaconToggle = Lab3Ui.CreateToggle("BeaconToggle", page, "Сигнальна лампа", 520f, 80f, 460f, 52f, false);

            Lab3Ui.CreateText("Label_Rpm", page, "Оберти шпинделя", 24f, 150f, 290f, 52f, 28, label);
            form.rpmSlider = Lab3Ui.CreateSlider("RpmSlider", page, 320f, 156f, 450f, 40f);
            form.rpmValueText = Lab3Ui.CreateText("RpmValue", page, "400 об/хв", 790f, 150f, 190f, 52f, 28, Lab3Ui.MutedTextColor);

            Lab3Ui.CreateText("Label_Light", page, "Освітлення цеху", 24f, 218f, 290f, 52f, 28, label);
            form.lightSlider = Lab3Ui.CreateSlider("LightSlider", page, 320f, 224f, 450f, 40f);
            form.lightValueText = Lab3Ui.CreateText("LightValue", page, "100 %", 790f, 218f, 190f, 52f, 28, Lab3Ui.MutedTextColor);

            Lab3Ui.CreateText("Label_Material", page, "Матеріал заготовки", 24f, 288f, 290f, 56f, 28, label);
            form.materialDropdown = Lab3Ui.CreateDropdown("MaterialDropdown", page, WorkshopSettings.MaterialNames, 320f, 288f, 450f, 56f);

            form.infoCardsToggle = Lab3Ui.CreateToggle("InfoCardsToggle", page, "Інформаційні картки над обладнанням", 24f, 362f, 900f, 52f, true);

            form.saveButton = Lab3Ui.CreateButton("SaveButton", page, "Зберегти", 24f, 442f, 220f, 66f, Lab3Ui.SaveColor, 30);
            form.resetButton = Lab3Ui.CreateButton("ResetButton", page, "Скинути", 264f, 442f, 220f, 66f, Lab3Ui.ResetColor, 30);
            form.statusText = Lab3Ui.CreateText("Status", page, "", 504f, 442f, 476f, 66f, 24, Lab3Ui.MutedTextColor);

            // Межі слайдерів і стартові значення (у грі їх перезапише SettingsForm.LoadSaved).
            WorkshopSettings d = WorkshopSettings.Defaults();
            form.rpmSlider.minValue = WorkshopSettings.MinRpm;
            form.rpmSlider.maxValue = WorkshopSettings.MaxRpm;
            form.rpmSlider.wholeNumbers = true;
            form.rpmSlider.value = d.spindleRpm;
            form.lightSlider.minValue = WorkshopSettings.MinLight;
            form.lightSlider.maxValue = WorkshopSettings.MaxLight;
            form.lightSlider.value = d.lightIntensity;
            return form;
        }

        private static void BuildWizardPage(GameObject root, Transform page, SettingsForm form)
        {
            var wizard = root.AddComponent<SafetyWizard>();
            wizard.settingsForm = form;
            wizard.steps = WizardStateMachine.CreateDefaultSafetySteps();

            wizard.progressText = Lab3Ui.CreateText("Progress", page, "Крок 1 з 5", 24f, 0f, 950f, 40f, 24, Lab3Ui.MutedTextColor);
            wizard.titleText = Lab3Ui.CreateText("StepTitle", page, "Інструктаж", 24f, 40f, 950f, 52f, 34, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            wizard.bodyText = Lab3Ui.CreateText("StepBody", page, "", 24f, 96f, 950f, 210f, 27, Lab3Ui.TextColor, TextAnchor.UpperLeft);

            wizard.optionButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                float x = 24f + (i % 2) * 482f;
                float y = 196f + (i / 2) * 84f;
                wizard.optionButtons[i] = Lab3Ui.CreateButton("Option_" + (i + 1), page, "Варіант " + (i + 1), x, y, 468f, 72f, Lab3Ui.ButtonColor, 25);
            }

            wizard.feedbackText = Lab3Ui.CreateText("Feedback", page, "", 24f, 366f, 950f, 66f, 23, new Color(1f, 0.85f, 0.45f), TextAnchor.MiddleLeft);
            wizard.backButton = Lab3Ui.CreateButton("BackButton", page, "Назад", 24f, 446f, 220f, 66f, Lab3Ui.ButtonColor, 30);
            wizard.startButton = Lab3Ui.CreateButton("StartButton", page, "Почати", 390f, 446f, 220f, 66f, Lab3Ui.SaveColor, 30);
            wizard.nextButton = Lab3Ui.CreateButton("NextButton", page, "Далі", 756f, 446f, 220f, 66f, Lab3Ui.AccentColor, 30);
            wizard.Render(); // початковий екран «Інструктаж не розпочато»
        }

        private static void BuildHelpPage(Transform page)
        {
            Lab3Ui.CreateText("HelpText", page,
                "Відкрити / закрити планшет: Menu (лівий контролер) або B; у симуляторі — M чи U.\n" +
                "Натиснути кнопку: навести промінь і натиснути Trigger, або торкнутися кнопки контролером (poke).\n" +
                "Картка обладнання: навести промінь на верстат, верстак або деталь; Trigger — закріпити.\n" +
                "«Слідувати»: панель наздоганяє погляд, якщо відвернутися більш ніж на 35°.\n" +
                "Налаштування зберігаються кнопкою «Зберегти» і відновлюються при наступному запуску.",
                24f, 8f, 950f, 500f, 26, Lab3Ui.TextColor, TextAnchor.UpperLeft);
        }

        // ---------------- Стенд з UI (далекий Canvas для променя) ----------------

        /// <summary>
        /// Стенд з Lab2 отримує World Space Canvas з підказкою і двома кнопками — щоб показати роботу
        /// дистанційного променя (Ray) на відстані кількох метрів. Кнопки підключено «як в Inspector»
        /// (persistent listeners): OnClick → SpatialPanel.OpenPage(номер сторінки).
        /// </summary>
        private static void CreateStandBoard(SpatialPanel panel, Camera head)
        {
            GameObject stand = GameObject.Find("Stand");
            if (stand == null)
            {
                Debug.LogWarning("[Lab3] Stand не знайдено — дошку пропущено.");
                return;
            }

            Transform oldLabel = stand.transform.Find("Label_Stand");
            if (oldLabel != null)
                oldLabel.gameObject.SetActive(false); // текст Lab2 замінює Canvas

            Canvas canvas = Lab3Ui.CreateWorldCanvas("StandBoardCanvas", stand.transform, 1500f, 1000f, 0.001f, head);
            canvas.transform.localPosition = new Vector3(0f, 1.75f, -0.05f);
            Transform c = canvas.transform;

            Lab3Ui.CreateImage("Background", c, 0f, 0f, 1500f, 1000f, Lab3Ui.PanelColor, true);
            Lab3Ui.CreateText("Title", c, "ЛАБОРАТОРНА 3 — ПРОСТОРОВИЙ UI", 50f, 30f, 1400f, 90f, 60, Lab3Ui.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            Lab3Ui.CreateText("Body", c,
                "• Menu на лівому контролері (симулятор: M або U) — планшет оператора\n" +
                "• Промінь + Trigger або дотик контролером (poke) — натиснути кнопку\n" +
                "• Наведіть промінь на верстат, верстак чи деталь — з'явиться картка\n" +
                "• Пройдіть інструктаж з охорони праці перед роботою на верстаті",
                50f, 140f, 1400f, 420f, 42, Lab3Ui.MutedTextColor, TextAnchor.UpperLeft);

            Button settings = Lab3Ui.CreateButton("OpenSettingsButton", c, "Відкрити планшет", 50f, 640f, 650f, 140f, Lab3Ui.AccentColor, 48);
            Button wizard = Lab3Ui.CreateButton("OpenWizardButton", c, "Пройти інструктаж", 800f, 640f, 650f, 140f, Lab3Ui.SaveColor, 48);
            UnityEventTools.AddIntPersistentListener(settings.onClick, panel.OpenPage, 0);
            UnityEventTools.AddIntPersistentListener(wizard.onClick, panel.OpenPage, 1);

            Lab3Ui.CreateText("Footer", c, "Цю дошку натискають променем здалеку (Ray), планшет — променем або пальцем (Poke)",
                50f, 860f, 1400f, 80f, 32, new Color(0.55f, 0.6f, 0.7f));
        }

        // =====================================================================
        // Допоміжні методи
        // =====================================================================

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale,
            Material material, bool keepCollider = true, Vector3? localEuler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            if (localEuler.HasValue)
                go.transform.localRotation = Quaternion.Euler(localEuler.Value);
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>3D-текст (TextMesh), як у Lab2.</summary>
        private static TextMesh CreateLabel(string name, Transform parent, Vector3 localPosition, string text, float lineHeight, Color? color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = lineHeight * 10f / mesh.fontSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color ?? new Color(0.08f, 0.10f, 0.20f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
            return mesh;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
