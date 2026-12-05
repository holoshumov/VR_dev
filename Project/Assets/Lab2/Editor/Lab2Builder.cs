using System.Collections.Generic;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace Lab2.EditorTools
{
    /// <summary>
    /// Автоматична збірка лабораторної роботи №2 (VR-сцена цеху):
    /// налаштування XR -> матеріали -> сцена (цех, XR Origin, телепортація, вінʼєтка, деталі, сокет) -> Build Settings.
    /// Запуск: меню "Lab2/Build All" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab2.EditorTools.Lab2Builder.BuildAll -quit
    /// Метод ідемпотентний: повторний запуск перезаписує сцену і матеріали.
    /// </summary>
    public static class Lab2Builder
    {
        // ---------- Шляхи ----------
        public const string RootFolder = "Assets/Lab2";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string ScenesFolder = RootFolder + "/Scenes";
        public const string ScenePath = ScenesFolder + "/Lab2_VR.unity";

        // Матеріали й префаби з лабораторної 1 (перевикористовуємо).
        public const string Lab1MaterialsFolder = "Assets/Lab1/Materials";
        public const string Lab1ScenePath = "Assets/Lab1/Scenes/Lab1_Workshop.unity";
        public const string Lab1CratePrefabPath = "Assets/Lab1/Prefabs/Crate.prefab";

        // Starter Assets з XR Interaction Toolkit (імпортовано в Assets/Samples).
        public const string StarterAssetsFolder = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets";
        public const string XROriginPrefabPath = StarterAssetsFolder + "/Prefabs/XR Origin (XR Rig).prefab";
        public const string VignettePrefabPath = StarterAssetsFolder + "/TunnelingVignette/TunnelingVignette.prefab";
        public const string TeleportAnchorPrefabPath = StarterAssetsFolder + "/DemoSceneAssets/Prefabs/Teleport/Teleport Anchor.prefab";

        // ---------- Розкладка сцени (метри) ----------
        public const float RoomSize = 14f;       // цех 14 x 14 м
        public const float WallHeight = 3f;
        public const float WallThickness = 0.3f;

        /// <summary>Шар взаємодії XRI «Teleport» (№31) — на нього націлений Teleport Interactor зі Starter Assets.</summary>
        public const int TeleportInteractionLayer = 1 << 31;
        /// <summary>Шар взаємодії «Default» (№0) — на нього націлені руки (Near-Far Interactor).</summary>
        public const int DefaultInteractionLayer = 1;

        public static readonly Vector3 RigStart = new Vector3(0f, 0f, -4f);
        public static readonly Vector3 WorkbenchPosition = new Vector3(-2.5f, 0f, 3f);
        public static readonly Vector3 StandPosition = new Vector3(2.8f, 0f, 3.5f);
        public const float WorkbenchTopY = 0.975f;  // верх стільниці
        public const float SnapZoneOffsetX = 0.95f; // сокет — на правому краю верстака

        public static readonly Vector3 AnchorWorkbench = new Vector3(-2.5f, 0f, 1.9f);
        public static readonly Vector3 AnchorStand = new Vector3(2.8f, 0f, 2.3f);
        public static readonly Vector3 AnchorEntrance = new Vector3(0f, 0f, -5.5f);

        /// <summary>Світова позиція сокета (центр плитки-індикатора на стільниці).</summary>
        public static Vector3 SnapZonePosition => new Vector3(WorkbenchPosition.x + SnapZoneOffsetX, WorkbenchTopY, WorkbenchPosition.z);

        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Lab2/Build All")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[Lab2] Збірку скасовано користувачем.");
                return;
            }

            Debug.Log("[Lab2] Початок збірки лабораторної роботи №2...");

            CheckRequiredAssets();
            Lab2XRSetup.Configure();
            EnsureFolder(MaterialsFolder);
            EnsureFolder(ScenesFolder);
            LoadMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildScene(scene);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("[Lab2] Не вдалося зберегти сцену " + ScenePath);
            Debug.Log("[Lab2] Сцену збережено: " + ScenePath);

            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Lab2] Збірку завершено успішно.");
        }

        /// <summary>Перевіряє, що семпли XRI імпортовано (без них сцену не зібрати).</summary>
        private static void CheckRequiredAssets()
        {
            string[] required = { XROriginPrefabPath, VignettePrefabPath, TeleportAnchorPrefabPath, Lab2XRSetup.SimulatorPrefabPath };
            foreach (string path in required)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    throw new FileNotFoundException("[Lab2] Не знайдено ассет (імпортуйте семпли XR Interaction Toolkit 3.3.2): " + path);
            }
        }

        /// <summary>Lab1 і Lab2 у Build Settings (Lab1 лишається першою).</summary>
        private static void UpdateBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(Lab1ScenePath))
                scenes.Add(new EditorBuildSettingsScene(Lab1ScenePath, true));
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Lab2] Build Settings оновлено: " + scenes.Count + " сцен(и).");
        }

        // =====================================================================
        // Матеріали
        // =====================================================================

        private static void LoadMaterials()
        {
            Materials.Clear();

            // З лабораторної 1.
            foreach (string name in new[] { "Floor", "Wall", "Wood", "Metal", "Collectible", "Obstacle" })
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(Lab1MaterialsFolder + "/" + name + ".mat");
                if (mat == null)
                    throw new FileNotFoundException("[Lab2] Немає матеріалу з Lab1 (запустіть Lab1Builder.BuildAll): " + name);
                Materials[name] = mat;
            }

            // Власні матеріали лабораторної 2.
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null)
                throw new System.InvalidOperationException("[Lab2] Шейдер не знайдено: " + LitShaderName);

            CreateMaterial(lit, "SnapIndicator", new Color(1.00f, 0.80f, 0.10f), 0f, 0.4f);
            CreateMaterial(lit, "Bolt", new Color(0.35f, 0.45f, 0.60f), 0.9f, 0.7f);
            CreateMaterial(lit, "Wrench", new Color(0.80f, 0.15f, 0.12f), 0.3f, 0.5f);
            CreateMaterial(lit, "Housing", new Color(0.15f, 0.55f, 0.35f), 0.1f, 0.4f);
        }

        /// <summary>Створює або оновлює матеріал «на місці» (GUID не змінюється).</summary>
        private static void CreateMaterial(Shader shader, string name, Color color, float metallic, float smoothness)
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
        }

        private static Material Mat(string name)
        {
            if (!Materials.TryGetValue(name, out Material mat) || mat == null)
                throw new KeyNotFoundException("[Lab2] Матеріал не завантажено: " + name);
            return mat;
        }

        // =====================================================================
        // Сцена
        // =====================================================================

        private static void BuildScene(Scene scene)
        {
            SetupEnvironment();
            CreateLights();
            GameObject floor = CreateRoom();
            CreateWorkbench();
            CreateStand();
            CreateCrates();

            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
            CreateEventSystem();

            XROrigin origin = CreateXROrigin();
            AddTunnelingVignette(origin);

            CreateTeleportation(floor);
            CreateGrabbables();
            CreateSnapZone();

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Lab2] Об'єкти сцени створено.");
        }

        private static void SetupEnvironment()
        {
            Material skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            if (skybox != null)
                RenderSettings.skybox = skybox;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.60f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.40f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.20f, 0.20f);
            RenderSettings.fog = false;
        }

        private static void CreateLights()
        {
            var sunGo = new GameObject("Directional Light");
            sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = UnityEngine.LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            CreatePointLight("Point Light (Workbench)", new Vector3(-2.5f, 2.7f, 2.2f), new Color(1f, 0.85f, 0.6f));
            CreatePointLight("Point Light (Hall)", new Vector3(2f, 2.7f, -2f), new Color(0.85f, 0.9f, 1f));
        }

        private static void CreatePointLight(string name, Vector3 position, Color color)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = UnityEngine.LightType.Point;
            light.color = color;
            light.range = 10f;
            light.intensity = 2f;
            light.shadows = LightShadows.None;
        }

        /// <summary>Підлога 14x14 і чотири стіни. Повертає підлогу (на неї вішаємо Teleportation Area).</summary>
        private static GameObject CreateRoom()
        {
            var room = new GameObject("Workshop").transform;
            float half = RoomSize / 2f;
            float wallY = WallHeight / 2f;
            float wallOffset = half + WallThickness / 2f;
            float fullLength = RoomSize + WallThickness * 2f;

            // Верхня грань підлоги — на y = 0.
            GameObject floor = CreatePart(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.1f, 0f),
                new Vector3(RoomSize, 0.2f, RoomSize), Mat("Floor"));

            Material wall = Mat("Wall");
            CreatePart(PrimitiveType.Cube, "Wall_North", room, new Vector3(0f, wallY, wallOffset), new Vector3(fullLength, WallHeight, WallThickness), wall);
            CreatePart(PrimitiveType.Cube, "Wall_South", room, new Vector3(0f, wallY, -wallOffset), new Vector3(fullLength, WallHeight, WallThickness), wall);
            CreatePart(PrimitiveType.Cube, "Wall_East", room, new Vector3(wallOffset, wallY, 0f), new Vector3(WallThickness, WallHeight, RoomSize), wall);
            CreatePart(PrimitiveType.Cube, "Wall_West", room, new Vector3(-wallOffset, wallY, 0f), new Vector3(WallThickness, WallHeight, RoomSize), wall);
            return floor;
        }

        /// <summary>Верстак (як у Lab1): стільниця 3 x 1.2 м на висоті ~1 м, полиця, ніжки.</summary>
        private static void CreateWorkbench()
        {
            var bench = new GameObject("Workbench").transform;
            bench.position = WorkbenchPosition;

            Material wood = Mat("Wood");
            Material metal = Mat("Metal");

            CreatePart(PrimitiveType.Cube, "Top", bench, new Vector3(0f, 0.9f, 0f), new Vector3(3f, 0.15f, 1.2f), wood);
            CreatePart(PrimitiveType.Cube, "Shelf", bench, new Vector3(0f, 0.25f, 0f), new Vector3(2.8f, 0.06f, 1.0f), wood);

            Vector3 legScale = new Vector3(0.12f, 0.83f, 0.12f);
            CreatePart(PrimitiveType.Cube, "Leg_1", bench, new Vector3(-1.4f, 0.415f, -0.5f), legScale, metal);
            CreatePart(PrimitiveType.Cube, "Leg_2", bench, new Vector3(1.4f, 0.415f, -0.5f), legScale, metal);
            CreatePart(PrimitiveType.Cube, "Leg_3", bench, new Vector3(-1.4f, 0.415f, 0.5f), legScale, metal);
            CreatePart(PrimitiveType.Cube, "Leg_4", bench, new Vector3(1.4f, 0.415f, 0.5f), legScale, metal);

            CreateLabel("Label_Workbench", bench, new Vector3(0f, 1.75f, 0.55f),
                "ВЕРСТАК\nвізьміть деталь і поставте в жовту зону", 0.08f);
        }

        /// <summary>Стенд з панеллю-підказкою (керування).</summary>
        private static void CreateStand()
        {
            var stand = new GameObject("Stand").transform;
            stand.position = StandPosition;

            CreatePart(PrimitiveType.Cube, "Base", stand, new Vector3(0f, 0.05f, 0f), new Vector3(1.6f, 0.1f, 1.0f), Mat("Metal"));
            CreatePart(PrimitiveType.Cylinder, "Post", stand, new Vector3(0f, 0.65f, 0f), new Vector3(0.15f, 0.6f, 0.15f), Mat("Metal"));
            CreatePart(PrimitiveType.Cube, "Panel", stand, new Vector3(0f, 1.75f, 0f), new Vector3(1.6f, 1.1f, 0.08f), Mat("Wood"));

            CreateLabel("Label_Stand", stand, new Vector3(0f, 1.75f, -0.05f),
                "ЛАБОРАТОРНА 2 — VR\n\nЛівий стік: рух\nПравий стік: поворот / телепорт\nGrip: взяти деталь\nВідпустити Grip у русі: кинути", 0.07f, Color.white);
        }

        /// <summary>Кілька ящиків-перешкод — екземпляри префаба Crate з лабораторної 1.</summary>
        private static void CreateCrates()
        {
            var cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab1CratePrefabPath);
            if (cratePrefab == null)
            {
                Debug.LogWarning("[Lab2] Префаб Crate з Lab1 не знайдено — ящики пропущено.");
                return;
            }

            var parent = new GameObject("Crates").transform;
            Vector3[] positions = { new Vector3(5.5f, 0.5f, -5.5f), new Vector3(-5.5f, 0.5f, -4.5f), new Vector3(5.6f, 0.5f, 5.6f) };
            for (int i = 0; i < positions.Length; i++)
            {
                var crate = (GameObject)PrefabUtility.InstantiatePrefab(cratePrefab, parent);
                crate.name = "Crate_" + (i + 1);
                crate.transform.position = positions[i];
                crate.transform.rotation = Quaternion.Euler(0f, i * 23f, 0f);
            }
        }

        /// <summary>EventSystem з XRUIInputModule — щоб XR-промені могли працювати з UI (знадобиться в Lab3).</summary>
        private static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<XRUIInputModule>();
        }

        // =====================================================================
        // XR Origin і вінʼєтка
        // =====================================================================

        /// <summary>
        /// XR Origin (XR Rig) зі Starter Assets: камера з відстеженням голови (TrackedPoseDriver),
        /// два контролери з Near-Far (взяти) і Teleport інтеракторами, локомоція (рух, поворот, телепорт, гравітація).
        /// </summary>
        private static XROrigin CreateXROrigin()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefabPath);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rig.transform.SetPositionAndRotation(RigStart, Quaternion.identity);

            XROrigin origin = rig.GetComponent<XROrigin>();
            if (origin == null || origin.Camera == null)
                throw new MissingComponentException("[Lab2] У префабі XR Origin немає XROrigin або камери");
            return origin;
        }

        /// <summary>
        /// Comfort / Tunneling Vignette: під час руху, повороту й телепорту затемнює периферію зору,
        /// що зменшує заколисування (motion sickness). Префаб кріпиться до камери-голови.
        /// </summary>
        private static void AddTunnelingVignette(XROrigin origin)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VignettePrefabPath);
            var vignette = (GameObject)PrefabUtility.InstantiatePrefab(prefab, origin.Camera.transform);
            vignette.transform.localPosition = Vector3.zero;
            vignette.transform.localRotation = Quaternion.identity;

            var controller = vignette.GetComponent<TunnelingVignetteController>();
            if (controller == null)
                throw new MissingComponentException("[Lab2] У префабі TunnelingVignette немає TunnelingVignetteController");

            // Кожен провайдер локомоції (рух, поворот, телепорт, ...) вмикає віньєтку, поки працює.
            // Гравітацію і стрибок пропускаємо (як у демосцені XRI): це не «штучний» рух, який викликає заколисування.
            var providers = new List<LocomotionVignetteProvider>();
            foreach (LocomotionProvider locomotion in origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                if (locomotion is GravityProvider || locomotion is JumpProvider)
                    continue;

                providers.Add(new LocomotionVignetteProvider { locomotionProvider = locomotion, enabled = true });
                Debug.Log("[Lab2] Віньєтка реагує на: " + locomotion.GetType().Name + " (" + locomotion.name + ")");
            }
            controller.locomotionVignetteProviders = providers;

            // Змінили компонент усередині екземпляра префаба — фіксуємо це як override, інакше зміни не збережуться.
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        }

        // =====================================================================
        // Телепортація
        // =====================================================================

        /// <summary>
        /// Teleportation Area — уся підлога (можна телепортуватися в будь-яку точку),
        /// Teleportation Anchor — фіксовані точки біля верстака, стенда та входу (ставлять і повертають гравця).
        /// </summary>
        private static void CreateTeleportation(GameObject floor)
        {
            var area = floor.AddComponent<TeleportationArea>();
            area.interactionLayers = TeleportInteractionLayer; // лише телепорт-промінь бачить підлогу як ціль

            var anchorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TeleportAnchorPrefabPath);
            var parent = new GameObject("Teleport Anchors").transform;
            CreateAnchor(anchorPrefab, parent, "TeleportAnchor_Workbench", AnchorWorkbench, WorkbenchPosition);
            CreateAnchor(anchorPrefab, parent, "TeleportAnchor_Stand", AnchorStand, StandPosition);
            CreateAnchor(anchorPrefab, parent, "TeleportAnchor_Entrance", AnchorEntrance, new Vector3(0f, 0f, 3f));
        }

        /// <summary>Точка телепорту, повернута «обличчям» до цілі (після телепорту гравець дивиться на неї).</summary>
        private static void CreateAnchor(GameObject prefab, Transform parent, string name, Vector3 position, Vector3 lookAt)
        {
            var anchorGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            anchorGo.name = name;
            Vector3 forward = lookAt - position;
            forward.y = 0f;
            anchorGo.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward.normalized, Vector3.up));

            var anchor = anchorGo.GetComponent<TeleportationAnchor>();
            if (anchor == null)
                throw new MissingComponentException("[Lab2] У префабі Teleport Anchor немає TeleportationAnchor");
            anchor.interactionLayers = TeleportInteractionLayer;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
            PrefabUtility.RecordPrefabInstancePropertyModifications(anchor);
        }

        // =====================================================================
        // Деталі, які можна брати
        // =====================================================================

        private static void CreateGrabbables()
        {
            var parent = new GameObject("Grabbables").transform;
            Vector3 bench = WorkbenchPosition;
            float top = WorkbenchTopY + 0.005f; // трохи над стільницею, щоб деталь «сіла» під дією гравітації

            // 1. Шестерня (лежить пласко) — основна деталь для сокета.
            GameObject gear = CreateGrabbableRoot("Gear", parent, new Vector3(bench.x - 1.05f, top + 0.02f, bench.z - 0.15f), 0.4f);
            Material gold = Mat("Collectible");
            CreateCylinderPart("Disk", gear.transform, Vector3.zero, new Vector3(0.16f, 0.02f, 0.16f), gold);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                Vector3 pos = Quaternion.Euler(0f, angle, 0f) * new Vector3(0.09f, 0f, 0f);
                CreatePart(PrimitiveType.Cube, "Tooth_" + (i + 1), gear.transform, pos, new Vector3(0.035f, 0.035f, 0.03f), gold,
                    false, new Vector3(0f, angle, 0f));
            }
            FinishGrabbable(gear);

            // 2. Болт: стрижень + головка (лежить на боці).
            GameObject bolt = CreateGrabbableRoot("Bolt", parent, new Vector3(bench.x - 0.6f, top + 0.025f, bench.z - 0.2f), 0.2f);
            Material steel = Mat("Bolt");
            CreateCylinderPart("Shaft", bolt.transform, Vector3.zero, new Vector3(0.03f, 0.06f, 0.03f), steel, new Vector3(0f, 0f, 90f));
            CreateCylinderPart("Head", bolt.transform, new Vector3(0.065f, 0f, 0f), new Vector3(0.05f, 0.01f, 0.05f), steel, new Vector3(0f, 0f, 90f));
            FinishGrabbable(bolt);

            // 3. Гайковий ключ: ручка + головка.
            GameObject wrench = CreateGrabbableRoot("Wrench", parent, new Vector3(bench.x - 0.1f, top + 0.01f, bench.z - 0.1f), 0.3f);
            Material red = Mat("Wrench");
            CreatePart(PrimitiveType.Cube, "Handle", wrench.transform, Vector3.zero, new Vector3(0.24f, 0.02f, 0.035f), red);
            CreatePart(PrimitiveType.Cube, "Jaw", wrench.transform, new Vector3(0.14f, 0f, 0f), new Vector3(0.05f, 0.02f, 0.08f), red);
            FinishGrabbable(wrench);

            // 4. Корпус (кубик 12 см).
            GameObject housing = CreateGrabbableRoot("Housing", parent, new Vector3(bench.x + 0.35f, top + 0.06f, bench.z - 0.1f), 0.5f);
            CreatePart(PrimitiveType.Cube, "Body", housing.transform, Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), Mat("Housing"));
            FinishGrabbable(housing);
        }

        /// <summary>Корінь деталі: Rigidbody (фізика) — сам XRGrabInteractable додається в FinishGrabbable після колайдерів.</summary>
        private static GameObject CreateGrabbableRoot(string name, Transform parent, Vector3 position, float mass)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;                   // плавний рух у руці
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // кинута деталь не пролітає крізь стіни
            return go;
        }

        /// <summary>
        /// XRGrabInteractable: деталь можна взяти контролером, тримати й кинути.
        /// VelocityTracking — деталь рухається за рукою через фізику (зіштовхується з іншими предметами),
        /// throwOnDetach — після відпускання зберігає швидкість руки (кидок).
        /// </summary>
        private static void FinishGrabbable(GameObject go)
        {
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = DefaultInteractionLayer;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = true;
            grab.useDynamicAttach = true; // береться там, де торкнулися, а не за центр

            go.AddComponent<GrabHighlight>();
            go.AddComponent<ReturnToStart>();
        }

        // =====================================================================
        // Сокет (Snap Zone)
        // =====================================================================

        /// <summary>
        /// Зона точного розміщення на верстаку: XRSocketInteractor з тригером-сферою.
        /// Деталь, яку відпустили в тригері, «примагнічується» до AttachPoint і фіксується.
        /// SnapZoneFeedback фарбує плитку: жовта — порожньо, синя — деталь поруч, зелена — встановлено.
        /// </summary>
        private static void CreateSnapZone()
        {
            var zone = new GameObject("SnapZone");
            zone.transform.position = SnapZonePosition;

            GameObject indicator = CreateCylinderPart("Indicator", zone.transform, new Vector3(0f, 0.004f, 0f),
                new Vector3(0.24f, 0.004f, 0.24f), Mat("SnapIndicator"), null, false);

            var attach = new GameObject("AttachPoint").transform;
            attach.SetParent(zone.transform, false);
            attach.localPosition = new Vector3(0f, 0.03f, 0f); // половина товщини шестерні над плиткою

            var trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.12f;
            trigger.center = new Vector3(0f, 0.08f, 0f);

            var socket = zone.AddComponent<XRSocketInteractor>();
            socket.attachTransform = attach;
            socket.interactionLayers = DefaultInteractionLayer;
            socket.showInteractableHoverMeshes = true; // напівпрозорий «привид» деталі, поки її тримають над зоною

            var feedback = zone.AddComponent<SnapZoneFeedback>();
            feedback.socket = socket;
            feedback.indicator = indicator.GetComponent<Renderer>();

            CreateLabel("Label_SnapZone", zone.transform, new Vector3(0f, 0.35f, 0.3f), "ЗОНА ВСТАНОВЛЕННЯ", 0.04f);
        }

        // =====================================================================
        // Допоміжні методи
        // =====================================================================

        /// <summary>Примітив з ім'ям, батьком, локальною позицією/масштабом і матеріалом; keepCollider = false прибирає колайдер.</summary>
        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent,
            Vector3 localPosition, Vector3 localScale, Material material,
            bool keepCollider = true, Vector3? localEuler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null)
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

        /// <summary>
        /// Циліндр з опуклим MeshCollider замість стандартного CapsuleCollider
        /// (капсула для пласкої шестерні була б кулею і котилася б).
        /// </summary>
        private static GameObject CreateCylinderPart(string name, Transform parent, Vector3 localPosition, Vector3 localScale,
            Material material, Vector3? localEuler = null, bool withCollider = true)
        {
            GameObject go = CreatePart(PrimitiveType.Cylinder, name, parent, localPosition, localScale, material, false, localEuler);
            if (withCollider)
            {
                var mesh = go.AddComponent<MeshCollider>();
                mesh.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                mesh.convex = true; // опуклий меш-колайдер дозволений для Rigidbody
            }
            return go;
        }

        /// <summary>Об'ємний 3D-текст (TextMesh) — підписи в сцені без Canvas.</summary>
        private static void CreateLabel(string name, Transform parent, Vector3 localPosition, string text, float lineHeight, Color? color = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            // Висота рядка TextMesh у метрах приблизно дорівнює characterSize * fontSize / 10.
            mesh.characterSize = lineHeight * 10f / mesh.fontSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color ?? new Color(0.08f, 0.10f, 0.20f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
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
