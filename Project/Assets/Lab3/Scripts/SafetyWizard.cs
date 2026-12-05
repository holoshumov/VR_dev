using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Lab3
{
    /// <summary>
    /// Покроковий візард «Інструктаж з охорони праці» на планшеті.
    /// Уся логіка (кроки, перевірка відповідей, звіт) — у <see cref="WizardStateMachine"/>;
    /// цей компонент лише з'єднує її з UI: кнопки викликають методи, а Render() перемальовує екран.
    ///
    /// Публічний API — контракт для лаби 5: StartWizard, SubmitAnswer, Next, Back, CurrentStep, IsFinished,
    /// LastReport і подія Completed (звіт для відправки на сервер).
    /// </summary>
    public class SafetyWizard : MonoBehaviour
    {
        [Header("Кроки (порожньо — типовий інструктаж)")]
        public List<WizardStepData> steps = new List<WizardStepData>();

        [Header("Користувач")]
        [Tooltip("Ідентифікатор, якщо в формі не введено ім'я оператора")]
        public string userId = "operator";
        [Tooltip("Форма налаштувань: звідти береться ім'я оператора")]
        public SettingsForm settingsForm;

        [Header("Результат")]
        [Range(0f, 1f)] public float passThreshold = 0.75f;
        [Tooltip("Зберігати звіт у файл lab3_wizard_report.json (Application.persistentDataPath)")]
        public bool saveReportToFile = true;

        [Header("UI")]
        public Text progressText;
        public Text titleText;
        public Text bodyText;
        public Text feedbackText;
        public Button[] optionButtons = new Button[0];
        public Button backButton;
        public Button nextButton;
        public Button startButton;

        [Header("Кольори варіантів")]
        public Color optionNormalColor = new Color(0.22f, 0.27f, 0.36f);
        public Color optionCorrectColor = new Color(0.20f, 0.65f, 0.30f);
        public Color optionWrongColor = new Color(0.80f, 0.22f, 0.20f);

        /// <summary>Візард завершено, звіт готовий (лаба 5 підписується і відправляє JSON).</summary>
        public event Action<WizardReport> Completed;

        /// <summary>Останній звіт (null, доки візард жодного разу не завершено).</summary>
        public WizardReport LastReport { get; private set; }

        public int CurrentStep => Machine.CurrentStep;
        public bool IsFinished => Machine.IsFinished;

        /// <summary>Шлях до файлу з останнім звітом (порожньо, якщо не зберігався).</summary>
        public string LastReportPath { get; private set; } = "";

        /// <summary>Скінченний автомат (створюється при першому зверненні).</summary>
        public WizardStateMachine Machine
        {
            get
            {
                if (machine == null)
                    CreateMachine();
                return machine;
            }
        }

        private WizardStateMachine machine;
        private Func<DateTime> clock;
        private bool listenersAdded;

        /// <summary>Підміна годинника (для тестів: детермінована тривалість).</summary>
        public void SetClock(Func<DateTime> utcClock)
        {
            clock = utcClock;
            machine = null;
        }

        private void CreateMachine()
        {
            if (steps == null || steps.Count == 0)
                steps = WizardStateMachine.CreateDefaultSafetySteps();
            machine = new WizardStateMachine(steps, clock);
            machine.Finished += OnMachineFinished;
        }

        private void Start()
        {
            AddListeners();
            Render();
        }

        private void AddListeners()
        {
            if (listenersAdded)
                return;
            listenersAdded = true;

            for (int i = 0; i < optionButtons.Length; i++)
            {
                int index = i; // копія для лямбди (інакше всі кнопки отримали б останнє i)
                if (optionButtons[i] != null)
                    optionButtons[i].onClick.AddListener(() => SubmitAnswer(index));
            }
            if (backButton != null) backButton.onClick.AddListener(Back);
            if (nextButton != null) nextButton.onClick.AddListener(Next);
            if (startButton != null) startButton.onClick.AddListener(StartWizard);
        }

        // ================= Публічний API (контракт для лаби 5) =================

        /// <summary>Почати інструктаж (або почати заново).</summary>
        public void StartWizard()
        {
            Machine.Start(ResolveUserId());
            Render();
        }

        /// <summary>Відповісти на поточне питання; true — відповідь правильна.</summary>
        public bool SubmitAnswer(int optionIndex)
        {
            AnswerResult result = Machine.Submit(optionIndex);
            Render(result);
            return result == AnswerResult.Correct;
        }

        public void Next()
        {
            Machine.Next();
            Render();
        }

        public void Back()
        {
            Machine.Back();
            Render();
        }

        // =======================================================================

        private string ResolveUserId()
        {
            if (settingsForm != null)
            {
                string name = settingsForm.Current.operatorName;
                if (!string.IsNullOrWhiteSpace(name))
                    return name;
            }
            return userId;
        }

        private void OnMachineFinished(WizardReport report)
        {
            LastReport = report;
            string json = JsonUtility.ToJson(report, true);
            Debug.Log("[Lab3] Інструктаж завершено. Звіт:\n" + json);

            if (saveReportToFile)
            {
                try
                {
                    LastReportPath = Path.Combine(Application.persistentDataPath, "lab3_wizard_report.json");
                    File.WriteAllText(LastReportPath, json);
                }
                catch (IOException e)
                {
                    Debug.LogWarning("[Lab3] Не вдалося зберегти звіт: " + e.Message);
                    LastReportPath = "";
                }
            }

            Completed?.Invoke(report);
        }

        /// <summary>Перемалювати екран візарда за станом автомата.</summary>
        public void Render(AnswerResult lastAnswer = AnswerResult.Ignored)
        {
            WizardStateMachine m = Machine;

            switch (m.State)
            {
                case WizardState.NotStarted:
                    SetText(progressText, "Інструктаж з охорони праці");
                    SetText(titleText, "Інструктаж не розпочато");
                    SetText(bodyText, "Перед роботою на верстаті пройдіть короткий тест з техніки безпеки (" +
                                      m.TotalQuestions + " питання).\nНатисніть «Почати».");
                    SetText(feedbackText, "");
                    ShowOptions(null, m, -1);
                    SetButton(startButton, true, "Почати");
                    SetButton(backButton, false);
                    SetButton(nextButton, false);
                    break;

                case WizardState.InProgress:
                    WizardStepData step = m.Current;
                    SetText(progressText, "Крок " + (m.CurrentStep + 1) + " з " + m.StepCount +
                                          "   •   помилок: " + m.Mistakes);
                    SetText(titleText, step.title);
                    SetText(bodyText, step.text);
                    ShowOptions(step, m, m.CurrentStep);
                    SetText(feedbackText, FeedbackFor(step, m, lastAnswer));
                    SetButton(startButton, false);
                    SetButton(backButton, true, "Назад", m.CanGoBack);
                    SetButton(nextButton, true, m.CurrentStep == m.StepCount - 1 ? "Завершити" : "Далі", m.CanGoNext);
                    break;

                case WizardState.Finished:
                    WizardReport r = m.Report;
                    bool passed = WizardStateMachine.IsPassed(r, passThreshold);
                    SetText(progressText, "Результат інструктажу");
                    SetText(titleText, passed ? "ДОПУЩЕНО ДО РОБОТИ" : "ПОТРІБНО ПРОЙТИ ЩЕ РАЗ");
                    SetText(bodyText,
                        "Оператор: " + r.userId + "\n" +
                        "Правильно з першої спроби: " + r.correctAnswers + " з " + r.totalQuestions + "\n" +
                        "Помилок: " + r.mistakes + "\n" +
                        "Час: " + r.durationSeconds.ToString("0.0") + " с\n" +
                        "Початок (UTC): " + r.startedAtUtc);
                    SetText(feedbackText, string.IsNullOrEmpty(LastReportPath) ? "" : "Звіт JSON збережено: " + Path.GetFileName(LastReportPath));
                    if (titleText != null)
                        titleText.color = passed ? optionCorrectColor : optionWrongColor;
                    ShowOptions(null, m, -1);
                    SetButton(startButton, true, "Пройти знову");
                    SetButton(backButton, false);
                    SetButton(nextButton, false);
                    return;
            }

            if (titleText != null)
                titleText.color = Color.white;
        }

        private static string FeedbackFor(WizardStepData step, WizardStateMachine m, AnswerResult lastAnswer)
        {
            if (!step.IsQuestion)
                return "";
            if (m.IsAnswered(m.CurrentStep))
                return "Правильно! " + step.explanation;
            if (lastAnswer == AnswerResult.Wrong)
                return "Неправильно, спробуйте ще раз.";
            return "Оберіть відповідь.";
        }

        /// <summary>Кнопки варіантів: текст, колір (зелений — правильний, червоний — помилкові), активність.</summary>
        private void ShowOptions(WizardStepData step, WizardStateMachine m, int stepIndex)
        {
            for (int i = 0; i < optionButtons.Length; i++)
            {
                Button button = optionButtons[i];
                if (button == null)
                    continue;

                bool visible = step != null && step.IsQuestion && i < step.options.Length;
                button.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                Text label = button.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = (i + 1) + ". " + step.options[i];

                bool answered = m.IsAnswered(stepIndex);
                Color color = optionNormalColor;
                if (answered && i == step.correctOption)
                    color = optionCorrectColor;
                else if (Contains(m.WrongChoices(stepIndex), i))
                    color = optionWrongColor;

                if (button.targetGraphic != null)
                    button.targetGraphic.color = color;
                button.interactable = true; // повторне натискання після відповіді просто ігнорується (Submit → Ignored)
            }
        }

        private static bool Contains(IReadOnlyList<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == value)
                    return true;
            }
            return false;
        }

        private static void SetText(Text text, string value)
        {
            if (text != null)
                text.text = value;
        }

        private static void SetButton(Button button, bool visible, string label = null, bool interactable = true)
        {
            if (button == null)
                return;
            button.gameObject.SetActive(visible);
            button.interactable = interactable;
            if (label != null)
            {
                Text text = button.GetComponentInChildren<Text>(true);
                if (text != null)
                    text.text = label;
            }
        }
    }
}
