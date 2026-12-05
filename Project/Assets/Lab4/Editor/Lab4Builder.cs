using System.Collections.Generic;
using System.IO;
using Lab2;
using Lab2.EditorTools;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using Object = UnityEngine.Object;

namespace Lab4.EditorTools
{
    /// <summary>
    /// Автоматична збірка лабораторної роботи №4 (руки замість контролерів).
    /// Бере за основу VR-цех з лабораторної 2 (відкриває Lab2_VR.unity і зберігає копію як Lab4_Hands.unity),
    /// прибирає контролерний XR Origin, деталі й сокет Lab2 і додає:
    ///  - XR Origin Hands (XR Rig) із семпла «Hands Interaction Demo» (руки з Near-Far і Poke інтеракторами);
    ///  - монтажну станцію: лоток з деталями (вал, підшипник, шестерня) і 3 пази з перевіркою ID деталі;
    ///  - пульт для пальців: 3 об'ємні кнопки, 2 тумблери, слайдер; двигун, вентилятор, лампа;
    ///  - табло жестів (читає суглоби пальців через XRHandSubsystem).
    /// Сцена ДОДАЄТЬСЯ в Build Settings (сцени інших лаб не видаляються).
    /// Запуск: меню "Lab4/Build All" або -executeMethod Lab4.EditorTools.Lab4Builder.BuildAll
    /// </summary>
    public static class Lab4Builder
    {
        public const string RootFolder = "Assets/Lab4";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string ScenesFolder = RootFolder + "/Scenes";
        public const string ScenePath = ScenesFolder + "/Lab4_Hands.unity";

        public const string HandsDemoFolder = "Assets/Samples/XR Interaction Toolkit/3.3.2/Hands Interaction Demo";
        public const string HandsRigPrefabPath = HandsDemoFolder + "/Prefabs/XR Origin Hands (XR Rig).prefab";
        public const string HandVisualizerModel = "Assets/Samples/XR Hands/1.7.3/HandVisualizer/Models/LeftHand.fbx";

        // ---------- Розкладка (світові координати; верстак з Lab2 стоїть у (-2.5, 0, 3)) ----------
        public static readonly Vector3 RigStart = new Vector3(-1.8f, 0f, 1.95f);
        public static float TopY => Lab2Builder.WorkbenchTopY;                     // верх стільниці 0.975
        public static readonly Vector3 TrayCenter = new Vector3(-2.75f, 0f, 2.75f);
        public static readonly Vector3 FixtureCenter = new Vector3(-1.8f, 0f, 2.8f);
        public static readonly Vector3 ConsoleCenter = new Vector3(-0.55f, 0f, 2.75f);
        public const float ConsoleTopY = 0.95f;
        public static readonly Vector3 GestureBoardPosition = new Vector3(-2.9f, 1.65f, 3.7f);

        public const float FixtureHeight = 0.03f;
        public static float FixtureTopY => TopY + FixtureHeight;

        /// <summary>Деталі вузла: ID, назва, ID паза, зсув паза по X від центра монтажної плити.</summary>
        public static readonly (string partId, string name, string slotId, float slotX)[] Parts =
        {
            ("Shaft", "Вал", "Slot_Shaft", -0.2f),
            ("Bearing", "Підшипник", "Slot_Bearing", 0f),
            ("Gear", "Шестерня", "Slot_Gear", 0.2f),
        };

        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Lab4/Build All")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Debug.Log("[Lab4] Початок збірки лабораторної роботи №4...");
            CheckRequiredAssets();
            Lab4XRSetup.Configure();
            EnsureFolder(MaterialsFolder);
            EnsureFolder(ScenesFolder);
            LoadMaterials();

            // Основа — сцена цеху з Lab2 (файл Lab2 не змінюється: зберігаємо під новим ім'ям).
            Scene scene = EditorSceneManager.OpenScene(Lab2Builder.ScenePath, OpenSceneMode.Single);
            BuildScene(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("[Lab4] Не вдалося зберегти сцену " + ScenePath);
            Debug.Log("[Lab4] Сцену збережено: " + ScenePath);

            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lab4] Збірку завершено успішно.");
        }

        private static void CheckRequiredAssets()
        {
            if (!File.Exists(Lab2Builder.ScenePath))
                throw new FileNotFoundException("[Lab4] Немає сцени Lab2 (запустіть Lab2/Build All): " + Lab2Builder.ScenePath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HandsRigPrefabPath) == null)
                throw new FileNotFoundException("[Lab4] Імпортуйте семпл XRI «Hands Interaction Demo»: " + HandsRigPrefabPath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HandVisualizerModel) == null)
                throw new FileNotFoundException("[Lab4] Імпортуйте семпл XR Hands «HandVisualizer»: " + HandVisualizerModel);
        }

        /// <summary>Додає сцену в Build Settings, якщо її там ще немає. Сцени інших лаб лишаються.</summary>
        public static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == path)
                {
                    s.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Lab4] Сцену додано в Build Settings (усього " + scenes.Count + ").");
        }

        // =====================================================================
        // Матеріали
        // =====================================================================

        private static void LoadMaterials()
        {
            Materials.Clear();
            foreach (string name in new[] { "Wood", "Metal", "Collectible" })
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(Lab2Builder.Lab1MaterialsFolder + "/" + name + ".mat");
                if (mat == null)
                    throw new FileNotFoundException("[Lab4] Немає матеріалу з Lab1: " + name);
                Materials[name] = mat;
            }

            Shader lit = Shader.Find(LitShaderName);
            CreateMaterial(lit, "Steel", new Color(0.70f, 0.72f, 0.75f), 0.9f, 0.75f);
            CreateMaterial(lit, "DarkSteel", new Color(0.18f, 0.19f, 0.21f), 0.8f, 0.5f);
            CreateMaterial(lit, "Fixture", new Color(0.20f, 0.30f, 0.45f), 0.4f, 0.4f);
            CreateMaterial(lit, "Console", new Color(0.22f, 0.23f, 0.25f), 0.2f, 0.3f);
            CreateMaterial(lit, "Board", new Color(0.08f, 0.09f, 0.12f), 0f, 0.2f);
            CreateMaterial(lit, "ButtonGreen", new Color(0.15f, 0.70f, 0.25f), 0f, 0.6f);
            CreateMaterial(lit, "ButtonRed", new Color(0.80f, 0.15f, 0.10f), 0f, 0.6f);
            CreateMaterial(lit, "ButtonOrange", new Color(0.95f, 0.55f, 0.10f), 0f, 0.6f);
            CreateMaterial(lit, "Bar", new Color(1.00f, 0.80f, 0.10f), 0f, 0.4f, true);
            CreateMaterial(lit, "Glow", new Color(1.00f, 0.80f, 0.10f), 0f, 0.5f, true);   // індикатори/лампи з емісією
        }

        private static void CreateMaterial(Shader shader, string name, Color color, float metallic, float smoothness, bool emissive = false)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emissive)
            {
                // Емісія вмикається ключовим словом; сам колір світіння ставлять скрипти через MaterialPropertyBlock.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.3f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            Materials[name] = mat;
        }

        private static Material Mat(string name) => Materials[name];

        // =====================================================================
        // Сцена
        // =====================================================================

        private static void BuildScene(Scene scene)
        {
            RemoveLab2Content();
            XROrigin origin = CreateHandsRig();
            Transform parts = CreatePartsTray();
            AssemblyStation station = CreateAssemblyStation();
            CreateConsole(station);
            CreateGestureBoard(origin);
            CreateInstructions();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Lab4] Об'єкти сцени створено (деталей: " + parts.childCount + ").");
        }

        /// <summary>Прибирає з копії сцени Lab2 те, що в Lab4 робиться інакше.</summary>
        private static void RemoveLab2Content()
        {
            foreach (string name in new[] { "XR Origin (XR Rig)", "Grabbables", "SnapZone" })
            {
                GameObject go = GameObject.Find(name);
                if (go != null)
                    Object.DestroyImmediate(go);
            }
            foreach (string path in new[] { "Workbench/Label_Workbench", "Stand/Label_Stand" })
            {
                GameObject go = GameObject.Find(path);
                if (go != null)
                    Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// XR Origin Hands (XR Rig) із семпла Hands Interaction Demo — варіант префаба XR Origin зі Starter Assets, у якому є:
        /// Left/Right Hand (Near-Far Interactor — щипок/захоплення, Poke Interactor — вказівний палець,
        /// модель руки з XRHandSkeletonDriver) і контролери. XRInputModalityManager автоматично перемикає
        /// руки ↔ контролери залежно від того, що зараз відстежується.
        /// </summary>
        private static XROrigin CreateHandsRig()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandsRigPrefabPath);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rig.transform.SetPositionAndRotation(RigStart, Quaternion.identity);
            XROrigin origin = rig.GetComponent<XROrigin>();
            if (origin == null)
                throw new MissingComponentException("[Lab4] У префабі рук немає XROrigin");
            return origin;
        }

        // =====================================================================
        // Деталі й монтажна станція
        // =====================================================================

        /// <summary>Лоток на верстаку з трьома деталями, які беруть щипком (Pinch-to-Grab) або долонею.</summary>
        private static Transform CreatePartsTray()
        {
            var trayRoot = new GameObject("PartsTray").transform;
            trayRoot.position = new Vector3(TrayCenter.x, TopY, TrayCenter.z);
            CreatePart(PrimitiveType.Cube, "Tray", trayRoot, new Vector3(0f, 0.01f, 0f), new Vector3(0.62f, 0.02f, 0.3f), Mat("Wood"));
            CreateLabel("Label_Tray", trayRoot, new Vector3(0f, 0.012f, -0.2f), "ДЕТАЛІ", 0.035f, null, new Vector3(70f, 0f, 0f));

            var parent = new GameObject("Parts").transform;
            float trayTop = TopY + 0.02f;

            // Вал: довгий циліндр уздовж осі X.
            GameObject shaft = CreatePartRoot("Shaft", "Вал", parent, new Vector3(TrayCenter.x - 0.17f, trayTop + 0.0135f, TrayCenter.z), 0.3f);
            CreateCylinderPart("Body", shaft.transform, Vector3.zero, new Vector3(0.025f, 0.11f, 0.025f), Mat("Steel"), new Vector3(0f, 0f, 90f));
            CreateCylinderPart("Collar", shaft.transform, new Vector3(-0.07f, 0f, 0f), new Vector3(0.035f, 0.006f, 0.035f), Mat("DarkSteel"),
                new Vector3(0f, 0f, 90f), false);
            FinishPart(shaft);

            // Підшипник: зовнішнє кільце + темна внутрішня обойма.
            GameObject bearing = CreatePartRoot("Bearing", "Підшипник", parent, new Vector3(TrayCenter.x + 0.03f, trayTop + 0.0135f, TrayCenter.z), 0.25f);
            CreateCylinderPart("OuterRing", bearing.transform, Vector3.zero, new Vector3(0.08f, 0.0125f, 0.08f), Mat("Steel"));
            CreateCylinderPart("InnerRace", bearing.transform, Vector3.zero, new Vector3(0.04f, 0.013f, 0.04f), Mat("DarkSteel"), null, false);
            FinishPart(bearing);

            // Шестерня: диск із 8 зубцями (як у Lab2).
            GameObject gear = CreatePartRoot("Gear", "Шестерня", parent, new Vector3(TrayCenter.x + 0.19f, trayTop + 0.011f, TrayCenter.z), 0.35f);
            CreateCylinderPart("Disk", gear.transform, Vector3.zero, new Vector3(0.12f, 0.01f, 0.12f), Mat("Collectible"));
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                Vector3 pos = Quaternion.Euler(0f, angle, 0f) * new Vector3(0.067f, 0f, 0f);
                CreatePart(PrimitiveType.Cube, "Tooth_" + (i + 1), gear.transform, pos, new Vector3(0.025f, 0.02f, 0.022f),
                    Mat("Collectible"), false, new Vector3(0f, angle, 0f));
            }
            FinishPart(gear);
            return parent;
        }

        private static GameObject CreatePartRoot(string partId, string displayName, Transform parent, Vector3 position, float mass)
        {
            var go = new GameObject(partId);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var part = go.AddComponent<AssemblyPart>();
            part.partId = partId;
            part.displayName = displayName;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return go;
        }

        /// <summary>
        /// XRGrabInteractable: деталь бере рука — щипком (Near-Far Interactor руки, select = pinch) або хапанням.
        /// Кнопок контролера не потрібно. GrabHighlight і ReturnToStart — перевикористані скрипти Lab2.
        /// </summary>
        private static void FinishPart(GameObject go)
        {
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = Lab2Builder.DefaultInteractionLayer;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = false;      // деталі не кидаємо, а акуратно ставимо
            grab.useDynamicAttach = true;    // береться там, де торкнулися пальці
            go.AddComponent<GrabHighlight>();
            go.AddComponent<ReturnToStart>();
        }

        /// <summary>
        /// Монтажна плита з трьома пазами (PartSocketInteractor + AssemblySlot) і табло прогресу «Зібрано N/M».
        /// </summary>
        private static AssemblyStation CreateAssemblyStation()
        {
            var root = new GameObject("AssemblyStation");
            root.transform.position = new Vector3(FixtureCenter.x, TopY, FixtureCenter.z);
            CreatePart(PrimitiveType.Cube, "FixturePlate", root.transform, new Vector3(0f, FixtureHeight / 2f, 0f),
                new Vector3(0.62f, FixtureHeight, 0.3f), Mat("Fixture"));

            var station = root.AddComponent<AssemblyStation>();
            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;   // 3D-звук від станції
            station.audioSource = audio;

            foreach (var p in Parts)
            {
                AssemblySlot slot = CreateSlot(root.transform, p.slotId, p.partId, p.name, p.slotX);
                slot.station = station;
                station.slots.Add(slot);
            }

            // Табло прогресу над плитою + лампа стану.
            var board = new GameObject("ProgressBoard").transform;
            board.SetParent(root.transform, false);
            board.localPosition = new Vector3(0f, 0.5f, 0.55f);
            CreatePart(PrimitiveType.Cube, "Panel", board, Vector3.zero, new Vector3(0.7f, 0.32f, 0.03f), Mat("Board"));
            station.progressLabel = CreateLabel("Label_Progress", board, new Vector3(0f, 0f, -0.02f), "МОНТАЖ ВУЗЛА\nЗібрано 0/3", 0.05f, Color.white);
            station.statusLamp = CreatePart(PrimitiveType.Sphere, "StatusLamp", board, new Vector3(0.3f, 0.11f, -0.03f),
                Vector3.one * 0.05f, Mat("Glow"), false).GetComponent<Renderer>();
            CreatePart(PrimitiveType.Cylinder, "Post", root.transform, new Vector3(0f, 0.22f, 0.57f), new Vector3(0.03f, 0.22f, 0.03f), Mat("Metal"), false);
            return station;
        }

        /// <summary>Один паз: кільце-індикатор, тригер-сфера, точка кріплення, підпис.</summary>
        private static AssemblySlot CreateSlot(Transform station, string slotId, string partId, string partName, float x)
        {
            var go = new GameObject(slotId);
            go.transform.SetParent(station, false);
            go.transform.localPosition = new Vector3(x, FixtureHeight, 0f);

            GameObject ring = CreateCylinderPart("Indicator", go.transform, new Vector3(0f, 0.002f, 0f),
                new Vector3(0.15f, 0.002f, 0.15f), Mat("Glow"), null, false);

            var attach = new GameObject("AttachPoint").transform;
            attach.SetParent(go.transform, false);
            // Вал лягає вздовж осі Z (поперек плити), щоб не заходити на сусідні пази.
            attach.localPosition = new Vector3(0f, partId == "Gear" ? 0.012f : 0.015f, 0f);
            attach.localRotation = partId == "Shaft" ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;

            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.07f;
            trigger.center = new Vector3(0f, 0.05f, 0f);

            var socket = go.AddComponent<PartSocketInteractor>();
            socket.acceptedPartId = partId;
            socket.attachTransform = attach;
            socket.interactionLayers = Lab2Builder.DefaultInteractionLayer;
            socket.showInteractableHoverMeshes = true;
            socket.recycleDelayTime = 1f;

            var slot = go.AddComponent<AssemblySlot>();
            slot.slotId = slotId;
            slot.socket = socket;
            slot.indicator = ring.GetComponent<Renderer>();

            CreateLabel("Label_" + slotId, go.transform, new Vector3(0f, 0.003f, -0.11f), partName.ToUpper(), 0.025f, Color.white, new Vector3(70f, 0f, 0f));
            return slot;
        }

        // =====================================================================
        // Пульт для пальців (Poke)
        // =====================================================================

        private static void CreateConsole(AssemblyStation station)
        {
            var console = new GameObject("PokeConsole").transform;
            console.position = new Vector3(ConsoleCenter.x, 0f, ConsoleCenter.z);
            CreatePart(PrimitiveType.Cube, "Pedestal", console, new Vector3(0f, (ConsoleTopY - 0.04f) / 2f, 0.05f),
                new Vector3(0.5f, ConsoleTopY - 0.04f, 0.3f), Mat("Console"));
            CreatePart(PrimitiveType.Cube, "Desk", console, new Vector3(0f, ConsoleTopY - 0.02f, 0f), new Vector3(0.75f, 0.04f, 0.45f), Mat("Console"));
            CreateLabel("Label_Console", console, new Vector3(0f, ConsoleTopY + 0.45f, 0.24f), "ПУЛЬТ (натискати вказівним пальцем)", 0.035f, Color.white);
            CreatePart(PrimitiveType.Cube, "Backboard", console, new Vector3(0f, ConsoleTopY + 0.32f, 0.25f), new Vector3(0.75f, 0.35f, 0.02f), Mat("Board"));

            var top = new GameObject("Controls").transform;
            top.SetParent(console, false);
            top.localPosition = new Vector3(0f, ConsoleTopY, 0f);

            // Двигун (шестерня, що крутиться) і вентилятор на задньому краї пульта.
            SpinningPart motor = CreateMotor(top, new Vector3(0.1f, 0f, 0.12f));
            SpinningPart fan = CreateFan(console, new Vector3(0.27f, ConsoleTopY + 0.3f, 0.22f));
            LampSwitch lamp = CreateLamp();

            // Кнопки (передній ряд).
            PokeButton start = CreatePokeButton(top, "Button_Start", "СТАРТ", new Vector3(-0.27f, 0f, -0.1f), Mat("ButtonGreen"));
            UnityEventTools.AddPersistentListener(start.onPressed, motor.StartRotation);
            PokeButton stop = CreatePokeButton(top, "Button_Stop", "СТОП", new Vector3(-0.15f, 0f, -0.1f), Mat("ButtonRed"));
            UnityEventTools.AddPersistentListener(stop.onPressed, motor.StopRotation);
            PokeButton disassemble = CreatePokeButton(top, "Button_Disassemble", "РОЗІБРАТИ", new Vector3(-0.03f, 0f, -0.1f), Mat("ButtonOrange"));
            UnityEventTools.AddPersistentListener(disassemble.onPressed, station.DisassembleAll);

            // Тумблери.
            PokeToggleSwitch light = CreateToggle(top, "Toggle_Light", "СВІТЛО", new Vector3(0.12f, 0f, -0.1f));
            UnityEventTools.AddPersistentListener(light.onToggled, lamp.SetOn);
            PokeToggleSwitch fanToggle = CreateToggle(top, "Toggle_Fan", "ВЕНТИЛЯТОР", new Vector3(0.26f, 0f, -0.1f));
            UnityEventTools.AddPersistentListener(fanToggle.onToggled, fan.SetRunning);

            // Слайдер швидкості двигуна (задній ряд).
            PokeSlider slider = CreateSlider(top, new Vector3(-0.2f, 0f, 0.1f));
            UnityEventTools.AddPersistentListener(slider.onValueChanged, motor.SetSpeed01);
        }

        /// <summary>
        /// Об'ємна кнопка: XRSimpleInteractable + XRPokeFilter (натискати згори вниз, вісь −Y, кут ≤ 45°)
        /// + XRPokeFollowAffordance (ковпачок опускається за пальцем на ≤ 12 мм) + PokeButton (подія onPressed).
        /// </summary>
        private static PokeButton CreatePokeButton(Transform parent, string name, string label, Vector3 localPos, Material capMaterial)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            CreateCylinderPart("Base", root.transform, new Vector3(0f, 0.006f, 0f), new Vector3(0.075f, 0.006f, 0.075f), Mat("DarkSteel"), null, false);
            var capRoot = new GameObject("CapFollow").transform;    // рухається за пальцем
            capRoot.SetParent(root.transform, false);
            GameObject cap = CreateCylinderPart("Cap", capRoot, new Vector3(0f, 0.022f, 0f), new Vector3(0.055f, 0.01f, 0.055f), capMaterial, null, false);

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.02f, 0f);
            box.size = new Vector3(0.06f, 0.03f, 0.06f);

            var interactable = root.AddComponent<XRSimpleInteractable>();
            AddPokeFilter(root, interactable, box);

            var follow = root.AddComponent<XRPokeFollowAffordance>();
            follow.pokeFollowTransform = capRoot;
            follow.clampToMaxDistance = true;
            follow.maxDistance = 0.012f;

            var button = root.AddComponent<PokeButton>();
            button.interactable = interactable;
            button.cap = cap.GetComponent<Renderer>();
            button.idleColor = capMaterial.color;

            CreateLabel("Label", root.transform, new Vector3(0f, 0.001f, -0.06f), label, 0.017f, Color.white, new Vector3(70f, 0f, 0f));
            return button;
        }

        /// <summary>Тумблер: корпус, важіль (нахиляється), лампочка стану; натискання пальцем перемикає.</summary>
        private static PokeToggleSwitch CreateToggle(Transform parent, string name, string label, Vector3 localPos)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            CreatePart(PrimitiveType.Cube, "Housing", root.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.06f, 0.02f, 0.08f), Mat("DarkSteel"), false);
            var pivot = new GameObject("LeverPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 0.02f, 0f);
            CreatePart(PrimitiveType.Cube, "Lever", pivot, new Vector3(0f, 0.025f, 0f), new Vector3(0.015f, 0.05f, 0.015f), Mat("Steel"), false);
            GameObject lampGo = CreatePart(PrimitiveType.Sphere, "StateLamp", root.transform, new Vector3(0f, 0.022f, 0.032f),
                Vector3.one * 0.014f, Mat("Glow"), false);

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.045f, 0f);
            box.size = new Vector3(0.05f, 0.04f, 0.07f);

            var interactable = root.AddComponent<XRSimpleInteractable>();
            AddPokeFilter(root, interactable, box);

            var toggle = root.AddComponent<PokeToggleSwitch>();
            toggle.interactable = interactable;
            toggle.lever = pivot;
            toggle.stateLamp = lampGo.GetComponent<Renderer>();

            CreateLabel("Label", root.transform, new Vector3(0f, 0.001f, -0.06f), label, 0.015f, Color.white, new Vector3(70f, 0f, 0f));
            return toggle;
        }

        /// <summary>Слайдер: напрямна 25 см, ручка з колайдером; PokeSlider + XRPokeFilter (ручку натискають пальцем і ведуть).</summary>
        private static PokeSlider CreateSlider(Transform parent, Vector3 localPos)
        {
            var root = new GameObject("Slider_Speed");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            const float halfLength = 0.125f;
            CreatePart(PrimitiveType.Cube, "Track", root.transform, new Vector3(0f, 0.005f, 0f), new Vector3(halfLength * 2f + 0.02f, 0.01f, 0.015f),
                Mat("DarkSteel"), false);
            var start = new GameObject("Start").transform;
            start.SetParent(root.transform, false);
            start.localPosition = new Vector3(-halfLength, 0.02f, 0f);
            var end = new GameObject("End").transform;
            end.SetParent(root.transform, false);
            end.localPosition = new Vector3(halfLength, 0.02f, 0f);

            GameObject handle = CreatePart(PrimitiveType.Cube, "Handle", root.transform, new Vector3(0f, 0.02f, 0f),
                new Vector3(0.035f, 0.025f, 0.04f), Mat("ButtonOrange"));

            var slider = root.AddComponent<PokeSlider>();
            slider.handle = handle.transform;
            slider.start = start;
            slider.end = end;
            slider.colliders.Clear();
            slider.colliders.Add(handle.GetComponent<Collider>());
            AddPokeFilter(root, slider, handle.GetComponent<Collider>());

            CreateLabel("Label", root.transform, new Vector3(0f, 0.001f, -0.045f), "ШВИДКІСТЬ ДВИГУНА", 0.015f, Color.white, new Vector3(70f, 0f, 0f));
            return slider;
        }

        /// <summary>XRPokeFilter: Select лише при русі пальця вздовж −Y (згори вниз), під кутом не більше 45°.</summary>
        private static void AddPokeFilter(GameObject root, XRBaseInteractable interactable, Collider pokeCollider)
        {
            var filter = root.AddComponent<XRPokeFilter>();
            filter.pokeInteractable = interactable;
            filter.pokeCollider = pokeCollider;
            filter.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData
            {
                pokeDirection = PokeAxis.NegativeY,
                interactionDepthOffset = 0f,
                enablePokeAngleThreshold = true,
                pokeAngleThreshold = 45f,
            });
        }

        private static SpinningPart CreateMotor(Transform parent, Vector3 localPos)
        {
            var root = new GameObject("Motor").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            CreateCylinderPart("Housing", root, new Vector3(0f, 0.03f, 0f), new Vector3(0.08f, 0.03f, 0.08f), Mat("Fixture"), null, false);
            var rotor = new GameObject("Rotor").transform;
            rotor.SetParent(root, false);
            rotor.localPosition = new Vector3(0f, 0.065f, 0f);
            CreateCylinderPart("Disk", rotor, Vector3.zero, new Vector3(0.1f, 0.006f, 0.1f), Mat("Collectible"), null, false);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                CreatePart(PrimitiveType.Cube, "Tooth_" + (i + 1), rotor, Quaternion.Euler(0f, angle, 0f) * new Vector3(0.055f, 0f, 0f),
                    new Vector3(0.02f, 0.012f, 0.018f), Mat("Collectible"), false, new Vector3(0f, angle, 0f));
            }
            var spin = rotor.gameObject.AddComponent<SpinningPart>();
            spin.localAxis = Vector3.up;
            spin.maxDegreesPerSecond = 540f;
            spin.speed01 = 0.5f;
            CreateLabel("Label", root, new Vector3(0f, 0.001f, -0.07f), "ДВИГУН", 0.015f, Color.white, new Vector3(70f, 0f, 0f));
            return spin;
        }

        private static SpinningPart CreateFan(Transform parent, Vector3 localPos)
        {
            var root = new GameObject("Fan").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            var blades = new GameObject("Blades").transform;
            blades.SetParent(root, false);
            CreatePart(PrimitiveType.Cube, "Blade_1", blades, Vector3.zero, new Vector3(0.16f, 0.025f, 0.005f), Mat("Steel"), false);
            CreatePart(PrimitiveType.Cube, "Blade_2", blades, Vector3.zero, new Vector3(0.025f, 0.16f, 0.005f), Mat("Steel"), false);
            CreateCylinderPart("Hub", blades, Vector3.zero, new Vector3(0.03f, 0.006f, 0.03f), Mat("DarkSteel"), new Vector3(90f, 0f, 0f), false);
            var spin = blades.gameObject.AddComponent<SpinningPart>();
            spin.localAxis = Vector3.forward;
            spin.maxDegreesPerSecond = 720f;
            spin.speed01 = 1f;
            return spin;
        }

        /// <summary>Лампа над пультом (Point Light + плафон), керується тумблером «СВІТЛО».</summary>
        private static LampSwitch CreateLamp()
        {
            var root = new GameObject("ConsoleLamp").transform;
            root.position = new Vector3(ConsoleCenter.x, 2.1f, ConsoleCenter.z);
            GameObject bulb = CreatePart(PrimitiveType.Sphere, "Bulb", root, Vector3.zero, Vector3.one * 0.12f, Mat("Glow"), false);
            CreatePart(PrimitiveType.Cylinder, "Cord", root, new Vector3(0f, 0.45f, 0f), new Vector3(0.01f, 0.45f, 0.01f), Mat("DarkSteel"), false);
            var light = bulb.AddComponent<Light>();
            light.type = UnityEngine.LightType.Point;
            light.range = 4f;
            light.intensity = 3f;
            light.color = new Color(1f, 0.9f, 0.6f);
            light.enabled = false;
            var lamp = root.gameObject.AddComponent<LampSwitch>();
            lamp.lampLight = light;
            lamp.bulb = bulb.GetComponent<Renderer>();
            return lamp;
        }

        // =====================================================================
        // Табло жестів
        // =====================================================================

        private static void CreateGestureBoard(XROrigin origin)
        {
            var readers = new GameObject("HandGestureReaders").transform;
            var left = new GameObject("Left Hand Gestures").AddComponent<HandGestureReader>();
            left.transform.SetParent(readers, false);
            left.handedness = Handedness.Left;
            var right = new GameObject("Right Hand Gestures").AddComponent<HandGestureReader>();
            right.transform.SetParent(readers, false);
            right.handedness = Handedness.Right;

            var board = new GameObject("GestureBoard").transform;
            board.position = GestureBoardPosition;
            CreatePart(PrimitiveType.Cube, "Panel", board, Vector3.zero, new Vector3(1.1f, 0.55f, 0.03f), Mat("Board"));
            CreatePart(PrimitiveType.Cylinder, "Post", board, new Vector3(0f, -0.62f, 0.02f), new Vector3(0.04f, 0.4f, 0.04f), Mat("Metal"), false);

            var display = board.gameObject.AddComponent<GestureDisplay>();
            display.leftHand = left;
            display.rightHand = right;
            display.label = CreateLabel("Label_Gestures", board, new Vector3(-0.1f, 0.08f, -0.02f),
                "ЖЕСТИ РУК\nЛіва: —\nПрава: —", 0.04f, Color.white);
            display.leftLamp = CreatePart(PrimitiveType.Sphere, "LeftLamp", board, new Vector3(-0.42f, -0.17f, -0.03f), Vector3.one * 0.06f, Mat("Glow"), false)
                .GetComponent<Renderer>();
            display.rightLamp = CreatePart(PrimitiveType.Sphere, "RightLamp", board, new Vector3(0.42f, -0.17f, -0.03f), Vector3.one * 0.06f, Mat("Glow"), false)
                .GetComponent<Renderer>();
            display.leftPinchBar = CreatePinchBar(board, "LeftPinchBar", new Vector3(-0.35f, -0.17f, -0.025f));
            display.rightPinchBar = CreatePinchBar(board, "RightPinchBar", new Vector3(0.05f, -0.17f, -0.025f));

            var ok = new GameObject("OkSign").transform;
            ok.SetParent(board, false);
            ok.localPosition = new Vector3(0.43f, 0.14f, -0.03f);
            CreatePart(PrimitiveType.Cube, "Back", ok, Vector3.zero, new Vector3(0.18f, 0.14f, 0.01f), Mat("ButtonGreen"), false);
            CreateLabel("Text", ok, new Vector3(0f, 0f, -0.01f), "OK!", 0.07f, Color.white);
            display.okSign = ok.gameObject;
            ok.gameObject.SetActive(false); // знак з’являється лише на жест «великий палець вгору»
        }

        /// <summary>Смужка сили щипка: опорна точка зліва, тож масштаб по X «росте» праворуч.</summary>
        private static Transform CreatePinchBar(Transform board, string name, Vector3 localPos)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(board, false);
            pivot.localPosition = localPos;
            CreatePart(PrimitiveType.Cube, "Fill", pivot, new Vector3(0.15f, 0f, 0f), new Vector3(0.3f, 0.035f, 0.01f), Mat("Bar"), false);
            pivot.localScale = new Vector3(0.001f, 1f, 1f);
            return pivot;
        }

        /// <summary>Підказка на стенді Lab2 замість старого тексту.</summary>
        private static void CreateInstructions()
        {
            GameObject stand = GameObject.Find("Stand");
            Transform parent = stand != null ? stand.transform : null;
            CreateLabel("Label_Lab4", parent, new Vector3(0f, 1.75f, -0.05f),
                "ЛАБОРАТОРНА 4 — РУКИ\n\nЩипок: взяти деталь\nВказівний палець: кнопки, тумблери, слайдер\n" +
                "Вал, підшипник, шестерня -> у свої пази\nЖести: долоня, кулак, «клас», щипок", 0.06f, Color.white);
        }

        // =====================================================================
        // Допоміжні методи (як у Lab2Builder)
        // =====================================================================

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale,
            Material material, bool keepCollider = true, Vector3? localEuler = null)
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

        /// <summary>Циліндр з опуклим MeshCollider (капсула для пласкої деталі була б кулею).</summary>
        private static GameObject CreateCylinderPart(string name, Transform parent, Vector3 localPosition, Vector3 localScale,
            Material material, Vector3? localEuler = null, bool withCollider = true)
        {
            GameObject go = CreatePart(PrimitiveType.Cylinder, name, parent, localPosition, localScale, material, false, localEuler);
            if (withCollider)
            {
                var mesh = go.AddComponent<MeshCollider>();
                mesh.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                mesh.convex = true;
            }
            return go;
        }

        private static TextMesh CreateLabel(string name, Transform parent, Vector3 localPosition, string text, float lineHeight,
            Color? color = null, Vector3? localEuler = null)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            if (localEuler.HasValue)
                go.transform.localRotation = Quaternion.Euler(localEuler.Value);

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
