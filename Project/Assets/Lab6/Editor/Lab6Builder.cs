using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Editor.Configuration;
using Unity.Netcode.Transports.UTP;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace Lab6.EditorTools
{
    /// <summary>
    /// Автоматична збірка лабораторної 6 (мультиплеєрний хаб на Netcode for GameObjects):
    /// налаштування Netcode → матеріали → префаб аватара → список мережевих префабів →
    /// сцена Lab6_Multiplayer (копія цеху з Lab2 + NetworkManager, лобі, мережеві деталі) → Build Settings.
    /// Запуск: меню "Lab6/Build All" або
    /// Unity.exe -batchmode -projectPath ... -executeMethod Lab6.EditorTools.Lab6Builder.BuildAll -quit
    /// Метод ідемпотентний: повторний запуск перезаписує сцену, префаб і матеріали (GUID не змінюються).
    /// </summary>
    public static class Lab6Builder
    {
        public const string RootFolder = "Assets/Lab6";
        public const string ScenesFolder = RootFolder + "/Scenes";
        public const string PrefabsFolder = RootFolder + "/Prefabs";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string NetworkFolder = RootFolder + "/Network";
        public const string ScenePath = ScenesFolder + "/Lab6_Multiplayer.unity";
        public const string AvatarPrefabPath = PrefabsFolder + "/PlayerAvatar.prefab";
        public const string PrefabsListPath = NetworkFolder + "/Lab6NetworkPrefabs.asset";
        public const string Lab2ScenePath = "Assets/Lab2/Scenes/Lab2_VR.unity";

        /// <summary>Деталі з верстака Lab2, які стають спільними (мережевими).</summary>
        public static readonly string[] SharedDetails = { "Gear", "Bolt", "Wrench", "Housing" };

        /// <summary>Панель лобі: ліворуч перед точкою старту, на рівні очей.</summary>
        public static readonly Vector3 LobbyPosition = new Vector3(-1.1f, 1.45f, -2.9f);
        public static readonly Vector3 RigStart = new Vector3(0f, 0f, -4f);

        private const string LitShaderName = "Universal Render Pipeline/Lit";

        [MenuItem("Lab6/Build All")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Debug.Log("[Lab6] Початок збірки лабораторної роботи №6...");
            if (!File.Exists(Lab2ScenePath))
                throw new FileNotFoundException("[Lab6] Немає сцени Lab2 (запустіть Lab2/Build All): " + Lab2ScenePath);

            ConfigureNetcodeSettings();
            EnsureFolder(ScenesFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(NetworkFolder);

            Material avatarMat = CreateMaterial("Avatar", new Color(0.9f, 0.9f, 0.9f), 0.1f, 0.5f);
            Material visorMat = CreateMaterial("AvatarVisor", new Color(0.05f, 0.05f, 0.08f), 0.6f, 0.9f);

            GameObject avatarPrefab = BuildAvatarPrefab(avatarMat, visorMat);
            NetworkPrefabsList prefabsList = BuildPrefabsList(avatarPrefab);

            BuildScene(avatarPrefab, prefabsList);
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Lab6] Збірку завершено успішно.");
        }

        // =====================================================================
        // Налаштування Netcode
        // =====================================================================

        /// <summary>
        /// Netcode за замовчуванням сам створює Assets/DefaultNetworkPrefabs.asset у корені проєкту.
        /// Вимикаємо це: свій список префабів лаба 6 тримає у власній теці.
        /// </summary>
        private static void ConfigureNetcodeSettings()
        {
            var settings = NetcodeForGameObjectsProjectSettings.instance;
            settings.GenerateDefaultNetworkPrefabs = false;
            settings.NetworkPrefabsPath = PrefabsListPath;
            settings.TempNetworkPrefabsPath = PrefabsListPath;
            typeof(NetcodeForGameObjectsProjectSettings)
                .GetMethod("SaveSettings", BindingFlags.Instance | BindingFlags.NonPublic)?
                .Invoke(settings, null);

            const string autoList = "Assets/DefaultNetworkPrefabs.asset";
            if (File.Exists(autoList))
            {
                AssetDatabase.DeleteAsset(autoList);
                Debug.Log("[Lab6] Видалено автоматично створений " + autoList);
            }
        }

        // =====================================================================
        // Матеріали
        // =====================================================================

        private static Material CreateMaterial(string name, Color color, float metallic, float smoothness)
        {
            Shader lit = Shader.Find(LitShaderName);
            string path = MaterialsFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = lit;
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // Префаб аватара
        // =====================================================================

        /// <summary>
        /// PlayerAvatar: корінь з NetworkObject + PlayerAvatar; діти Head, LeftHand, RightHand,
        /// на кожному NetworkTransform з AuthorityMode.Owner (позицію задає власник-гравець).
        /// </summary>
        private static GameObject BuildAvatarPrefab(Material bodyMat, Material visorMat)
        {
            var root = new GameObject("PlayerAvatar");
            var netObj = root.AddComponent<NetworkObject>();
            netObj.DontDestroyWithOwner = false; // гравець вийшов — його аватар зникає

            var colored = new List<Renderer>();

            Transform head = new GameObject("Head").transform;
            head.SetParent(root.transform, false);
            head.localPosition = new Vector3(0f, 1.6f, 0f);
            colored.Add(CreateVisual(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.22f, 0.26f, 0.22f), bodyMat));
            CreateVisual(PrimitiveType.Cube, "Visor", head, new Vector3(0f, 0.02f, 0.1f), new Vector3(0.18f, 0.07f, 0.05f), visorMat);
            AddOwnerTransform(head.gameObject);

            var label = new GameObject("NameLabel");
            label.transform.SetParent(head, false);
            label.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            var text = label.AddComponent<TextMesh>();
            text.text = "Гравець";
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.characterSize = 0.07f * 10f / text.fontSize;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            label.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;

            Transform left = CreateHand(root.transform, "LeftHand", new Vector3(-0.25f, 1.1f, 0.3f), bodyMat, colored);
            Transform right = CreateHand(root.transform, "RightHand", new Vector3(0.25f, 1.1f, 0.3f), bodyMat, colored);

            var avatar = root.AddComponent<PlayerAvatar>();
            avatar.head = head;
            avatar.leftHand = left;
            avatar.rightHand = right;
            avatar.nameLabel = text;
            avatar.coloredRenderers = colored.ToArray();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, AvatarPrefabPath);
            Object.DestroyImmediate(root);

            // GlobalObjectIdHash — ідентифікатор префаба в мережі; Netcode рахує його в OnValidate.
            RefreshNetworkObjectHash(prefab.GetComponent<NetworkObject>());
            PrefabUtility.SavePrefabAsset(prefab);
            Debug.Log("[Lab6] Префаб аватара: " + AvatarPrefabPath + " hash=" + prefab.GetComponent<NetworkObject>().PrefabIdHash);
            return prefab;
        }

        private static Transform CreateHand(Transform parent, string name, Vector3 localPosition, Material mat, List<Renderer> colored)
        {
            Transform hand = new GameObject(name).transform;
            hand.SetParent(parent, false);
            hand.localPosition = localPosition;
            colored.Add(CreateVisual(PrimitiveType.Cube, "Palm", hand, Vector3.zero, new Vector3(0.08f, 0.04f, 0.12f), mat));
            colored.Add(CreateVisual(PrimitiveType.Sphere, "Knuckle", hand, new Vector3(0f, 0.01f, 0.07f), new Vector3(0.06f, 0.04f, 0.04f), mat));
            AddOwnerTransform(hand.gameObject);
            return hand.transform;
        }

        /// <summary>NetworkTransform, яким керує власник (owner-authoritative, аналог ClientNetworkTransform). Масштаб не синхронізуємо.</summary>
        private static NetworkTransform AddOwnerTransform(GameObject go)
        {
            var nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.InLocalSpace = false;
            return nt;
        }

        /// <summary>Видимий примітив без колайдера (аватар не повинен штовхати деталі).</summary>
        private static Renderer CreateVisual(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            return renderer;
        }

        private static NetworkPrefabsList BuildPrefabsList(GameObject avatarPrefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabsListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, PrefabsListPath);
            }
            if (!list.Contains(avatarPrefab))
                list.Add(new NetworkPrefab { Prefab = avatarPrefab });
            EditorUtility.SetDirty(list);
            return list;
        }

        // =====================================================================
        // Сцена
        // =====================================================================

        private static void BuildScene(GameObject avatarPrefab, NetworkPrefabsList prefabsList)
        {
            CopyLab2Scene();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Сокет з Lab2 прибираємо: у мережі кожна копія «хапала» б деталь своїм сокетом незалежно.
            Object.DestroyImmediate(GameObject.Find("SnapZone"));
            UpdateStandLabel();

            XROrigin origin = Object.FindFirstObjectByType<XROrigin>();
            LocalXRRig rig = origin.gameObject.AddComponent<LocalXRRig>();
            rig.head = origin.Camera.transform;
            rig.leftHand = FindDeep(origin.transform, "Left Controller");
            rig.rightHand = FindDeep(origin.transform, "Right Controller");
            if (rig.leftHand == null || rig.rightHand == null)
                throw new MissingReferenceException("[Lab6] У XR Origin не знайдено Left/Right Controller");
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);

            CreateNetworkManager(avatarPrefab, prefabsList);
            CreateSessionInfo();
            MakeDetailsNetworked();
            CreateLobby(origin.Camera);
            new GameObject("AutoTest").AddComponent<Lab6AutoTest>();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("[Lab6] Не вдалося зберегти сцену " + ScenePath);

            // Хеші in-scene NetworkObject залежать від GUID сцени й fileID об'єкта — рахуємо їх після збереження.
            foreach (NetworkObject netObj in Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                RefreshNetworkObjectHash(netObj);
                Debug.Log("[Lab6] In-scene NetworkObject " + netObj.name + " hash=" + netObj.PrefabIdHash);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Lab6] Сцену збережено: " + ScenePath);
        }

        /// <summary>Сцена Lab6 — копія цеху Lab2. Якщо вона вже є, перезаписуємо вміст, зберігаючи .meta (GUID).</summary>
        private static void CopyLab2Scene()
        {
            if (File.Exists(ScenePath))
            {
                File.Copy(Lab2ScenePath, ScenePath, true);
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            }
            else if (!AssetDatabase.CopyAsset(Lab2ScenePath, ScenePath))
            {
                throw new IOException("[Lab6] Не вдалося скопіювати сцену Lab2");
            }
        }

        private static void UpdateStandLabel()
        {
            GameObject label = GameObject.Find("Label_Stand");
            if (label != null && label.TryGetComponent(out TextMesh text))
                text.text = "ЛАБОРАТОРНА 6 — МУЛЬТИПЛЕЄР\n\nПанель лобі ліворуч: Host / Join\nДеталі на верстаку — спільні:\nвізьміть, і інші гравці це побачать";

            // Сокета в Lab6 немає — підпис верстака теж міняємо.
            GameObject benchLabel = GameObject.Find("Label_Workbench");
            if (benchLabel != null && benchLabel.TryGetComponent(out TextMesh benchText))
                benchText.text = "ВЕРСТАК — СПІЛЬНІ ДЕТАЛІ\nвізьміть деталь: інші гравці бачать її рух";
        }

        /// <summary>
        /// NetworkManager + UnityTransport (UDP) + наш NetworkSessionManager.
        /// Player Prefab = аватар; Connection Approval увімкнено (перевірка кімнати);
        /// Scene Management увімкнено: клієнт синхронізує сцену сервера (у нас вона вже завантажена — Netcode її не перезавантажує)
        /// і зіставляє мережеві об'єкти сцени (деталі, SessionInfo) за GlobalObjectIdHash.
        /// </summary>
        private static void CreateNetworkManager(GameObject avatarPrefab, NetworkPrefabsList prefabsList)
        {
            var go = new GameObject("NetworkManager");
            var manager = go.AddComponent<NetworkManager>();
            var transport = go.AddComponent<UnityTransport>();
            transport.SetConnectionData(Lab6LaunchArgs.DefaultAddress, Lab6LaunchArgs.DefaultPort);

            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = avatarPrefab;
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { prefabsList };
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.EnableSceneManagement = true; // без нього клієнт знищує in-scene об'єкти й чекає їх як префаби
            manager.NetworkConfig.TickRate = 30;

            go.AddComponent<NetworkSessionManager>();
        }

        private static void CreateSessionInfo()
        {
            var go = new GameObject("SessionInfo");
            go.AddComponent<NetworkObject>();
            go.AddComponent<SessionInfo>();
        }

        /// <summary>
        /// Деталі з Lab2 стають мережевими: NetworkObject + NetworkTransform (Owner) + NetworkGrabbable.
        /// Їх виймаємо з батька "Grabbables" у корінь сцени: XRGrabInteractable під час захоплення сам міняє батька,
        /// а мережеві об'єкти не люблять зміни батька.
        /// </summary>
        private static void MakeDetailsNetworked()
        {
            int count = 0;
            foreach (string detailName in SharedDetails)
            {
                GameObject detail = GameObject.Find(detailName);
                if (detail == null || detail.GetComponent<XRGrabInteractable>() == null)
                    throw new MissingReferenceException("[Lab6] Немає деталі з XRGrabInteractable: " + detailName);

                detail.transform.SetParent(null, true);
                var netObj = detail.AddComponent<NetworkObject>();
                netObj.AutoObjectParentSync = false;   // батька змінює XRI локально — не синхронізуємо
                netObj.DontDestroyWithOwner = true;    // власник вийшов — деталь лишається (повертається серверу)
                AddOwnerTransform(detail);
                detail.AddComponent<NetworkGrabbable>();

                // Без цього XRI після відпускання повертав би деталь під старого батька.
                detail.GetComponent<XRGrabInteractable>().retainTransformParent = false;
                count++;
            }

            GameObject oldParent = GameObject.Find("Grabbables");
            if (oldParent != null && oldParent.transform.childCount == 0)
                Object.DestroyImmediate(oldParent);
            Debug.Log("[Lab6] Мережевих деталей: " + count);
        }

        // =====================================================================
        // Лобі (World Space Canvas)
        // =====================================================================

        private static void CreateLobby(Camera eventCamera)
        {
            var canvasGo = new GameObject("LobbyCanvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eventCamera;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            canvasGo.AddComponent<GraphicRaycaster>();              // миша (вікно збірки / редактор)
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>(); // XR-промені контролерів

            var rect = canvasGo.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(900f, 720f);
            rect.localScale = Vector3.one * 0.001f; // 900 px = 0,9 м
            Vector3 eye = RigStart + Vector3.up * 1.6f;
            Vector3 forward = LobbyPosition - eye;
            forward.y = 0f;
            canvasGo.transform.SetPositionAndRotation(LobbyPosition, Quaternion.LookRotation(forward.normalized, Vector3.up));

            var resources = new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
            };
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject panel = DefaultControls.CreatePanel(resources);
            panel.name = "Panel";
            panel.transform.SetParent(canvasGo.transform, false);
            panel.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.2f, 0.92f);

            CreateText(panel.transform, font, "Title", "ЛАБОРАТОРНА 6 — МУЛЬТИПЛЕЄРНИЙ ЦЕХ\nNetcode for GameObjects",
                new Vector2(0f, 300f), new Vector2(860f, 100f), 34, FontStyle.Bold, TextAnchor.MiddleCenter);

            var lobby = canvasGo.AddComponent<LobbyUI>();
            lobby.addressField = CreateField(panel.transform, resources, font, "Адреса хоста", Lab6LaunchArgs.DefaultAddress, 200f);
            lobby.portField = CreateField(panel.transform, resources, font, "Порт", Lab6LaunchArgs.DefaultPort.ToString(), 130f);
            lobby.portField.contentType = InputField.ContentType.IntegerNumber;
            lobby.roomField = CreateField(panel.transform, resources, font, "Кімната", Lab6LaunchArgs.DefaultRoom, 60f);
            lobby.nameField = CreateField(panel.transform, resources, font, "Ім'я гравця", "", -10f);

            lobby.hostButton = CreateButton(panel.transform, resources, font, "Створити (Host) F1", new Vector2(-290f, -100f), new Color(0.2f, 0.55f, 1f));
            lobby.joinButton = CreateButton(panel.transform, resources, font, "Приєднатися F2", new Vector2(0f, -100f), new Color(0.25f, 0.75f, 0.35f));
            lobby.leaveButton = CreateButton(panel.transform, resources, font, "Вийти F3", new Vector2(290f, -100f), new Color(0.85f, 0.3f, 0.25f));

            lobby.statusText = CreateText(panel.transform, font, "Status", "Не під'єднано.",
                new Vector2(0f, -250f), new Vector2(860f, 160f), 28, FontStyle.Normal, TextAnchor.MiddleCenter);
            lobby.statusText.color = new Color(1f, 0.9f, 0.5f);
        }

        private static Text CreateText(Transform parent, Font font, string name, string value, Vector2 position, Vector2 size,
            int fontSize, FontStyle style, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static InputField CreateField(Transform parent, DefaultControls.Resources resources, Font font, string label, string value, float y)
        {
            CreateText(parent, font, "Label_" + label, label, new Vector2(-250f, y), new Vector2(320f, 56f), 28, FontStyle.Normal, TextAnchor.MiddleRight);

            GameObject go = DefaultControls.CreateInputField(resources);
            go.name = "Field_" + label;
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(160f, y);
            rect.sizeDelta = new Vector2(460f, 56f);

            var field = go.GetComponent<InputField>();
            foreach (Text t in go.GetComponentsInChildren<Text>(true))
            {
                t.font = font;
                t.fontSize = 28;
            }
            field.placeholder.GetComponent<Text>().text = label == "Ім'я гравця" ? "(автоматично)" : "";
            field.text = value;
            return field;
        }

        private static Button CreateButton(Transform parent, DefaultControls.Resources resources, Font font, string label, Vector2 position, Color color)
        {
            GameObject go = DefaultControls.CreateButton(resources);
            go.name = "Button_" + label;
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(270f, 80f);
            go.GetComponent<Image>().color = color;

            Text text = go.GetComponentInChildren<Text>();
            text.font = font;
            text.text = label;
            text.fontSize = 26;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            return go.GetComponent<Button>();
        }

        // =====================================================================
        // Build Settings і допоміжні
        // =====================================================================

        /// <summary>Додає сцену Lab6 у Build Settings, не видаляючи сцени інших лаб.</summary>
        public static void UpdateBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Lab6] Build Settings: " + scenes.Count + " сцен(и).");
        }

        /// <summary>Викликає внутрішній NetworkObject.OnValidate, який рахує GlobalObjectIdHash.</summary>
        private static void RefreshNetworkObjectHash(NetworkObject netObj)
        {
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(netObj, null);
            EditorUtility.SetDirty(netObj);
        }

        public static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }
            return null;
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
