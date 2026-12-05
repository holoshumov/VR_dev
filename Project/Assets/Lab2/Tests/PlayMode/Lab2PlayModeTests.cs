using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using Object = UnityEngine.Object;

namespace Lab2.Tests
{
    /// <summary>
    /// PlayMode-тести лабораторної 2. Більшість об'єктів створюється в коді (сокет, деталь, «рука»),
    /// події XRI викликаються через XRInteractionManager — так само, як це робить сам тулкіт, коли користувач
    /// натискає Grip. Останній тест завантажує сцену Lab2_VR і перевіряє, що в ній є всі потрібні компоненти.
    /// </summary>
    public class Lab2PlayModeTests
    {
        private const string SceneName = "Lab2_VR";
        private const string ScenePath = "Assets/Lab2/Scenes/Lab2_VR.unity";
        private const int TeleportLayer = 1 << 31;

        private readonly List<GameObject> created = new List<GameObject>();
        private XRInteractionManager manager;
        private Scene loadedScene;

        [SetUp]
        public void SetUp()
        {
            manager = Track(new GameObject("TestInteractionManager")).AddComponent<XRInteractionManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (GameObject go in created)
            {
                if (go != null)
                    Object.Destroy(go);
            }
            created.Clear();

            if (loadedScene.IsValid() && loadedScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(loadedScene);
            loadedScene = default;

            yield return null; // Destroy виконується в кінці кадру
        }

        // ---------- Допоміжні методи ----------

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        /// <summary>Сокет із тригером, плиткою-індикатором і SnapZoneFeedback.</summary>
        private SnapZoneFeedback CreateSnapZone(Vector3 position, out XRSocketInteractor socket)
        {
            GameObject zone = Track(new GameObject("TestSnapZone"));
            zone.transform.position = position;
            var trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.15f;
            socket = zone.AddComponent<XRSocketInteractor>();

            GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            indicator.name = "Indicator";
            Object.Destroy(indicator.GetComponent<Collider>());
            indicator.transform.SetParent(zone.transform, false);
            indicator.transform.localScale = new Vector3(0.24f, 0.004f, 0.24f);

            var feedback = zone.AddComponent<SnapZoneFeedback>();
            feedback.indicator = indicator.GetComponent<Renderer>();
            return feedback;
        }

        /// <summary>Деталь-кубик 10 см: Rigidbody без гравітації (щоб не падала) + XRGrabInteractable.</summary>
        private XRGrabInteractable CreateDetail(string name, Vector3 position)
        {
            GameObject go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.1f;
            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            return go.AddComponent<XRGrabInteractable>();
        }

        private static Color IndicatorColor(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        /// <summary>Порівняння кольорів з допуском (колір у MaterialPropertyBlock зберігається з похибкою float).</summary>
        private static void AssertColor(Color expected, Color actual, string message = "")
        {
            Assert.Less(Mathf.Abs(expected.r - actual.r) + Mathf.Abs(expected.g - actual.g) + Mathf.Abs(expected.b - actual.b), 0.01f,
                $"{message} Очікувався {expected}, отримано {actual}.");
        }

        private static T[] FindAllInScene<T>(Scene scene) where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<T>(true));
            return result.ToArray();
        }

        // ---------- SnapZoneFeedback ----------

        [UnityTest]
        public IEnumerator SnapZone_SelectEnterAndExit_ChangesIndicatorColor()
        {
            SnapZoneFeedback feedback = CreateSnapZone(new Vector3(0f, 1f, 0f), out XRSocketInteractor socket);
            // Деталь далеко від тригера, щоб сокет не схопив її сам.
            XRGrabInteractable detail = CreateDetail("TestGear", new Vector3(5f, 1f, 0f));
            yield return null; // інтерактори реєструються в менеджері

            Assert.IsFalse(feedback.IsOccupied);
            Assert.AreEqual(feedback.emptyColor, feedback.CurrentColor, "Порожня зона має бути жовтою.");

            manager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)detail);

            Assert.IsTrue(feedback.IsOccupied, "Після SelectEnter зона має бути зайнятою.");
            Assert.AreEqual(1, feedback.SnapCount);
            Assert.AreEqual("TestGear", feedback.SnappedObjectName);
            Assert.AreEqual(feedback.occupiedColor, feedback.CurrentColor);
            AssertColor(feedback.occupiedColor, IndicatorColor(feedback.indicator), "Індикатор має стати зеленим.");

            manager.SelectExit((IXRSelectInteractor)socket, (IXRSelectInteractable)detail);

            Assert.IsFalse(feedback.IsOccupied, "Після SelectExit зона має звільнитися.");
            Assert.AreEqual("", feedback.SnappedObjectName);
            AssertColor(feedback.emptyColor, IndicatorColor(feedback.indicator), "Індикатор має знову стати жовтим.");
        }

        [UnityTest]
        public IEnumerator SnapZone_HoverEnterAndExit_ShowsHoverColor()
        {
            SnapZoneFeedback feedback = CreateSnapZone(new Vector3(0f, 1f, 0f), out XRSocketInteractor socket);
            XRGrabInteractable detail = CreateDetail("TestBolt", new Vector3(5f, 1f, 0f));
            yield return null;

            manager.HoverEnter((IXRHoverInteractor)socket, (IXRHoverInteractable)detail);
            AssertColor(feedback.hoverColor, IndicatorColor(feedback.indicator), "Під час наведення індикатор синій.");
            Assert.IsFalse(feedback.IsOccupied, "Наведення — ще не фіксація.");

            manager.HoverExit((IXRHoverInteractor)socket, (IXRHoverInteractable)detail);
            AssertColor(feedback.emptyColor, IndicatorColor(feedback.indicator));
        }

        [UnityTest]
        public IEnumerator SnapZone_DetailDroppedInsideTrigger_IsSnappedByPhysics()
        {
            // Повний «живий» сценарій без ручних викликів: деталь з'являється в тригері сокета,
            // фізика повідомляє про перетин, сокет сам наводиться і фіксує деталь.
            SnapZoneFeedback feedback = CreateSnapZone(new Vector3(0f, 1f, 0f), out _);
            XRGrabInteractable detail = CreateDetail("TestHousing", new Vector3(0f, 1.02f, 0f));

            float timeout = 2f;
            while (!feedback.IsOccupied && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(feedback.IsOccupied, "Сокет мав сам зафіксувати деталь у своєму тригері.");
            Assert.AreEqual("TestHousing", feedback.SnappedObjectName);
            AssertColor(feedback.occupiedColor, IndicatorColor(feedback.indicator));
            Assert.IsTrue(detail.isSelected, "Деталь має бути вибрана (selected) сокетом.");
        }

        // ---------- GrabHighlight ----------

        [UnityTest]
        public IEnumerator GrabHighlight_HandSelect_TintsAndClears()
        {
            XRGrabInteractable detail = CreateDetail("TestWrench", new Vector3(5f, 1f, 0f));
            var highlight = detail.gameObject.AddComponent<GrabHighlight>();

            // «Рука» — Direct Interactor без контролера.
            GameObject handGo = Track(new GameObject("TestHand"));
            handGo.transform.position = new Vector3(-5f, 1f, 0f);
            handGo.AddComponent<SphereCollider>().isTrigger = true;
            var hand = handGo.AddComponent<XRDirectInteractor>();
            yield return null;

            // Без фізичного контролера кнопка Grip не натиснута, тому вибір виконуємо «безумовно» —
            // ті самі події selectEntered / selectExited, що й при справжньому хваті.
            manager.SelectEnterUnconditionally((IXRSelectInteractor)hand, (IXRSelectInteractable)detail);
            Assert.IsTrue(highlight.IsHeld, "Деталь має вважатися взятою в руку.");
            Assert.IsTrue(highlight.IsTinted);
            Assert.AreEqual(highlight.heldColor, highlight.TintColor);

            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)detail);
            Assert.IsFalse(highlight.IsHeld);
            Assert.IsFalse(highlight.IsTinted, "Після відпускання підсвітка знімається.");
        }

        [UnityTest]
        public IEnumerator GrabHighlight_SelectedBySocket_IsNotHeld()
        {
            CreateSnapZone(new Vector3(0f, 1f, 0f), out XRSocketInteractor socket);
            XRGrabInteractable detail = CreateDetail("TestGear2", new Vector3(5f, 1f, 0f));
            var highlight = detail.gameObject.AddComponent<GrabHighlight>();
            yield return null;

            manager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)detail);
            Assert.IsTrue(detail.isSelected);
            Assert.IsFalse(highlight.IsHeld, "Деталь у сокеті не в руці.");
            Assert.IsFalse(highlight.IsTinted);
        }

        // ---------- ReturnToStart ----------

        [UnityTest]
        public IEnumerator ReturnToStart_FallenBelowFloor_ReturnsToStart()
        {
            XRGrabInteractable detail = CreateDetail("TestFalling", new Vector3(1f, 1f, 1f));
            var returner = detail.gameObject.AddComponent<ReturnToStart>();
            yield return null;

            detail.transform.position = new Vector3(1f, -5f, 1f); // «провалилась» під підлогу
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.AreEqual(1, returner.ReturnCount);
            Assert.Less(Vector3.Distance(new Vector3(1f, 1f, 1f), detail.transform.position), 0.01f, "Деталь має повернутися на старт.");
        }

        [UnityTest]
        public IEnumerator ReturnToStart_ThrownTooFar_ReturnsToStart()
        {
            XRGrabInteractable detail = CreateDetail("TestThrown", new Vector3(0f, 1f, 0f));
            var returner = detail.gameObject.AddComponent<ReturnToStart>();
            returner.maxDistance = 10f;
            yield return null;

            Assert.IsFalse(returner.IsLost());
            detail.transform.position = new Vector3(15f, 1f, 0f);
            Assert.IsTrue(returner.IsLost());

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(1, returner.ReturnCount);
            Assert.IsFalse(returner.IsLost());
        }

        // ---------- Сцена ----------

        [UnityTest]
        public IEnumerator Scene_Lab2VR_HasXROriginTeleportGrabAndSocket()
        {
            if (SceneUtility.GetBuildIndexByScenePath(ScenePath) < 0)
                Assert.Ignore($"Сцени {ScenePath} немає в Build Settings. Спочатку запустіть Lab2Builder.BuildAll.");

            SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
            yield return null;
            yield return null;

            loadedScene = SceneManager.GetSceneByPath(ScenePath);
            Assert.IsTrue(loadedScene.isLoaded, "Сцена не завантажилась.");

            // XR Origin з камерою-головою.
            XROrigin[] origins = FindAllInScene<XROrigin>(loadedScene);
            Assert.AreEqual(1, origins.Length, "Має бути рівно один XR Origin.");
            Assert.IsNotNull(origins[0].Camera, "У XR Origin немає камери.");

            // Локомоція: плавний рух, снеп-поворот, телепорт і віньєтка.
            Assert.GreaterOrEqual(FindAllInScene<ContinuousMoveProvider>(loadedScene).Length, 1, "Немає Continuous Move Provider.");
            Assert.GreaterOrEqual(FindAllInScene<SnapTurnProvider>(loadedScene).Length, 1, "Немає Snap Turn Provider.");
            Assert.GreaterOrEqual(FindAllInScene<TeleportationProvider>(loadedScene).Length, 1, "Немає Teleportation Provider.");
            TunnelingVignetteController[] vignettes = FindAllInScene<TunnelingVignetteController>(loadedScene);
            Assert.AreEqual(1, vignettes.Length, "Немає Tunneling Vignette.");
            Assert.GreaterOrEqual(vignettes[0].locomotionVignetteProviders.Count, 3, "Віньєтка не прив'язана до локомоції.");

            // Телепортація.
            TeleportationArea[] areas = FindAllInScene<TeleportationArea>(loadedScene);
            Assert.GreaterOrEqual(areas.Length, 1, "Немає Teleportation Area.");
            TeleportationAnchor[] anchors = FindAllInScene<TeleportationAnchor>(loadedScene);
            Assert.GreaterOrEqual(anchors.Length, 2, "Має бути щонайменше 2 Teleportation Anchor.");
            foreach (TeleportationAnchor anchor in anchors)
                Assert.AreEqual(TeleportLayer, anchor.interactionLayers.value, anchor.name + ": шар взаємодії має бути Teleport.");

            // Деталі, які можна брати й кидати.
            XRGrabInteractable[] grabbables = FindAllInScene<XRGrabInteractable>(loadedScene);
            Assert.GreaterOrEqual(grabbables.Length, 3, "Має бути щонайменше 3 XRGrabInteractable.");
            foreach (XRGrabInteractable grab in grabbables)
            {
                Assert.IsNotNull(grab.GetComponent<Rigidbody>(), grab.name + ": немає Rigidbody.");
                Assert.IsTrue(grab.throwOnDetach, grab.name + ": має бути увімкнено кидання (Throw On Detach).");
            }

            // Сокет із візуальним відгуком.
            XRSocketInteractor[] sockets = FindAllInScene<XRSocketInteractor>(loadedScene);
            Assert.GreaterOrEqual(sockets.Length, 1, "Немає XRSocketInteractor.");
            var feedback = sockets[0].GetComponent<SnapZoneFeedback>();
            Assert.IsNotNull(feedback, "На сокеті немає SnapZoneFeedback.");
            Assert.IsNotNull(feedback.indicator, "SnapZoneFeedback без індикатора.");
            Assert.IsFalse(feedback.IsOccupied, "На старті зона має бути порожньою.");
        }
    }
}
