using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace Lab4.Tests
{
    /// <summary>
    /// PlayMode-тести лабораторної 4: логіка збирання (чистий C#), сокети з перевіркою ID деталі,
    /// кнопки/тумблер/слайдер для пальців, справжній XRPokeInteractor, що «натискає» кнопку, і перевірка сцени Lab4_Hands.
    /// </summary>
    public class Lab4PlayModeTests
    {
        private const string SceneName = "Lab4_Hands";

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
            yield return null;
        }

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        // =====================================================================
        // AssemblyLogic (чистий C#)
        // =====================================================================

        private static AssemblyLogic MakeLogic()
        {
            var logic = new AssemblyLogic();
            logic.AddSlot("Slot_Shaft", "Shaft");
            logic.AddSlot("Slot_Bearing", "Bearing");
            logic.AddSlot("Slot_Gear", "Gear");
            return logic;
        }

        [Test]
        public void Logic_CorrectPart_IsInstalledAndProgressGrows()
        {
            AssemblyLogic logic = MakeLogic();
            var installed = new List<string>();
            var progress = new List<string>();
            logic.PartInstalled += (slot, part) => installed.Add(slot + ":" + part);
            logic.ProgressChanged += (n, m) => progress.Add(n + "/" + m);

            Assert.AreEqual(InstallResult.Installed, logic.TryInstall("Slot_Shaft", "Shaft"));
            Assert.AreEqual(1, logic.InstalledCount);
            Assert.AreEqual(3, logic.TotalCount);
            Assert.AreEqual("Зібрано 1/3", logic.ProgressText);
            Assert.AreEqual("Shaft", logic.GetInstalledPart("Slot_Shaft"));
            CollectionAssert.AreEqual(new[] { "Slot_Shaft:Shaft" }, installed);
            CollectionAssert.AreEqual(new[] { "1/3" }, progress);
            Assert.IsFalse(logic.IsComplete);
        }

        [Test]
        public void Logic_WrongPart_IsRejected()
        {
            AssemblyLogic logic = MakeLogic();
            var rejected = new List<string>();
            logic.PartRejected += (slot, part) => rejected.Add(slot + ":" + part);

            Assert.AreEqual(InstallResult.WrongPart, logic.TryInstall("Slot_Bearing", "Gear"));
            Assert.AreEqual(0, logic.InstalledCount);
            Assert.AreEqual(1, logic.RejectedCount);
            Assert.IsNull(logic.GetInstalledPart("Slot_Bearing"));
            CollectionAssert.AreEqual(new[] { "Slot_Bearing:Gear" }, rejected);
            Assert.AreEqual(InstallResult.UnknownSlot, logic.TryInstall("Slot_Nope", "Gear"));
        }

        [Test]
        public void Logic_OccupiedSlot_CannotTakeSecondPart()
        {
            AssemblyLogic logic = MakeLogic();
            logic.TryInstall("Slot_Gear", "Gear");
            Assert.AreEqual(InstallResult.SlotOccupied, logic.TryInstall("Slot_Gear", "Gear"));
            Assert.AreEqual(1, logic.InstalledCount);
        }

        [Test]
        public void Logic_AllParts_CompletesOnce_ThenDisassembly()
        {
            AssemblyLogic logic = MakeLogic();
            int completed = 0;
            var removed = new List<string>();
            logic.Completed += () => completed++;
            logic.PartRemoved += (slot, part) => removed.Add(part);

            logic.TryInstall("Slot_Shaft", "Shaft");
            logic.TryInstall("Slot_Bearing", "Bearing");
            Assert.AreEqual(0, completed);
            logic.TryInstall("Slot_Gear", "Gear");
            Assert.IsTrue(logic.IsComplete);
            Assert.AreEqual(1, completed);
            Assert.AreEqual("Зібрано 3/3", logic.ProgressText);

            Assert.IsTrue(logic.Remove("Slot_Bearing"));
            Assert.IsFalse(logic.Remove("Slot_Bearing"), "Повторно зняти з порожнього паза не можна.");
            Assert.IsFalse(logic.IsComplete);
            Assert.AreEqual("Зібрано 2/3", logic.ProgressText);
            CollectionAssert.AreEqual(new[] { "Bearing" }, removed);

            logic.TryInstall("Slot_Bearing", "Bearing");
            Assert.AreEqual(2, completed, "Після повторного збирання подія Completed спрацьовує знову.");
        }

        // =====================================================================
        // Пази (PartSocketInteractor + AssemblySlot + AssemblyStation)
        // =====================================================================

        private AssemblySlot CreateSlot(Vector3 position, string slotId, string acceptedPartId)
        {
            GameObject go = Track(new GameObject(slotId));
            go.transform.position = position;
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.1f;
            var socket = go.AddComponent<PartSocketInteractor>();
            socket.acceptedPartId = acceptedPartId;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localScale = new Vector3(0.15f, 0.002f, 0.15f);

            var slot = go.AddComponent<AssemblySlot>();
            slot.slotId = slotId;
            slot.socket = socket;
            slot.indicator = ring.GetComponent<Renderer>();
            return slot;
        }

        private AssemblyStation CreateStation(params AssemblySlot[] slots)
        {
            GameObject go = Track(new GameObject("TestStation"));
            go.SetActive(false);                      // Awake станції — після того, як задано пази
            var station = go.AddComponent<AssemblyStation>();
            station.slots.AddRange(slots);
            go.SetActive(true);
            return station;
        }

        private XRGrabInteractable CreatePart(string partId, Vector3 position)
        {
            GameObject go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.name = partId;
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.05f;
            var rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            go.AddComponent<AssemblyPart>().partId = partId;
            return go.AddComponent<XRGrabInteractable>();
        }

        private static void MoveTo(Component c, Vector3 position)
        {
            var rb = c.GetComponent<Rigidbody>();
            rb.position = position;
            c.transform.position = position;
        }

        private static IEnumerator WaitPhysics(int frames = 6)
        {
            for (int i = 0; i < frames; i++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Socket_CanSelect_OnlyMatchingPartId()
        {
            AssemblySlot slot = CreateSlot(new Vector3(0f, 1f, 0f), "Slot_Gear", "Gear");
            XRGrabInteractable gear = CreatePart("Gear", new Vector3(5f, 1f, 0f));
            XRGrabInteractable bearing = CreatePart("Bearing", new Vector3(-5f, 1f, 0f));
            yield return null;

            Assert.IsTrue(slot.socket.Accepts(gear));
            Assert.IsFalse(slot.socket.Accepts(bearing));
            Assert.IsTrue(slot.socket.CanSelect((IXRSelectInteractable)gear), "Правильна деталь має прийматися.");
            Assert.IsFalse(slot.socket.CanSelect((IXRSelectInteractable)bearing), "Неправильна деталь має відхилятися.");
        }

        [UnityTest]
        public IEnumerator Station_WrongPartRejected_CorrectPartInstalled_ThenDisassembled()
        {
            AssemblySlot slot = CreateSlot(new Vector3(0f, 1f, 0f), "Slot_Bearing", "Bearing");
            AssemblyStation station = CreateStation(slot);
            Vector3 gearStart = new Vector3(2f, 1f, 0f), bearingStart = new Vector3(-2f, 1f, 0f);
            XRGrabInteractable gear = CreatePart("Gear", gearStart);
            XRGrabInteractable bearing = CreatePart("Bearing", bearingStart);
            yield return WaitPhysics(2);
            Assert.AreEqual(1, station.TotalCount);

            // 1. Неправильну деталь (шестерню) поклали в паз підшипника.
            MoveTo(gear, slot.transform.position);
            yield return WaitPhysics();
            Assert.IsFalse(slot.socket.hasSelection, "Шестерня не повинна фіксуватися в пазі підшипника.");
            Assert.AreEqual(SlotVisualState.HoverWrong, slot.VisualState, "Індикатор має стати червоним.");
            Assert.GreaterOrEqual(station.Logic.RejectedCount, 1);
            Assert.AreEqual(0, station.InstalledCount);

            // 2. Прибрали шестерню, поклали підшипник.
            MoveTo(gear, gearStart);
            yield return WaitPhysics();
            Assert.AreEqual(SlotVisualState.Empty, slot.VisualState);
            MoveTo(bearing, slot.transform.position);
            yield return WaitPhysics();
            Assert.IsTrue(slot.socket.hasSelection, "Підшипник має зафіксуватися в своєму пазі.");
            Assert.AreEqual(SlotVisualState.Installed, slot.VisualState);
            Assert.AreEqual(1, station.InstalledCount);
            Assert.IsTrue(station.IsComplete);
            StringAssert.Contains("Зібрано 1/1", station.Logic.ProgressText);

            // 3. Розбирання кнопкою: паз порожній, деталь повернулася на старт.
            station.DisassembleAll();
            yield return WaitPhysics(2);
            Assert.IsFalse(slot.socket.hasSelection, "Після розбирання паз має бути порожнім. Деталь у " + bearing.transform.position);
            Assert.AreEqual(0, station.InstalledCount);
            Assert.IsFalse(station.IsComplete);
            Assert.Less(Vector3.Distance(bearing.transform.position, bearingStart), 0.05f, "Деталь має повернутися на лоток.");
        }

        // =====================================================================
        // Кнопки, тумблер, слайдер
        // =====================================================================

        private XRDirectInteractor CreateHand(Vector3 position)
        {
            GameObject go = Track(new GameObject("TestHand"));
            go.transform.position = position;
            go.AddComponent<SphereCollider>().isTrigger = true;
            return go.AddComponent<XRDirectInteractor>();
        }

        [UnityTest]
        public IEnumerator PokeButton_Select_PressesAndInvokesEvent()
        {
            GameObject go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.transform.position = new Vector3(0f, 1f, 3f);
            var interactable = go.AddComponent<XRSimpleInteractable>();
            var button = go.AddComponent<PokeButton>();
            int invoked = 0;
            button.onPressed.AddListener(() => invoked++);
            XRDirectInteractor hand = CreateHand(new Vector3(5f, 1f, 3f));
            yield return null;

            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)interactable);
            Assert.AreEqual(1, button.PressCount);
            Assert.AreEqual(1, invoked);
            Assert.IsTrue(button.IsPressed);

            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)interactable);
            Assert.IsFalse(button.IsPressed);
        }

        [UnityTest]
        public IEnumerator PokeToggle_TwoPresses_OnThenOff()
        {
            GameObject go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.transform.position = new Vector3(0f, 1f, 3f);
            var interactable = go.AddComponent<XRSimpleInteractable>();
            var lever = new GameObject("Lever").transform;
            lever.SetParent(go.transform, false);
            var toggle = go.AddComponent<PokeToggleSwitch>();
            toggle.lever = lever;
            var states = new List<bool>();
            toggle.onToggled.AddListener(states.Add);
            XRDirectInteractor hand = CreateHand(new Vector3(5f, 1f, 3f));
            yield return null;

            Assert.IsFalse(toggle.isOn);
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)interactable);
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)interactable);
            Assert.IsTrue(toggle.isOn);
            Assert.Less(Quaternion.Angle(lever.localRotation, Quaternion.Euler(-toggle.leverAngle, 0f, 0f)), 0.1f, "Важіль нахилений «увімк».");

            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)interactable);
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)interactable);
            Assert.IsFalse(toggle.isOn);
            CollectionAssert.AreEqual(new[] { true, false }, states);
        }

        [Test]
        public void Slider_ValueFromPoint_ProjectsAndClamps()
        {
            Vector3 a = new Vector3(0f, 1f, 0f), b = new Vector3(0.2f, 1f, 0f);
            Assert.AreEqual(0.5f, PokeSlider.ValueFromPoint(a, b, new Vector3(0.1f, 1.05f, 0.03f)), 1e-4f, "Зсув убік/вгору не впливає.");
            Assert.AreEqual(0f, PokeSlider.ValueFromPoint(a, b, new Vector3(-0.5f, 1f, 0f)), 1e-4f);
            Assert.AreEqual(1f, PokeSlider.ValueFromPoint(a, b, new Vector3(0.9f, 1f, 0f)), 1e-4f);
        }

        [UnityTest]
        public IEnumerator Slider_SelectedByHand_FollowsFingerAndRaisesEvent()
        {
            GameObject root = Track(new GameObject("TestSlider"));
            root.SetActive(false);
            root.transform.position = new Vector3(0f, 1f, 3f);
            var start = new GameObject("Start").transform;
            start.SetParent(root.transform, false);
            var end = new GameObject("End").transform;
            end.SetParent(root.transform, false);
            end.localPosition = new Vector3(0.2f, 0f, 0f);
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.transform.SetParent(root.transform, false);
            handle.transform.localScale = Vector3.one * 0.03f;
            var slider = root.AddComponent<PokeSlider>();
            slider.handle = handle.transform;
            slider.start = start;
            slider.end = end;
            var values = new List<float>();
            slider.onValueChanged.AddListener(values.Add);
            root.SetActive(true);

            XRDirectInteractor hand = CreateHand(new Vector3(0.15f, 1.02f, 3f)); // 75 % довжини
            yield return null;
            Assert.AreEqual(0.5f, slider.Value, 1e-4f, "Початкове значення 0.5.");
            Assert.Less(Vector3.Distance(handle.transform.position, new Vector3(0.1f, 1f, 3f)), 1e-3f);

            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)slider);
            slider.ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase.Dynamic);

            Assert.AreEqual(0.75f, slider.Value, 0.01f);
            Assert.Less(Vector3.Distance(handle.transform.position, new Vector3(0.15f, 1f, 3f)), 0.005f, "Ручка йде за пальцем.");
            Assert.AreEqual(1, values.Count);
        }

        [Test]
        public void SpinningPart_And_Lamp_ReactToControls()
        {
            var go = Track(new GameObject("Motor"));
            var motor = go.AddComponent<SpinningPart>();
            motor.maxDegreesPerSecond = 100f;
            motor.SetSpeed01(0.4f);
            Assert.AreEqual(0f, motor.DegreesPerSecond);
            motor.StartRotation();
            Assert.AreEqual(40f, motor.DegreesPerSecond, 1e-4f);
            motor.StopRotation();
            Assert.IsFalse(motor.isRunning);

            var lampGo = Track(new GameObject("Lamp"));
            var light = lampGo.AddComponent<Light>();
            var lamp = lampGo.AddComponent<LampSwitch>();
            lamp.lampLight = light;
            lamp.SetOn(true);
            Assert.IsTrue(light.enabled);
            lamp.SetOn(false);
            Assert.IsFalse(light.enabled);
        }

        /// <summary>
        /// «Живий» тест Poke: справжній XRPokeInteractor (кінчик пальця) рухається згори вниз крізь кнопку
        /// з XRPokeFilter. Ніяких ручних SelectEnter — натискання визначає сам XRI.
        /// </summary>
        [UnityTest]
        public IEnumerator PokeInteractor_FingerPushesButtonDown_PressesButton()
        {
            GameObject buttonGo = Track(new GameObject("TestPokeButton"));
            buttonGo.SetActive(false);
            buttonGo.transform.position = new Vector3(0f, 1f, 2f);
            var box = buttonGo.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.02f, 0f);
            box.size = new Vector3(0.06f, 0.03f, 0.06f);
            var interactable = buttonGo.AddComponent<XRSimpleInteractable>();
            var filter = buttonGo.AddComponent<XRPokeFilter>();
            filter.pokeInteractable = interactable;
            filter.pokeCollider = box;
            filter.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData
            {
                pokeDirection = PokeAxis.NegativeY,
                enablePokeAngleThreshold = true,
                pokeAngleThreshold = 45f,
            });
            var button = buttonGo.AddComponent<PokeButton>();
            button.interactable = interactable;
            buttonGo.SetActive(true);

            GameObject finger = Track(new GameObject("TestFinger"));
            finger.transform.position = new Vector3(0f, 1.12f, 2f);
            finger.AddComponent<XRPokeInteractor>();
            yield return null;
            yield return null;

            // Палець опускається по 4 мм за кадр від 12 см над кнопкою до її основи.
            for (float y = 1.12f; y >= 0.995f; y -= 0.004f)
            {
                finger.transform.position = new Vector3(0f, y, 2f);
                yield return null;
            }

            Assert.GreaterOrEqual(button.PressCount, 1, "Палець, що пройшов кнопку згори вниз, має її натиснути.");
        }

        // =====================================================================
        // Сцена
        // =====================================================================

        private static T[] FindAllInScene<T>(Scene scene) where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<T>(true));
            return result.ToArray();
        }

        [UnityTest]
        public IEnumerator Scene_Lab4Hands_HasHandsRigSocketsAndPokeControls()
        {
            SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
            yield return null;
            yield return null;
            loadedScene = SceneManager.GetSceneByName(SceneName);
            Assert.IsTrue(loadedScene.IsValid() && loadedScene.isLoaded, "Сцену Lab4_Hands не завантажено (чи є вона в Build Settings?).");

            // Руки: XR Origin, перемикач рук/контролерів, інтерактори рук.
            XROrigin[] origins = FindAllInScene<XROrigin>(loadedScene);
            Assert.AreEqual(1, origins.Length, "Має бути рівно один XR Origin.");
            XRInputModalityManager modality = FindAllInScene<XRInputModalityManager>(loadedScene).FirstOrDefault();
            Assert.IsNotNull(modality, "Немає XRInputModalityManager (перемикання руки/контролери).");
            Assert.IsNotNull(modality.leftHand, "Не задано ліву руку.");
            Assert.IsNotNull(modality.rightHand, "Не задано праву руку.");
            Assert.GreaterOrEqual(modality.leftHand.GetComponentsInChildren<XRPokeInteractor>(true).Length, 1, "Ліва рука без Poke Interactor.");
            Assert.GreaterOrEqual(modality.rightHand.GetComponentsInChildren<XRPokeInteractor>(true).Length, 1, "Права рука без Poke Interactor.");
            Assert.GreaterOrEqual(modality.leftHand.GetComponentsInChildren<NearFarInteractor>(true).Length, 1, "Ліва рука без Near-Far Interactor (щипок).");
            Assert.GreaterOrEqual(modality.rightHand.GetComponentsInChildren<NearFarInteractor>(true).Length, 1, "Права рука без Near-Far Interactor.");
            Assert.GreaterOrEqual(FindAllInScene<XRHandSkeletonDriver>(loadedScene).Length, 2, "Моделі рук мають рухатися за суглобами (XRHandSkeletonDriver).");

            // Жести.
            HandGestureReader[] readers = FindAllInScene<HandGestureReader>(loadedScene);
            Assert.IsTrue(readers.Any(r => r.handedness == Handedness.Left) && readers.Any(r => r.handedness == Handedness.Right));
            GestureDisplay display = FindAllInScene<GestureDisplay>(loadedScene).Single();
            Assert.IsNotNull(display.leftHand);
            Assert.IsNotNull(display.rightHand);
            Assert.IsNotNull(display.label);

            // Збирання: 3 пази з різними ID, для кожного є деталь з таким ID.
            AssemblyStation station = FindAllInScene<AssemblyStation>(loadedScene).Single();
            Assert.AreEqual(3, station.TotalCount);
            PartSocketInteractor[] sockets = FindAllInScene<PartSocketInteractor>(loadedScene);
            Assert.AreEqual(3, sockets.Length);
            Assert.AreEqual(3, sockets.Select(s => s.acceptedPartId).Distinct().Count(), "У кожного паза своя деталь.");
            AssemblyPart[] parts = FindAllInScene<AssemblyPart>(loadedScene);
            foreach (PartSocketInteractor socket in sockets)
            {
                Assert.IsNotNull(socket.GetComponent<AssemblySlot>(), socket.name + " без AssemblySlot");
                AssemblyPart part = parts.SingleOrDefault(p => p.partId == socket.acceptedPartId);
                Assert.IsNotNull(part, "Немає деталі для " + socket.name);
                Assert.IsNotNull(part.GetComponent<XRGrabInteractable>(), part.name + " не можна взяти");
                Assert.IsNotNull(part.GetComponent<Rigidbody>());
            }
            Assert.AreEqual(0, station.InstalledCount, "На старті вузол розібраний.");

            // Пульт: кнопки, тумблери і слайдер — з XRPokeFilter (натискання пальцем).
            PokeButton[] buttons = FindAllInScene<PokeButton>(loadedScene);
            Assert.GreaterOrEqual(buttons.Length, 3);
            foreach (PokeButton b in buttons)
            {
                Assert.IsNotNull(b.GetComponent<XRPokeFilter>(), b.name + " без XRPokeFilter");
                Assert.Greater(b.onPressed.GetPersistentEventCount(), 0, b.name + " ні до чого не під'єднана");
            }
            PokeToggleSwitch[] toggles = FindAllInScene<PokeToggleSwitch>(loadedScene);
            Assert.GreaterOrEqual(toggles.Length, 2);
            Assert.IsTrue(toggles.All(t => t.GetComponent<XRPokeFilter>() != null && t.onToggled.GetPersistentEventCount() > 0));
            PokeSlider slider = FindAllInScene<PokeSlider>(loadedScene).Single();
            Assert.IsNotNull(slider.GetComponent<XRPokeFilter>());
            Assert.Greater(slider.onValueChanged.GetPersistentEventCount(), 0);
        }

#if UNITY_EDITOR
        [Test]
        public void OpenXR_HandTrackingFeatures_EnabledForWindowsAndAndroid()
        {
            foreach (var group in new[] { UnityEditor.BuildTargetGroup.Standalone, UnityEditor.BuildTargetGroup.Android })
            {
                var settings = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                Assert.IsNotNull(settings, "Немає налаштувань OpenXR для " + group);
                var handTracking = settings.GetFeature<UnityEngine.XR.Hands.OpenXR.HandTracking>();
                var aim = settings.GetFeature<UnityEngine.XR.Hands.OpenXR.MetaHandTrackingAim>();
                var profile = settings.GetFeature<UnityEngine.XR.OpenXR.Features.Interactions.HandInteractionProfile>();
                Assert.IsTrue(handTracking != null && handTracking.enabled, "Hand Tracking Subsystem вимкнено: " + group);
                Assert.IsTrue(aim != null && aim.enabled, "Meta Hand Tracking Aim вимкнено: " + group);
                Assert.IsTrue(profile != null && profile.enabled, "Hand Interaction Profile вимкнено: " + group);
            }
        }
#endif
    }
}
