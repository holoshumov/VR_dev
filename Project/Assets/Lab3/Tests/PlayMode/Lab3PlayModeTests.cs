using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace Lab3.Tests
{
    /// <summary>
    /// Тести лабораторної 3:
    /// - WizardStateMachine — чистий C#: кроки, перевірка відповідей, звіт (звичайні [Test]);
    /// - SafetyWizard, SettingsForm, InfoCard, SpatialPanel — компоненти з UI, створеним у коді ([UnityTest]);
    /// - сцена Lab3_SpatialUI — що в ній є все потрібне для XR-взаємодії з UI.
    /// </summary>
    public class Lab3PlayModeTests
    {
        private const string SceneName = "Lab3_SpatialUI";
        private const string ScenePath = "Assets/Lab3/Scenes/Lab3_SpatialUI.unity";
        private const string TestKey = "Lab3.Tests.WorkshopSettings";

        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<Object> createdAssets = new List<Object>();
        private Scene loadedScene;

        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.DeleteKey(TestKey);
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
            foreach (Object asset in createdAssets)
            {
                if (asset != null)
                    Object.Destroy(asset);
            }
            createdAssets.Clear();
            PlayerPrefs.DeleteKey(TestKey);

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

        /// <summary>Годинник, що «йде» на step секунд при кожному зверненні — тривалість передбачувана.</summary>
        private static Func<DateTime> FakeClock(DateTime start, double stepSeconds)
        {
            int calls = 0;
            return () => start.AddSeconds(stepSeconds * calls++);
        }

        private static readonly DateTime T0 = new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);

        // =====================================================================
        // WizardStateMachine (чиста логіка)
        // =====================================================================

        [Test]
        public void Wizard_DefaultSteps_HaveIntroAndFourQuestions()
        {
            List<WizardStepData> steps = WizardStateMachine.CreateDefaultSafetySteps();
            var machine = new WizardStateMachine(steps);

            Assert.AreEqual(5, machine.StepCount);
            Assert.AreEqual(4, machine.TotalQuestions);
            Assert.IsFalse(steps[0].IsQuestion, "Перший крок — інформаційний.");
            Assert.AreEqual(WizardState.NotStarted, machine.State);
            Assert.AreEqual(AnswerResult.Ignored, machine.Submit(0), "До старту відповіді не приймаються.");
            Assert.IsFalse(machine.Next());
        }

        [Test]
        public void Wizard_NextIsBlockedUntilCorrectAnswer_BackReturns()
        {
            var machine = new WizardStateMachine(WizardStateMachine.CreateDefaultSafetySteps(), FakeClock(T0, 1));
            machine.Start("tester");

            Assert.AreEqual(0, machine.CurrentStep);
            Assert.AreEqual(AnswerResult.Ignored, machine.Submit(0), "Інформаційний крок без питання.");
            Assert.IsTrue(machine.CanGoNext);
            Assert.IsFalse(machine.CanGoBack, "З першого кроку назад не можна.");
            Assert.IsTrue(machine.Next());

            // Питання 1: поки немає правильної відповіді — далі не пускає.
            Assert.AreEqual(1, machine.CurrentStep);
            Assert.IsFalse(machine.CanGoNext);
            Assert.IsFalse(machine.Next());
            Assert.AreEqual(1, machine.CurrentStep);

            Assert.AreEqual(AnswerResult.Wrong, machine.Submit(3));
            Assert.IsFalse(machine.CanGoNext);
            Assert.AreEqual(AnswerResult.Correct, machine.Submit(0));
            Assert.IsTrue(machine.CanGoNext);
            Assert.AreEqual(AnswerResult.Ignored, machine.Submit(1), "Після правильної відповіді крок закрито.");

            Assert.IsTrue(machine.Back());
            Assert.AreEqual(0, machine.CurrentStep);
            Assert.IsTrue(machine.Next());
            Assert.IsTrue(machine.IsAnswered(1), "Відповідь зберігається після повернення.");
            Assert.IsTrue(machine.CanGoNext);
        }

        [Test]
        public void Wizard_AnswerChecking_CountsFirstTryCorrectAndMistakes()
        {
            var machine = new WizardStateMachine(WizardStateMachine.CreateDefaultSafetySteps(), FakeClock(T0, 1));
            machine.Start("tester");
            machine.Next();

            // Питання 1: дві помилки, потім правильно → не зараховується як «з першої спроби».
            Assert.AreEqual(AnswerResult.Wrong, machine.Submit(1));
            Assert.AreEqual(AnswerResult.Wrong, machine.Submit(2));
            Assert.AreEqual(AnswerResult.Correct, machine.Submit(0));
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, machine.WrongChoices(1));
            machine.Next();

            // Питання 2–4: правильно з першої спроби.
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(AnswerResult.Correct, machine.Submit(machine.Current.correctOption));
                machine.Next();
            }

            Assert.IsTrue(machine.IsFinished);
            Assert.AreEqual(machine.StepCount, machine.CurrentStep, "Після завершення — екран результату.");
            Assert.AreEqual(3, machine.CorrectAnswers);
            Assert.AreEqual(2, machine.Mistakes);
            Assert.AreEqual(AnswerResult.Ignored, machine.Submit(0), "Після завершення відповіді не приймаються.");
            Assert.IsTrue(WizardStateMachine.IsPassed(machine.Report, 0.75f), "3 з 4 = 75 % — складено.");
            Assert.IsFalse(WizardStateMachine.IsPassed(machine.Report, 0.8f));
        }

        [Test]
        public void Wizard_Report_HasAllFieldsAndSerializesToJson()
        {
            var machine = new WizardStateMachine(WizardStateMachine.CreateDefaultSafetySteps(), FakeClock(T0, 2));
            WizardReport fromEvent = null;
            int events = 0;
            machine.Finished += r => { fromEvent = r; events++; };

            machine.Start("  operator-7  ");
            machine.Next();
            machine.Submit(2); // помилка
            machine.Submit(0);
            while (!machine.IsFinished)
            {
                if (machine.Current.IsQuestion)
                    machine.Submit(machine.Current.correctOption);
                machine.Next();
            }

            WizardReport report = machine.Report;
            Assert.AreEqual(1, events, "Подія Finished — рівно один раз.");
            Assert.AreSame(report, fromEvent);
            Assert.AreEqual("operator-7", report.userId, "Пробіли по краях обрізаються.");
            Assert.AreEqual("2026-12-05T10:00:00Z", report.startedAtUtc);
            Assert.Greater(report.durationSeconds, 0f);
            Assert.AreEqual(4, report.totalQuestions);
            Assert.AreEqual(3, report.correctAnswers);
            Assert.AreEqual(1, report.mistakes);
            Assert.GreaterOrEqual(report.stepLog.Count, 6);
            StringAssert.Contains("помилка", string.Join("\n", report.stepLog));
            StringAssert.StartsWith("[00:", report.stepLog[0]);

            string json = JsonUtility.ToJson(report);
            foreach (string field in new[] { "userId", "startedAtUtc", "durationSeconds", "totalQuestions", "correctAnswers", "mistakes", "stepLog" })
                StringAssert.Contains("\"" + field + "\"", json);
            WizardReport back = JsonUtility.FromJson<WizardReport>(json);
            Assert.AreEqual(report.correctAnswers, back.correctAnswers);
            Assert.AreEqual(report.stepLog.Count, back.stepLog.Count);
        }

        [Test]
        public void Wizard_Restart_ResetsCounters()
        {
            var machine = new WizardStateMachine(WizardStateMachine.CreateDefaultSafetySteps(), FakeClock(T0, 1));
            machine.Start("a");
            machine.Next();
            machine.Submit(3);
            Assert.AreEqual(1, machine.Mistakes);

            machine.Start("b");
            Assert.AreEqual(0, machine.Mistakes);
            Assert.AreEqual(0, machine.CurrentStep);
            Assert.IsNull(machine.Report);
            Assert.AreEqual("b", machine.UserId);
        }

        // =====================================================================
        // SafetyWizard (компонент + UI)
        // =====================================================================

        private SafetyWizard CreateWizardWithUI(out Transform canvas)
        {
            canvas = CreateCanvas("WizardCanvas").transform;
            var wizard = Track(new GameObject("TestWizard")).AddComponent<SafetyWizard>();
            wizard.saveReportToFile = false;
            wizard.progressText = CreateText(canvas);
            wizard.titleText = CreateText(canvas);
            wizard.bodyText = CreateText(canvas);
            wizard.feedbackText = CreateText(canvas);
            wizard.optionButtons = new Button[4];
            for (int i = 0; i < 4; i++)
                wizard.optionButtons[i] = CreateButton(canvas);
            wizard.backButton = CreateButton(canvas);
            wizard.nextButton = CreateButton(canvas);
            wizard.startButton = CreateButton(canvas);
            wizard.SetClock(FakeClock(T0, 1));
            return wizard;
        }

        [UnityTest]
        public IEnumerator SafetyWizard_ButtonsDriveWizard_AndCompletedFiresWithReport()
        {
            SafetyWizard wizard = CreateWizardWithUI(out _);
            yield return null; // Start: підписка на кнопки

            WizardReport completed = null;
            wizard.Completed += r => completed = r;

            Assert.IsFalse(wizard.IsFinished);
            Assert.IsNull(wizard.LastReport);
            Assert.IsTrue(wizard.startButton.gameObject.activeSelf, "До старту видно кнопку «Почати».");

            wizard.startButton.onClick.Invoke();
            Assert.AreEqual(0, wizard.CurrentStep);
            Assert.IsFalse(wizard.optionButtons[0].gameObject.activeSelf, "На інформаційному кроці варіантів немає.");

            wizard.nextButton.onClick.Invoke();
            Assert.AreEqual(1, wizard.CurrentStep);
            Assert.IsTrue(wizard.optionButtons[0].gameObject.activeSelf);
            Assert.IsFalse(wizard.nextButton.interactable, "«Далі» неактивна до правильної відповіді.");

            // Неправильна відповідь — червона кнопка; правильна — зелена, «Далі» активна.
            wizard.optionButtons[3].onClick.Invoke();
            Assert.AreEqual(wizard.optionWrongColor, wizard.optionButtons[3].targetGraphic.color);
            StringAssert.Contains("Неправильно", wizard.feedbackText.text);

            Assert.IsTrue(wizard.SubmitAnswer(0));
            Assert.AreEqual(wizard.optionCorrectColor, wizard.optionButtons[0].targetGraphic.color);
            Assert.IsTrue(wizard.nextButton.interactable);

            wizard.Next();
            while (!wizard.IsFinished)
            {
                WizardStepData step = wizard.Machine.Current;
                if (step.IsQuestion)
                    wizard.optionButtons[step.correctOption].onClick.Invoke();
                wizard.nextButton.onClick.Invoke();
            }

            Assert.IsNotNull(completed, "Подія Completed не спрацювала.");
            Assert.AreSame(completed, wizard.LastReport);
            Assert.AreEqual(3, completed.correctAnswers);
            Assert.AreEqual(1, completed.mistakes);
            Assert.AreEqual("operator", completed.userId, "Без форми — userId за замовчуванням.");
            StringAssert.Contains("ДОПУЩЕНО", wizard.titleText.text);
            Assert.IsTrue(wizard.startButton.gameObject.activeSelf, "На результаті — «Пройти знову».");
        }

        [UnityTest]
        public IEnumerator SafetyWizard_TakesUserIdFromSettingsForm()
        {
            SettingsForm form = CreateForm(out _, out _);
            SafetyWizard wizard = CreateWizardWithUI(out _);
            wizard.settingsForm = form;
            yield return null;

            form.operatorInput.text = "Іваненко";
            wizard.StartWizard();
            Assert.AreEqual("Іваненко", wizard.Machine.UserId);
        }

        // =====================================================================
        // Форма налаштувань: застосування, збереження, скидання
        // =====================================================================

        private WorkshopController CreateWorkshop(out Light light, out MachineSpindle spindle)
        {
            GameObject root = Track(new GameObject("TestWorkshop"));
            light = root.AddComponent<Light>();
            light.intensity = 2f;
            spindle = Track(new GameObject("TestSpindle")).AddComponent<MachineSpindle>();
            var beacon = Track(new GameObject("TestBeacon"));

            var workshop = Track(new GameObject("TestWorkshopController")).AddComponent<WorkshopController>();
            workshop.lights = new[] { light };
            workshop.baseIntensities = new[] { 2f };
            workshop.spindle = spindle;
            workshop.beacon = beacon;
            return workshop;
        }

        private SettingsForm CreateForm(out Light light, out MachineSpindle spindle)
        {
            Transform canvas = CreateCanvas("FormCanvas").transform;
            WorkshopController workshop = CreateWorkshop(out light, out spindle);

            var form = Track(new GameObject("TestForm")).AddComponent<SettingsForm>();
            form.storageKey = TestKey;
            form.workshop = workshop;
            form.operatorInput = Instantiate(DefaultControls.CreateInputField(new DefaultControls.Resources()), canvas).GetComponent<InputField>();
            form.machineToggle = Instantiate(DefaultControls.CreateToggle(new DefaultControls.Resources()), canvas).GetComponent<Toggle>();
            form.beaconToggle = Instantiate(DefaultControls.CreateToggle(new DefaultControls.Resources()), canvas).GetComponent<Toggle>();
            form.infoCardsToggle = Instantiate(DefaultControls.CreateToggle(new DefaultControls.Resources()), canvas).GetComponent<Toggle>();
            form.rpmSlider = Instantiate(DefaultControls.CreateSlider(new DefaultControls.Resources()), canvas).GetComponent<Slider>();
            form.lightSlider = Instantiate(DefaultControls.CreateSlider(new DefaultControls.Resources()), canvas).GetComponent<Slider>();
            form.materialDropdown = Instantiate(DefaultControls.CreateDropdown(new DefaultControls.Resources()), canvas).GetComponent<Dropdown>();
            form.saveButton = CreateButton(canvas);
            form.resetButton = CreateButton(canvas);
            form.statusText = CreateText(canvas);
            form.rpmValueText = CreateText(canvas);
            form.lightValueText = CreateText(canvas);
            return form;
        }

        /// <summary>DefaultControls створює об'єкт у корені сцени; переносимо під canvas і реєструємо для видалення.</summary>
        private GameObject Instantiate(GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, false);
            return go;
        }

        [UnityTest]
        public IEnumerator SettingsForm_UIChanges_AffectSceneImmediately()
        {
            SettingsForm form = CreateForm(out Light light, out MachineSpindle spindle);
            yield return null; // Start → Initialize → типові значення

            WorkshopSettings d = WorkshopSettings.Defaults();
            Assert.AreEqual(d.spindleRpm, spindle.rpm, 0.01f);
            Assert.AreEqual(2f * d.lightIntensity, light.intensity, 0.001f);
            Assert.AreEqual(3, form.materialDropdown.options.Count, "Пункти списку з WorkshopSettings.MaterialNames.");

            form.rpmSlider.value = 800f;
            Assert.AreEqual(800f, spindle.rpm, 0.01f, "Слайдер змінює оберти шпинделя.");
            StringAssert.Contains("800", form.rpmValueText.text);

            form.lightSlider.value = 0.5f;
            Assert.AreEqual(1f, light.intensity, 0.001f, "Слайдер змінює яскравість (2 × 0.5).");

            form.machineToggle.isOn = false;
            Assert.AreEqual(0f, spindle.rpm, "Вимкнений верстат не обертається.");

            form.beaconToggle.isOn = true;
            Assert.IsTrue(form.workshop.beacon.activeSelf, "Перемикач вмикає маячок.");
            Assert.IsTrue(form.HasUnsavedChanges);
        }

        [UnityTest]
        public IEnumerator SettingsForm_SaveAndRestore_ThenReset()
        {
            SettingsForm form = CreateForm(out _, out _);
            yield return null;

            form.operatorInput.text = "Петренко";
            form.rpmSlider.value = 650f;
            form.lightSlider.value = 1.2f;
            form.beaconToggle.isOn = true;
            form.materialDropdown.value = 2;
            form.saveButton.onClick.Invoke();

            Assert.IsTrue(PlayerPrefs.HasKey(TestKey), "Після «Зберегти» в PlayerPrefs є JSON.");
            Assert.IsFalse(form.HasUnsavedChanges);
            StringAssert.Contains("Петренко", PlayerPrefs.GetString(TestKey));

            // «Новий запуск»: друга форма з тим самим ключем відновлює значення.
            SettingsForm restored = CreateForm(out Light light2, out MachineSpindle spindle2);
            yield return null;
            WorkshopSettings r = restored.Current;
            Assert.AreEqual("Петренко", r.operatorName);
            Assert.AreEqual(650f, r.spindleRpm, 0.01f);
            Assert.AreEqual(1.2f, r.lightIntensity, 0.001f);
            Assert.IsTrue(r.beaconOn);
            Assert.AreEqual(2, r.materialIndex);
            Assert.AreEqual("Петренко", restored.operatorInput.text, "Значення показано в UI.");
            Assert.AreEqual(650f, restored.rpmSlider.value, 0.01f);
            Assert.AreEqual(650f, spindle2.rpm, 0.01f, "І застосовано до сцени.");
            Assert.AreEqual(2.4f, light2.intensity, 0.001f);

            // «Скинути»: типові значення, збережене видалено.
            restored.resetButton.onClick.Invoke();
            WorkshopSettings d = WorkshopSettings.Defaults();
            Assert.IsFalse(PlayerPrefs.HasKey(TestKey));
            Assert.AreEqual(d.spindleRpm, restored.rpmSlider.value, 0.01f);
            Assert.AreEqual("", restored.operatorInput.text);
            Assert.AreEqual(d.beaconOn, restored.beaconToggle.isOn);
            Assert.AreEqual(d.spindleRpm, spindle2.rpm, 0.01f);
        }

        [Test]
        public void WorkshopSettings_JsonRoundTripAndBrokenJson()
        {
            var s = new WorkshopSettings { operatorName = "X", spindleRpm = 5000f, lightIntensity = 0f, materialIndex = 9 };
            WorkshopSettings back = WorkshopSettings.FromJson(s.ToJson());
            Assert.AreEqual("X", back.operatorName);
            Assert.AreEqual(WorkshopSettings.MaxRpm, back.spindleRpm, "Значення обмежуються межами.");
            Assert.AreEqual(WorkshopSettings.MinLight, back.lightIntensity);
            Assert.AreEqual(WorkshopSettings.MaterialNames.Length - 1, back.materialIndex);

            WorkshopSettings broken = WorkshopSettings.FromJson("{not json");
            Assert.AreEqual(WorkshopSettings.Defaults().spindleRpm, broken.spindleRpm, "Пошкоджений JSON → типові значення.");
        }

        // =====================================================================
        // Інформаційні картки
        // =====================================================================

        private InfoCard CreateCard()
        {
            GameObject root = Track(new GameObject("TestInfoCard"));
            var card = root.AddComponent<InfoCard>();
            card.cardRoot = new GameObject("CardVisual");
            card.cardRoot.transform.SetParent(root.transform, false);
            Transform canvas = CreateCanvas("CardCanvas").transform;
            card.titleText = CreateText(canvas);
            card.specsText = CreateText(canvas);
            card.cardRoot.SetActive(false);
            return card;
        }

        private EquipmentInfo CreateInfo(string title)
        {
            var info = ScriptableObject.CreateInstance<EquipmentInfo>();
            info.equipmentName = title;
            info.description = "Опис";
            info.specs.Add(new EquipmentInfo.Spec("Потужність", "1,5 кВт"));
            info.specs.Add(new EquipmentInfo.Spec("Маса", "490 кг"));
            createdAssets.Add(info);
            return info;
        }

        private T CreateInteractableObject<T>(string name, Vector3 position, InfoCard card, EquipmentInfo info, out InfoCardTrigger trigger)
            where T : XRBaseInteractable
        {
            GameObject go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.name = name;
            go.transform.position = position;
            if (typeof(T) == typeof(XRGrabInteractable))
                go.AddComponent<Rigidbody>().useGravity = false;
            var interactable = go.AddComponent<T>();
            trigger = go.AddComponent<InfoCardTrigger>();
            trigger.card = card;
            trigger.info = info;
            return interactable;
        }

        private XRDirectInteractor CreateHand(Vector3 position)
        {
            GameObject go = Track(new GameObject("TestHand"));
            go.transform.position = position;
            go.AddComponent<SphereCollider>().isTrigger = true;
            return go.AddComponent<XRDirectInteractor>();
        }

        [Test]
        public void EquipmentInfo_FormatSpecs_OneLinePerSpec()
        {
            EquipmentInfo info = CreateInfo("Верстат");
            Assert.AreEqual("• Потужність: 1,5 кВт\n• Маса: 490 кг", info.FormatSpecs());
        }

        [UnityTest]
        public IEnumerator InfoCard_HoverShowsAndHides_SelectPins()
        {
            XRInteractionManager manager = Track(new GameObject("TestManager")).AddComponent<XRInteractionManager>();
            InfoCard card = CreateCard();
            EquipmentInfo info = CreateInfo("Токарний верстат");
            var machine = CreateInteractableObject<XRSimpleInteractable>("TestMachine", new Vector3(5f, 1f, 0f), card, info, out InfoCardTrigger trigger);
            XRDirectInteractor hand = CreateHand(new Vector3(-5f, 1f, 0f));
            yield return null;

            Assert.IsFalse(card.IsVisible);

            manager.HoverEnter((IXRHoverInteractor)hand, (IXRHoverInteractable)machine);
            Assert.IsTrue(card.IsVisible, "Наведення показує картку.");
            Assert.AreSame(info, card.CurrentInfo);
            Assert.AreEqual("Токарний верстат", card.titleText.text);
            StringAssert.Contains("490 кг", card.specsText.text);
            Assert.Greater(card.transform.position.y, machine.transform.position.y, "Картка над об'єктом.");

            manager.HoverExit((IXRHoverInteractor)hand, (IXRHoverInteractable)machine);
            Assert.IsFalse(card.IsVisible, "Вихід наведення ховає картку.");

            // Select (тригер) закріплює картку: вона лишається після виходу наведення.
            manager.HoverEnter((IXRHoverInteractor)hand, (IXRHoverInteractable)machine);
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)machine);
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)machine);
            manager.HoverExit((IXRHoverInteractor)hand, (IXRHoverInteractable)machine);
            Assert.IsTrue(trigger.IsPinned);
            Assert.IsTrue(card.IsVisible, "Закріплена картка не ховається.");

            // Повторний select відкріплює і ховає.
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)machine);
            Assert.IsFalse(trigger.IsPinned);
            Assert.IsFalse(card.IsVisible);
        }

        [UnityTest]
        public IEnumerator InfoCard_GrabbedDetail_VisibleWhileHeld_IgnoresSocket_AndCanBeDisabled()
        {
            XRInteractionManager manager = Track(new GameObject("TestManager")).AddComponent<XRInteractionManager>();
            InfoCard card = CreateCard();
            var gear = CreateInteractableObject<XRGrabInteractable>("TestGear", new Vector3(5f, 1f, 0f), card, CreateInfo("Шестерня"), out _);
            var other = CreateInteractableObject<XRSimpleInteractable>("TestBench", new Vector3(8f, 1f, 0f), card, CreateInfo("Верстак"), out _);
            XRDirectInteractor hand = CreateHand(new Vector3(-5f, 1f, 0f));

            GameObject socketGo = Track(new GameObject("TestSocket"));
            socketGo.transform.position = new Vector3(-8f, 1f, 0f);
            socketGo.AddComponent<SphereCollider>().isTrigger = true;
            var socket = socketGo.AddComponent<XRSocketInteractor>();
            yield return null;

            // Сокет «наводиться» на деталь — картка не з'являється.
            manager.HoverEnter((IXRHoverInteractor)socket, (IXRHoverInteractable)gear);
            Assert.IsFalse(card.IsVisible, "Події сокета ігноруються.");
            manager.HoverExit((IXRHoverInteractor)socket, (IXRHoverInteractable)gear);

            // Деталь у руці — картка видна і після виходу наведення.
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)gear);
            Assert.IsTrue(card.IsVisible);
            Assert.AreEqual("Шестерня", card.CurrentInfo.equipmentName);
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)gear);
            Assert.IsFalse(card.IsVisible, "Відпустили деталь — картка ховається.");

            // Картку іншого об'єкта не ховає вихід із попереднього (Owner).
            manager.HoverEnter((IXRHoverInteractor)hand, (IXRHoverInteractable)other);
            card.HideIfOwner(gear.GetComponent<InfoCardTrigger>());
            Assert.IsTrue(card.IsVisible);
            manager.HoverExit((IXRHoverInteractor)hand, (IXRHoverInteractable)other);

            // Перемикач «Інформаційні картки» у формі вимикає їх.
            card.SetCardsEnabled(false);
            manager.HoverEnter((IXRHoverInteractor)hand, (IXRHoverInteractable)other);
            Assert.IsFalse(card.IsVisible, "Вимкнені картки не показуються.");
        }

        // =====================================================================
        // Планшет: відкриття перед головою і ледачий супровід
        // =====================================================================

        [UnityTest]
        public IEnumerator SpatialPanel_OpensInFrontOfHead_TogglesAndLazyFollows()
        {
            Transform head = Track(new GameObject("TestHead")).transform;
            head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);

            var panelGo = Track(new GameObject("TestPanel"));
            var panel = panelGo.AddComponent<SpatialPanel>();
            panel.head = head;
            panel.panelRoot = new GameObject("PanelCanvas");
            panel.panelRoot.transform.SetParent(panelGo.transform, false);
            panel.pages = new[] { new GameObject("P0"), new GameObject("P1") };
            yield return null; // Start: панель закрита

            Assert.IsFalse(panel.IsOpen);
            panel.Toggle();
            Assert.IsTrue(panel.IsOpen);

            Vector3 expected = new Vector3(0f, 1.6f + panel.heightOffset, panel.distance);
            Assert.Less(Vector3.Distance(expected, panelGo.transform.position), 0.001f, "Панель перед головою.");
            Assert.Greater(Vector3.Dot(panelGo.transform.forward, Vector3.forward), 0.9f, "Canvas дивиться від користувача (+Z від голови).");

            // Невеликий поворот голови (20°) — панель стоїть (ледачий супровід).
            head.rotation = Quaternion.Euler(0f, 20f, 0f);
            for (int i = 0; i < 10; i++)
                yield return null;
            Assert.Less(Vector3.Distance(expected, panelGo.transform.position), 0.001f, "Поворот < порогу не зсуває панель.");

            // Великий поворот (90° праворуч) — панель наздоганяє погляд.
            head.rotation = Quaternion.Euler(0f, 90f, 0f);
            float timeout = 3f;
            while (timeout > 0f && Vector3.Distance(panelGo.transform.position, new Vector3(panel.distance, 1.6f + panel.heightOffset, 0f)) > 0.05f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            Assert.Less(Vector3.Distance(panelGo.transform.position, new Vector3(panel.distance, 1.6f + panel.heightOffset, 0f)), 0.05f,
                "Панель мала переміститися перед новий напрям погляду.");

            panel.ShowPage(1);
            Assert.IsFalse(panel.pages[0].activeSelf);
            Assert.IsTrue(panel.pages[1].activeSelf);

            panel.Toggle();
            Assert.IsFalse(panel.IsOpen);

            foreach (GameObject p in panel.pages)
                Object.Destroy(p);
        }

        // =====================================================================
        // Сцена
        // =====================================================================

        [UnityTest]
        public IEnumerator Scene_Lab3_HasXRUIRaycastersInputModuleWizardAndCards()
        {
            if (SceneUtility.GetBuildIndexByScenePath(ScenePath) < 0)
                Assert.Ignore($"Сцени {ScenePath} немає в Build Settings. Спочатку запустіть Lab3Builder.BuildAll.");

            SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
            yield return null;
            yield return null;
            loadedScene = SceneManager.GetSceneByPath(ScenePath);
            Assert.IsTrue(loadedScene.isLoaded, "Сцена не завантажилась.");

            Assert.AreEqual(1, FindAll<XROrigin>().Length, "Має бути рівно один XR Origin (з Lab2).");

            // Усі Canvas — World Space з TrackedDeviceGraphicRaycaster і камерою подій.
            Canvas[] canvases = FindAll<Canvas>();
            Assert.GreaterOrEqual(canvases.Length, 3, "Планшет, картка і дошка на стенді.");
            foreach (Canvas canvas in canvases)
            {
                Transform parent = canvas.transform.parent;
                if (parent != null && parent.GetComponentInParent<Canvas>(true) != null)
                    continue; // вкладені Canvas (напр. список Dropdown) успадковують налаштування кореневого
                Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode, canvas.name + ": має бути World Space.");
                Assert.IsNotNull(canvas.GetComponent<TrackedDeviceGraphicRaycaster>(), canvas.name + ": немає TrackedDeviceGraphicRaycaster.");
                Assert.IsNotNull(canvas.worldCamera, canvas.name + ": не задано Event Camera.");
            }

            // EventSystem з XRUIInputModule.
            EventSystem[] systems = FindAll<EventSystem>();
            Assert.AreEqual(1, systems.Length, "Має бути один EventSystem.");
            Assert.IsNotNull(systems[0].GetComponent<XRUIInputModule>(), "На EventSystem немає XRUIInputModule.");

            // Два способи взаємодії з UI: промінь (Near-Far) і дотик (Poke).
            NearFarInteractor[] rays = FindAll<NearFarInteractor>();
            Assert.GreaterOrEqual(rays.Length, 1, "Немає Near-Far (Ray) інтерактора.");
            foreach (NearFarInteractor ray in rays)
                Assert.IsTrue(ray.enableUIInteraction, ray.name + ": UI-взаємодія вимкнена.");
            XRPokeInteractor[] pokes = FindAll<XRPokeInteractor>();
            Assert.GreaterOrEqual(pokes.Length, 1, "Немає Poke інтерактора.");
            foreach (XRPokeInteractor poke in pokes)
                Assert.IsTrue(poke.enableUIInteraction, poke.name + ": UI-взаємодія poke вимкнена.");

            // Планшет.
            SpatialPanel[] panels = FindAll<SpatialPanel>();
            Assert.AreEqual(1, panels.Length);
            SpatialPanel panel = panels[0];
            Assert.IsNotNull(panel.head);
            Assert.IsFalse(panel.IsOpen, "Планшет відкривається лише за запитом.");
            Assert.AreEqual(3, panel.pages.Length);
            var bindings = new List<string>();
            foreach (var b in panel.toggleAction.action.bindings)
                bindings.Add(b.path);
            CollectionAssert.Contains(bindings, "<XRController>{LeftHand}/{MenuButton}", "Кнопка Menu контролера.");
            CollectionAssert.Contains(bindings, "<Keyboard>/u", "Запасна клавіша для симулятора.");

            // Форма.
            SettingsForm form = FindAll<SettingsForm>()[0];
            Assert.IsNotNull(form.operatorInput);
            Assert.IsNotNull(form.machineToggle);
            Assert.IsNotNull(form.rpmSlider);
            Assert.IsNotNull(form.lightSlider);
            Assert.IsNotNull(form.saveButton);
            Assert.IsNotNull(form.resetButton);
            Assert.IsNotNull(form.workshop);
            Assert.Greater(form.workshop.lights.Length, 0);

            // Візард.
            SafetyWizard[] wizards = FindAll<SafetyWizard>();
            Assert.AreEqual(1, wizards.Length, "Немає SafetyWizard.");
            Assert.GreaterOrEqual(wizards[0].Machine.TotalQuestions, 3);
            Assert.AreEqual(4, wizards[0].optionButtons.Length);

            // Картки: верстат, верстак і деталі.
            InfoCardTrigger[] triggers = FindAll<InfoCardTrigger>();
            Assert.GreaterOrEqual(triggers.Length, 6);
            var names = new List<string>();
            foreach (InfoCardTrigger t in triggers)
            {
                Assert.IsNotNull(t.info, t.name + ": немає EquipmentInfo.");
                Assert.IsNotNull(t.card, t.name + ": немає InfoCard.");
                names.Add(t.name);
            }
            CollectionAssert.IsSubsetOf(new[] { "Machine", "Workbench", "Gear" }, names);
            Assert.IsNotNull(GameObject.Find("Workbench").GetComponent<InfoOnlyInteractable>(), "Верстак — лише наведення.");
        }

        // ---------- Допоміжні ----------

        private T[] FindAll<T>() where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in loadedScene.GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<T>(true));
            return result.ToArray();
        }

        private GameObject CreateCanvas(string name)
        {
            GameObject go = Track(new GameObject(name));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            return go;
        }

        private static Text CreateText(Transform parent)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Text>();
        }

        private static Button CreateButton(Transform parent)
        {
            GameObject go = DefaultControls.CreateButton(new DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            return go.GetComponent<Button>();
        }
    }
}
