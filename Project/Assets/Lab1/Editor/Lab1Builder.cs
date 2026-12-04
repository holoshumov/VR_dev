using System.Collections.Generic;
using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lab1.EditorTools
{
    /// <summary>
    /// Автоматична збірка лабораторної роботи №1:
    /// теги -> матеріали -> префаби -> сцена "Цех" -> Build Settings.
    /// Запуск: меню "Lab1/Build All" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab1.EditorTools.Lab1Builder.BuildAll -quit
    /// Метод ідемпотентний: повторний запуск перезаписує всі згенеровані ассети.
    /// </summary>
    public static class Lab1Builder
    {
        // ---------- Шляхи до ассетів (див. CONTRACT.md) ----------
        public const string RootFolder = "Assets/Lab1";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string PrefabsFolder = RootFolder + "/Prefabs";
        public const string ScenesFolder = RootFolder + "/Scenes";

        public const string ScenePath = ScenesFolder + "/Lab1_Workshop.unity";
        public const string DetailPrefabPath = PrefabsFolder + "/Detail.prefab";
        public const string CratePrefabPath = PrefabsFolder + "/Crate.prefab";

        // ---------- Параметри розкладки сцени ----------
        public const float WorkshopSize = 20f;      // цех 20 x 20 м
        public const float WallHeight = 3f;         // висота стін
        public const float WallThickness = 0.3f;

        public static readonly Vector3 PlayerStart = new Vector3(0f, 1f, -4f);
        // Камера високо і недалеко позаду: так стіни цеху (3 м) не закривають гравця навіть біля краю.
        public static readonly Vector3 FollowOffset = new Vector3(0f, 9f, -5f);
        public static readonly Vector3 WorkbenchPosition = new Vector3(-4f, 0f, 8f);
        public static readonly Vector3 StandPosition = new Vector3(-0.5f, 0f, 8.5f);
        public static readonly Vector3 HazardPosition = new Vector3(5f, 0.05f, 3f);

        /// <summary>Висота верхньої площини стільниці верстака (для скріншотів).</summary>
        public const float WorkbenchTopY = 0.975f;

        private const string LitShaderName = "Universal Render Pipeline/Lit";

        // Створені матеріали (ключ — ім'я файлу без розширення).
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Lab1/Build All")]
        public static void BuildAll()
        {
            // В інтерактивному режимі даємо користувачу зберегти відкриту сцену перед заміною.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[Lab1] Збірку скасовано користувачем.");
                return;
            }

            Debug.Log("[Lab1] Початок збірки лабораторної роботи №1...");

            EnsureTags();
            EnsureFolders();
            CreateMaterials();

            // Нова порожня сцена: у ній тимчасово будуємо префаби, а потім — сам цех.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject detailPrefab = CreateDetailPrefab();
            GameObject cratePrefab = CreateCratePrefab();

            BuildScene(scene, detailPrefab, cratePrefab);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("[Lab1] Не вдалося зберегти сцену " + ScenePath);
            Debug.Log("[Lab1] Сцену збережено: " + ScenePath);

            // Сцена цеху — єдина (і отже перша) у Build Settings.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[Lab1] Build Settings оновлено.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Lab1] Збірку завершено успішно.");
        }

        // =====================================================================
        // 1. Теги
        // =====================================================================

        /// <summary>Додає теги Collectible, Hazard, Obstacle у TagManager (Player — вбудований).</summary>
        private static void EnsureTags()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
                throw new FileNotFoundException("[Lab1] Не знайдено ProjectSettings/TagManager.asset");

            var tagManager = new SerializedObject(assets[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");
            if (tagsProp == null)
                throw new System.InvalidOperationException("[Lab1] У TagManager немає властивості 'tags'");

            string[] required = { Tags.Collectible, Tags.Hazard, Tags.Obstacle };
            foreach (string tag in required)
            {
                bool exists = false;
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    // Додаємо новий елемент у кінець масиву тегів.
                    tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
                    tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tag;
                    Debug.Log("[Lab1] Додано тег: " + tag);
                }
            }

            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // 2. Папки
        // =====================================================================

        private static void EnsureFolders()
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(ScenesFolder);
        }

        /// <summary>Створює папку (і всі батьківські) через AssetDatabase.CreateFolder.</summary>
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, name);
            Debug.Log("[Lab1] Створено папку: " + path);
        }

        // =====================================================================
        // 3. Матеріали (URP Lit)
        // =====================================================================

        private static void CreateMaterials()
        {
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null)
                throw new System.InvalidOperationException("[Lab1] Шейдер не знайдено: " + LitShaderName + " (чи встановлено URP?)");

            Materials.Clear();
            CreateMaterial(lit, "Floor", new Color(0.45f, 0.45f, 0.47f), 0f, 0.2f);
            CreateMaterial(lit, "Wall", new Color(0.78f, 0.76f, 0.70f), 0f, 0.1f);
            CreateMaterial(lit, "Wood", new Color(0.55f, 0.35f, 0.18f), 0f, 0.25f);
            CreateMaterial(lit, "Metal", new Color(0.62f, 0.64f, 0.68f), 0.8f, 0.6f);
            CreateMaterial(lit, "Player", new Color(0.15f, 0.45f, 0.90f), 0f, 0.5f);
            CreateMaterial(lit, "Collectible", new Color(1.00f, 0.80f, 0.15f), 0.6f, 0.7f);
            CreateMaterial(lit, "Hazard", new Color(0.90f, 0.10f, 0.10f), 0f, 0.3f);
            CreateMaterial(lit, "Obstacle", new Color(0.80f, 0.55f, 0.25f), 0f, 0.2f);
        }

        /// <summary>
        /// Створює або оновлює матеріал. Існуючий файл оновлюється «на місці»,
        /// щоб не змінювався його GUID (посилання з префабів не ламаються).
        /// </summary>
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

            mat.SetColor("_BaseColor", color); // основний колір у URP Lit
            mat.color = color;                 // дублюємо для сумісності
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);

            Materials[name] = mat;
            Debug.Log("[Lab1] Матеріал: " + path);
        }

        private static Material Mat(string name)
        {
            if (!Materials.TryGetValue(name, out Material mat) || mat == null)
                throw new KeyNotFoundException("[Lab1] Матеріал не створено: " + name);
            return mat;
        }

        // =====================================================================
        // 4. Префаби
        // =====================================================================

        /// <summary>
        /// Деталь (те, що збирає гравець): вертикальний диск-циліндр із «зубами»-кубами.
        /// Тег Collectible, SphereCollider-тригер, компоненти Collectible та Rotator (обертання + погойдування).
        /// </summary>
        private static GameObject CreateDetailPrefab()
        {
            var root = new GameObject("Detail");
            root.tag = Tags.Collectible;

            var trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true; // гравець проходить крізь деталь і «підбирає» її
            trigger.radius = 0.45f;

            var collectible = root.AddComponent<Collectible>();
            collectible.value = 1;

            var rotator = root.AddComponent<Rotator>();
            rotator.axis = Vector3.up;
            rotator.degreesPerSecond = 120f;
            rotator.bobAmplitude = 0.15f;
            rotator.bobFrequency = 1.5f;

            // Візуальна частина повернута на 90° по X, щоб диск стояв «монеткою».
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Material gold = Mat("Collectible");
            CreatePart(PrimitiveType.Cylinder, "Disk", body.transform, Vector3.zero, new Vector3(0.6f, 0.08f, 0.6f), gold, false);
            // Чотири «зуби» по колу диска.
            CreatePart(PrimitiveType.Cube, "Tooth_1", body.transform, new Vector3(0.35f, 0f, 0f), new Vector3(0.15f, 0.12f, 0.15f), gold, false);
            CreatePart(PrimitiveType.Cube, "Tooth_2", body.transform, new Vector3(-0.35f, 0f, 0f), new Vector3(0.15f, 0.12f, 0.15f), gold, false);
            CreatePart(PrimitiveType.Cube, "Tooth_3", body.transform, new Vector3(0f, 0f, 0.35f), new Vector3(0.15f, 0.12f, 0.15f), gold, false);
            CreatePart(PrimitiveType.Cube, "Tooth_4", body.transform, new Vector3(0f, 0f, -0.35f), new Vector3(0.15f, 0.12f, 0.15f), gold, false);

            return SavePrefab(root, DetailPrefabPath);
        }

        /// <summary>Ящик-перешкода: куб з BoxCollider, Rigidbody (маса 2), ObstacleReaction, тег Obstacle.</summary>
        private static GameObject CreateCratePrefab()
        {
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube); // уже має BoxCollider
            crate.name = "Crate";
            crate.tag = Tags.Obstacle;
            crate.GetComponent<Renderer>().sharedMaterial = Mat("Obstacle");

            var rb = crate.AddComponent<Rigidbody>();
            rb.mass = 2f;

            var reaction = crate.AddComponent<ObstacleReaction>();
            reaction.hitColor = Color.red;
            reaction.flashTime = 0.3f;

            return SavePrefab(crate, CratePrefabPath);
        }

        /// <summary>Зберігає тимчасовий об'єкт як префаб і знищує його зі сцени.</summary>
        private static GameObject SavePrefab(GameObject temp, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path, out bool success);
            Object.DestroyImmediate(temp);
            if (!success || prefab == null)
                throw new IOException("[Lab1] Не вдалося зберегти префаб " + path);

            Debug.Log("[Lab1] Префаб: " + path);
            return prefab;
        }

        // =====================================================================
        // 5. Сцена «Цех»
        // =====================================================================

        private static void BuildScene(Scene scene, GameObject detailPrefab, GameObject cratePrefab)
        {
            SetupEnvironment();
            CreateLights();
            CreateWorkshop();
            CreateWorkbench();
            CreateStand();
            CreateCrates(cratePrefab);
            CreateHazard();
            GameObject player = CreatePlayer();
            CreateGameManager();
            CreateSpawner(detailPrefab);
            CreateCameras(player.transform);
            CreateUI();

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Lab1] Об'єкти сцени створено.");
        }

        /// <summary>Небо, навколишнє освітлення (Trilight — не потребує запікання), без туману.</summary>
        private static void SetupEnvironment()
        {
            Material skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            if (skybox != null)
                RenderSettings.skybox = skybox;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.60f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.40f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.20f, 0.20f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
        }

        /// <summary>Directional Light (сонце крізь дах) + дві теплі Point Light над робочими зонами.</summary>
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

            CreatePointLight("Point Light (Workbench)", new Vector3(-2.5f, 2.8f, 6.5f), new Color(1f, 0.85f, 0.6f));
            CreatePointLight("Point Light (Hall)", new Vector3(4f, 2.8f, -3f), new Color(0.85f, 0.9f, 1f));
        }

        private static void CreatePointLight(string name, Vector3 position, Color color)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = UnityEngine.LightType.Point;
            light.color = color;
            light.range = 12f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;
        }

        /// <summary>Підлога 20x20 і чотири стіни висотою 3 м.</summary>
        private static void CreateWorkshop()
        {
            var workshop = new GameObject("Workshop").transform;
            float half = WorkshopSize / 2f;
            float wallY = WallHeight / 2f;
            float wallOffset = half + WallThickness / 2f;
            float fullLength = WorkshopSize + WallThickness * 2f;

            // Підлога — тонкий куб (а не Plane), верхня грань на y = 0.
            CreatePart(PrimitiveType.Cube, "Floor", workshop, new Vector3(0f, -0.1f, 0f), new Vector3(WorkshopSize, 0.2f, WorkshopSize), Mat("Floor"));

            Material wall = Mat("Wall");
            CreatePart(PrimitiveType.Cube, "Wall_North", workshop, new Vector3(0f, wallY, wallOffset), new Vector3(fullLength, WallHeight, WallThickness), wall);
            CreatePart(PrimitiveType.Cube, "Wall_South", workshop, new Vector3(0f, wallY, -wallOffset), new Vector3(fullLength, WallHeight, WallThickness), wall);
            CreatePart(PrimitiveType.Cube, "Wall_East", workshop, new Vector3(wallOffset, wallY, 0f), new Vector3(WallThickness, WallHeight, WorkshopSize), wall);
            CreatePart(PrimitiveType.Cube, "Wall_West", workshop, new Vector3(-wallOffset, wallY, 0f), new Vector3(WallThickness, WallHeight, WorkshopSize), wall);
        }

        /// <summary>Верстак: дерев'яна стільниця на чотирьох металевих ніжках + лещата.</summary>
        private static void CreateWorkbench()
        {
            var bench = new GameObject("Workbench").transform;
            bench.position = WorkbenchPosition;

            Material wood = Mat("Wood");
            Material metal = Mat("Metal");

            // Стільниця 3 x 0.15 x 1.2; верх на висоті WorkbenchTopY.
            CreatePart(PrimitiveType.Cube, "Top", bench, new Vector3(0f, 0.9f, 0f), new Vector3(3f, 0.15f, 1.2f), wood);
            // Нижня полиця.
            CreatePart(PrimitiveType.Cube, "Shelf", bench, new Vector3(0f, 0.25f, 0f), new Vector3(2.8f, 0.06f, 1.0f), wood);

            // Ніжки.
            Vector3 legScale = new Vector3(0.12f, 0.83f, 0.12f);
            CreatePart(PrimitiveType.Cube, "Leg_1", bench, new Vector3(-1.4f, 0.415f, -0.5f), legScale, metal);
            CreatePart(PrimitiveType.Cube, "Leg_2", bench, new Vector3(1.4f, 0.415f, -0.5f), legScale, metal);
            CreatePart(PrimitiveType.Cube, "Leg_3", bench, new Vector3(-1.4f, 0.415f, 0.5f), legScale, metal);
            CreatePart(PrimitiveType.Cube, "Leg_4", bench, new Vector3(1.4f, 0.415f, 0.5f), legScale, metal);

            // Лещата на краю стільниці.
            CreatePart(PrimitiveType.Cube, "Vise_Base", bench, new Vector3(1.15f, 1.05f, 0.35f), new Vector3(0.4f, 0.15f, 0.3f), metal);
            CreatePart(PrimitiveType.Cube, "Vise_Jaw", bench, new Vector3(1.15f, 1.2f, 0.35f), new Vector3(0.4f, 0.15f, 0.08f), metal);
        }

        /// <summary>Стенд: металева основа, стійка, дерев'яна панель і декоративна шестерня, що обертається (Rotator).</summary>
        private static void CreateStand()
        {
            var stand = new GameObject("Stand").transform;
            stand.position = StandPosition;

            Material wood = Mat("Wood");
            Material metal = Mat("Metal");

            CreatePart(PrimitiveType.Cube, "Base", stand, new Vector3(0f, 0.05f, 0f), new Vector3(1.6f, 0.1f, 1.0f), metal);
            // Циліндр має висоту 2 * scale.y => 1.2 м.
            CreatePart(PrimitiveType.Cylinder, "Post", stand, new Vector3(0f, 0.65f, 0f), new Vector3(0.15f, 0.6f, 0.15f), metal);
            CreatePart(PrimitiveType.Cube, "Panel", stand, new Vector3(0f, 1.75f, 0f), new Vector3(1.6f, 1.1f, 0.08f), wood);

            // Шестерня перед панеллю (дивиться на -Z, тобто в бік гравця).
            // Корінь шестерні без повороту, тож вісь обертання Vector3.forward збігається зі світовою Z —
            // це працює незалежно від того, у якому просторі (Self/World) крутить Rotator.
            var gear = new GameObject("Gear").transform;
            gear.SetParent(stand, false);
            gear.localPosition = new Vector3(0f, 1.75f, -0.12f);

            var rotator = gear.gameObject.AddComponent<Rotator>();
            rotator.axis = Vector3.forward;
            rotator.degreesPerSecond = 45f;
            rotator.bobAmplitude = 0f;

            // Диск шестерні: циліндр, повернутий на 90° по X (вісь циліндра стає вздовж Z).
            CreatePart(PrimitiveType.Cylinder, "Hub", gear, Vector3.zero, new Vector3(0.7f, 0.04f, 0.7f), metal, false, new Vector3(90f, 0f, 0f));

            // 8 зубів по колу в площині XY.
            const int teeth = 8;
            for (int i = 0; i < teeth; i++)
            {
                float angle = i * 360f / teeth;
                float rad = angle * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * 0.4f;
                CreatePart(PrimitiveType.Cube, "Tooth_" + (i + 1), gear, pos, new Vector3(0.14f, 0.1f, 0.08f), metal, false, new Vector3(0f, 0f, angle));
            }
        }

        /// <summary>Чотири ящики-перешкоди (екземпляри префаба Crate).</summary>
        private static void CreateCrates(GameObject cratePrefab)
        {
            var parent = new GameObject("Crates").transform;
            Vector3[] positions =
            {
                new Vector3(-3f, 0.5f, 0f),
                new Vector3(3f, 0.5f, -2f),
                new Vector3(-6f, 0.5f, -4f),
                new Vector3(6f, 0.5f, -6f),
            };

            for (int i = 0; i < positions.Length; i++)
            {
                // InstantiatePrefab зберігає зв'язок з префабом (на відміну від Object.Instantiate).
                var crate = (GameObject)PrefabUtility.InstantiatePrefab(cratePrefab, parent);
                crate.name = "Crate_" + (i + 1);
                crate.transform.position = positions[i];
                crate.transform.rotation = Quaternion.Euler(0f, i * 17f, 0f);
            }
        }

        /// <summary>Небезпечна зона: червона плита з тегом Hazard і звичайним (не тригерним) колайдером.</summary>
        private static void CreateHazard()
        {
            GameObject hazard = CreatePart(PrimitiveType.Cube, "HazardZone", null, HazardPosition, new Vector3(3f, 0.1f, 3f), Mat("Hazard"));
            hazard.tag = Tags.Hazard;
        }

        /// <summary>Гравець: капсула з Rigidbody, PlayerController, PlayerCollisionHandler, тег Player.</summary>
        private static GameObject CreatePlayer()
        {
            GameObject player = CreatePart(PrimitiveType.Capsule, "Player", null, PlayerStart, Vector3.one, Mat("Player"));
            player.tag = Tags.Player;

            var rb = player.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;      // капсула не перекидається
            rb.interpolation = RigidbodyInterpolation.Interpolate;      // плавний рух для камери
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous; // не «пролітає» крізь стіни

            player.AddComponent<PlayerController>();
            player.AddComponent<PlayerCollisionHandler>();

            // «Візор» показує, де в капсули перед (без колайдера).
            CreatePart(PrimitiveType.Cube, "Visor", player.transform, new Vector3(0f, 0.5f, 0.42f), new Vector3(0.6f, 0.18f, 0.2f), Mat("Metal"), false);

            return player;
        }

        private static void CreateGameManager()
        {
            var go = new GameObject("GameManager");
            go.AddComponent<GameManager>();
        }

        /// <summary>Спавнер деталей: 8 штук у випадкових точках області 14x14 (спавн у Start під час гри).</summary>
        private static void CreateSpawner(GameObject detailPrefab)
        {
            var go = new GameObject("CollectibleSpawner");
            go.transform.position = Vector3.zero;
            var spawner = go.AddComponent<CollectibleSpawner>();
            spawner.prefab = detailPrefab;
            spawner.count = 8;
            spawner.areaSize = new Vector2(14f, 14f);
        }

        /// <summary>
        /// Main Camera з CinemachineBrain (керує реальною камерою) та
        /// віртуальна камера "CM FollowCamera", що слідує за гравцем.
        /// </summary>
        private static void CreateCameras(Transform player)
        {
            Vector3 camPos = player.position + FollowOffset;

            // --- Реальна камера ---
            var mainGo = new GameObject("Main Camera");
            mainGo.tag = "MainCamera";
            mainGo.transform.position = camPos;
            mainGo.transform.LookAt(player.position);

            var cam = GetOrAdd<Camera>(mainGo);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            GetOrAdd<AudioListener>(mainGo);
            GetOrAdd<UniversalAdditionalCameraData>(mainGo); // налаштування URP для камери
            GetOrAdd<CinemachineBrain>(mainGo);              // «мозок» Cinemachine

            // --- Віртуальна камера Cinemachine 3 ---
            var cmGo = new GameObject("CM FollowCamera");
            cmGo.transform.position = camPos;
            cmGo.transform.LookAt(player.position);

            var cmCam = cmGo.AddComponent<CinemachineCamera>();
            cmCam.Follow = player;   // за ким рухатися (Target.TrackingTarget)
            cmCam.LookAt = player;   // на кого дивитися

            var follow = cmGo.AddComponent<CinemachineFollow>(); // позиція: ціль + зміщення
            follow.FollowOffset = FollowOffset;

            cmGo.AddComponent<CinemachineRotationComposer>();   // поворот: тримає гравця в кадрі
        }

        /// <summary>Canvas (Screen Space Overlay) з текстом рахунку у верхньому лівому куті та ScoreUI.</summary>
        private static void CreateUI()
        {
            int uiLayer = LayerMask.NameToLayer("UI");

            var canvasGo = new GameObject("Canvas");
            if (uiLayer >= 0) canvasGo.layer = uiLayer;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Текст: прив'язка до верхнього лівого кута.
            var textGo = new GameObject("ScoreText", typeof(RectTransform));
            if (uiLayer >= 0) textGo.layer = uiLayer;
            textGo.transform.SetParent(canvasGo.transform, false);

            var rect = (RectTransform)textGo.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(30f, -30f);
            rect.sizeDelta = new Vector2(1400f, 60f);

            var text = textGo.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 32;
            text.color = Color.white;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.text = "Деталі: 0   Падіння в небезпечну зону: 0";

            var scoreUI = textGo.AddComponent<ScoreUI>();
            scoreUI.label = text;
        }

        // =====================================================================
        // Допоміжні методи
        // =====================================================================

        /// <summary>
        /// Створює примітив з потрібним ім'ям, батьком, локальною позицією/масштабом і матеріалом.
        /// keepCollider = false — видаляє стандартний колайдер (для декоративних частин).
        /// </summary>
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
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                    Object.DestroyImmediate(col);
            }

            return go;
        }

        /// <summary>Повертає наявний компонент або додає новий (щоб уникнути дублікатів).</summary>
        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }
    }
}
