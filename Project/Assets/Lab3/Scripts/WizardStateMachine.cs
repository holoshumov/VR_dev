using System;
using System.Collections.Generic;
using System.Globalization;

namespace Lab3
{
    /// <summary>
    /// Звіт про проходження інструктажу. Контракт для лаби 5 (відправка JSON на сервер):
    /// поля публічні, клас [Serializable], тому JsonUtility.ToJson(report) дає готовий JSON.
    /// </summary>
    [Serializable]
    public class WizardReport
    {
        public string userId;
        public string startedAtUtc;
        public float durationSeconds;
        public int totalQuestions;
        public int correctAnswers;
        public int mistakes;
        public List<string> stepLog = new();
    }

    /// <summary>Один екран візарда: інформаційний (без варіантів) або питання з варіантами відповіді.</summary>
    [Serializable]
    public class WizardStepData
    {
        public string title;
        [UnityEngine.TextArea(2, 6)] public string text;
        public string[] options = new string[0];
        [UnityEngine.Tooltip("Індекс правильного варіанта; -1 — інформаційний крок без питання")]
        public int correctOption = -1;
        [UnityEngine.TextArea(1, 4)] public string explanation;

        public bool IsQuestion => options != null && options.Length > 0 && correctOption >= 0 && correctOption < options.Length;

        public static WizardStepData Info(string title, string text) =>
            new WizardStepData { title = title, text = text };

        public static WizardStepData Question(string title, string text, int correct, string explanation, params string[] options) =>
            new WizardStepData { title = title, text = text, options = options, correctOption = correct, explanation = explanation };
    }

    public enum WizardState
    {
        NotStarted,
        InProgress,
        Finished
    }

    public enum AnswerResult
    {
        Ignored, // не питання, вже відповіли, або візард не запущено
        Correct,
        Wrong
    }

    /// <summary>
    /// Скінченний автомат (state machine) покрокового інструктажу — без Unity-об'єктів, тому легко тестується.
    ///
    /// Стани: NotStarted → (Start) → InProgress [крок 0 … N-1] → (Next на останньому кроці) → Finished.
    /// Переходи всередині InProgress:
    /// - Next: на наступний крок; на кроці-питанні — лише після правильної відповіді;
    /// - Back: на попередній крок (відповіді вже зараховані, повторно не рахуються);
    /// - Submit(i): перевірка відповіді. Неправильна → mistakes++ і можна пробувати ще;
    ///   правильна → крок «пройдено», а якщо з першої спроби — correctAnswers++.
    /// Після Finished формується WizardReport і викликається подія Finished.
    /// </summary>
    public class WizardStateMachine
    {
        private readonly List<WizardStepData> steps;
        private readonly Func<DateTime> clock;
        private readonly List<string> log = new List<string>();

        private bool[] answered;      // на крок-питання вже відповіли правильно
        private bool[] hadMistake;    // на кроці була хоча б одна помилка
        private List<int>[] wrongChoices; // які неправильні варіанти вже обирали (для підсвічування)
        private DateTime startedAt;

        public WizardState State { get; private set; } = WizardState.NotStarted;

        /// <summary>Номер кроку від 0; після завершення дорівнює StepCount (екран результату).</summary>
        public int CurrentStep { get; private set; }

        public int StepCount => steps.Count;
        public int TotalQuestions { get; }
        public int CorrectAnswers { get; private set; }
        public int Mistakes { get; private set; }
        public string UserId { get; private set; } = "";

        /// <summary>Звіт (з'являється після завершення).</summary>
        public WizardReport Report { get; private set; }

        public event Action<WizardReport> Finished;

        public WizardStateMachine(IList<WizardStepData> steps, Func<DateTime> utcClock = null)
        {
            if (steps == null || steps.Count == 0)
                throw new ArgumentException("Візард має містити хоча б один крок.", nameof(steps));

            this.steps = new List<WizardStepData>(steps);
            clock = utcClock ?? (() => DateTime.UtcNow);

            foreach (WizardStepData step in this.steps)
            {
                if (step.IsQuestion)
                    TotalQuestions++;
            }
        }

        public bool IsFinished => State == WizardState.Finished;

        /// <summary>Поточний крок (null, якщо візард не запущено або завершено).</summary>
        public WizardStepData Current => State == WizardState.InProgress ? steps[CurrentStep] : null;

        public WizardStepData GetStep(int index) => steps[index];

        public bool IsAnswered(int step) => answered != null && answered[step];

        /// <summary>Неправильні варіанти, які вже обирали на кроці.</summary>
        public IReadOnlyList<int> WrongChoices(int step) =>
            wrongChoices != null ? wrongChoices[step] : (IReadOnlyList<int>)Array.Empty<int>();

        public bool CanGoNext => State == WizardState.InProgress && (!steps[CurrentStep].IsQuestion || answered[CurrentStep]);
        public bool CanGoBack => State == WizardState.InProgress && CurrentStep > 0;

        /// <summary>Почати (або почати заново): усе обнуляється, засікається час.</summary>
        public void Start(string userId)
        {
            UserId = string.IsNullOrWhiteSpace(userId) ? "anonymous" : userId.Trim();
            startedAt = clock();
            State = WizardState.InProgress;
            CurrentStep = 0;
            CorrectAnswers = 0;
            Mistakes = 0;
            Report = null;
            log.Clear();

            answered = new bool[steps.Count];
            hadMistake = new bool[steps.Count];
            wrongChoices = new List<int>[steps.Count];
            for (int i = 0; i < steps.Count; i++)
                wrongChoices[i] = new List<int>();

            Log("Старт інструктажу, оператор: " + UserId);
        }

        /// <summary>Перевірити відповідь на поточне питання.</summary>
        public AnswerResult Submit(int optionIndex)
        {
            WizardStepData step = Current;
            if (step == null || !step.IsQuestion || answered[CurrentStep])
                return AnswerResult.Ignored;
            if (optionIndex < 0 || optionIndex >= step.options.Length)
                return AnswerResult.Ignored;

            if (optionIndex == step.correctOption)
            {
                answered[CurrentStep] = true;
                if (!hadMistake[CurrentStep])
                    CorrectAnswers++;
                Log(StepName() + ": варіант " + (optionIndex + 1) + " — правильно");
                return AnswerResult.Correct;
            }

            Mistakes++;
            hadMistake[CurrentStep] = true;
            if (!wrongChoices[CurrentStep].Contains(optionIndex))
                wrongChoices[CurrentStep].Add(optionIndex);
            Log(StepName() + ": варіант " + (optionIndex + 1) + " — помилка");
            return AnswerResult.Wrong;
        }

        /// <summary>Наступний крок; з останнього — завершення. Повертає false, якщо перехід заборонено.</summary>
        public bool Next()
        {
            if (!CanGoNext)
                return false;

            if (CurrentStep < steps.Count - 1)
            {
                CurrentStep++;
                Log("Перехід до кроку " + (CurrentStep + 1));
            }
            else
            {
                Finish();
            }
            return true;
        }

        public bool Back()
        {
            if (!CanGoBack)
                return false;
            CurrentStep--;
            Log("Назад до кроку " + (CurrentStep + 1));
            return true;
        }

        private void Finish()
        {
            State = WizardState.Finished;
            CurrentStep = steps.Count;
            Log("Завершено: правильно з першої спроби " + CorrectAnswers + " з " + TotalQuestions + ", помилок " + Mistakes);

            Report = new WizardReport
            {
                userId = UserId,
                startedAtUtc = startedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                durationSeconds = (float)Math.Round(Elapsed().TotalSeconds, 1),
                totalQuestions = TotalQuestions,
                correctAnswers = CorrectAnswers,
                mistakes = Mistakes,
                stepLog = new List<string>(log)
            };
            Finished?.Invoke(Report);
        }

        /// <summary>Чи складено інструктаж: частка правильних з першої спроби ≥ threshold.</summary>
        public static bool IsPassed(WizardReport report, float threshold = 0.75f)
        {
            if (report == null || report.totalQuestions == 0)
                return false;
            return (float)report.correctAnswers / report.totalQuestions >= threshold - 0.0001f;
        }

        private TimeSpan Elapsed() => clock() - startedAt;

        private string StepName() => "Крок " + (CurrentStep + 1) + " «" + steps[CurrentStep].title + "»";

        private void Log(string message)
        {
            TimeSpan t = Elapsed();
            log.Add("[" + ((int)t.TotalMinutes).ToString("00") + ":" + t.Seconds.ToString("00") + "] " + message);
        }

        /// <summary>Типовий інструктаж з охорони праці для токарного верстата: 1 інформаційний крок + 4 питання.</summary>
        public static List<WizardStepData> CreateDefaultSafetySteps()
        {
            return new List<WizardStepData>
            {
                WizardStepData.Info("Інструктаж з охорони праці",
                    "Перед роботою на токарному верстаті ТВ-16 дайте відповідь на 4 питання.\n" +
                    "Неправильну відповідь можна виправити, але вона рахується як помилка.\n" +
                    "Натисніть «Далі»."),
                WizardStepData.Question("Засоби захисту",
                    "Що обов'язково вдягнути перед роботою на токарному верстаті?", 0,
                    "Окуляри захищають від стружки. Рукавички і вільний одяг може затягнути шпиндель.",
                    "Захисні окуляри", "Рукавички з манжетами", "Широкий халат", "Нічого не потрібно"),
                WizardStepData.Question("Вимірювання",
                    "Коли можна вимірювати деталь штангенциркулем?", 1,
                    "Вимірювати можна лише після повної зупинки шпинделя.",
                    "Під час обертання", "Після повної зупинки", "На малих обертах", "Будь-коли"),
                WizardStepData.Question("Несправність",
                    "Верстат почав сильно вібрувати і шуміти. Що робити?", 2,
                    "Аварійна зупинка (червона кнопка) і повідомлення майстру.",
                    "Працювати далі", "Збільшити оберти", "Аварійна зупинка, сказати майстру", "Зняти кожух"),
                WizardStepData.Question("Прибирання стружки",
                    "Як правильно прибирати стружку з верстата?", 2,
                    "Лише щіткою або гачком і лише на зупиненому верстаті.",
                    "Рукою", "Продути повітрям", "Щіткою чи гачком після зупинки", "Ганчіркою під час роботи"),
            };
        }
    }
}
