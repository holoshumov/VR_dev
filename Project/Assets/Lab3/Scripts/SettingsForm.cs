using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lab3
{
    /// <summary>
    /// Форма «Налаштування цеху» на планшеті: поле введення, перемикачі, слайдери, випадний список,
    /// кнопки «Зберегти» і «Скинути».
    /// - Будь-яка зміна в UI одразу застосовується до сцени (WorkshopController) — «живий» попередній перегляд.
    /// - «Зберегти» записує значення в PlayerPrefs (JSON), при наступному запуску вони відновлюються в Start.
    /// - «Скинути» повертає типові значення і видаляє збережені.
    /// Компонент стоїть на завжди активному об'єкті «Lab3 Tablet», тому налаштування застосовуються
    /// при старті сцени, навіть якщо планшет ще закритий.
    /// </summary>
    public class SettingsForm : MonoBehaviour
    {
        [Header("Елементи форми")]
        public InputField operatorInput;
        public Toggle machineToggle;
        public Toggle beaconToggle;
        public Toggle infoCardsToggle;
        public Slider rpmSlider;
        public Slider lightSlider;
        public Dropdown materialDropdown;
        public Button saveButton;
        public Button resetButton;

        [Header("Підписи значень і статус")]
        public Text rpmValueText;
        public Text lightValueText;
        public Text statusText;

        [Header("Сцена")]
        public WorkshopController workshop;

        [Header("Збереження")]
        [Tooltip("Ключ PlayerPrefs, під яким зберігається JSON")]
        public string storageKey = SettingsStorage.DefaultKey;

        /// <summary>Подія: налаштування змінились (з UI, після завантаження чи скидання).</summary>
        public event Action<WorkshopSettings> Changed;

        /// <summary>Поточні значення форми (копія).</summary>
        public WorkshopSettings Current => current.Clone();

        /// <summary>Чи є зміни, які ще не збережено.</summary>
        public bool HasUnsavedChanges => current.ToJson() != savedJson;

        private WorkshopSettings current = WorkshopSettings.Defaults();
        private string savedJson = "";
        private bool initialized;
        private bool updatingUI; // поки код сам виставляє значення в UI, події UI ігноруємо

        private void Start()
        {
            Initialize();
        }

        /// <summary>Підписатися на події UI, завантажити збережене і застосувати до сцени. Повторний виклик нічого не робить.</summary>
        public void Initialize()
        {
            if (initialized)
                return;
            initialized = true;

            ConfigureControls();

            if (operatorInput != null) operatorInput.onValueChanged.AddListener(_ => ReadFromUI());
            if (machineToggle != null) machineToggle.onValueChanged.AddListener(_ => ReadFromUI());
            if (beaconToggle != null) beaconToggle.onValueChanged.AddListener(_ => ReadFromUI());
            if (infoCardsToggle != null) infoCardsToggle.onValueChanged.AddListener(_ => ReadFromUI());
            if (rpmSlider != null) rpmSlider.onValueChanged.AddListener(_ => ReadFromUI());
            if (lightSlider != null) lightSlider.onValueChanged.AddListener(_ => ReadFromUI());
            if (materialDropdown != null) materialDropdown.onValueChanged.AddListener(_ => ReadFromUI());
            if (saveButton != null) saveButton.onClick.AddListener(Save);
            if (resetButton != null) resetButton.onClick.AddListener(ResetToDefaults);

            LoadSaved();
        }

        /// <summary>Межі слайдерів і пункти списку беруться з WorkshopSettings (одне джерело правди).</summary>
        private void ConfigureControls()
        {
            if (rpmSlider != null)
            {
                rpmSlider.minValue = WorkshopSettings.MinRpm;
                rpmSlider.maxValue = WorkshopSettings.MaxRpm;
                rpmSlider.wholeNumbers = true;
            }
            if (lightSlider != null)
            {
                lightSlider.minValue = WorkshopSettings.MinLight;
                lightSlider.maxValue = WorkshopSettings.MaxLight;
                lightSlider.wholeNumbers = false;
            }
            if (materialDropdown != null)
            {
                materialDropdown.ClearOptions();
                materialDropdown.AddOptions(new List<string>(WorkshopSettings.MaterialNames));
            }
        }

        /// <summary>Прочитати значення з UI → застосувати до сцени.</summary>
        public void ReadFromUI()
        {
            if (updatingUI)
                return;

            if (operatorInput != null) current.operatorName = operatorInput.text.Trim();
            if (machineToggle != null) current.machineOn = machineToggle.isOn;
            if (beaconToggle != null) current.beaconOn = beaconToggle.isOn;
            if (infoCardsToggle != null) current.infoCardsOn = infoCardsToggle.isOn;
            if (rpmSlider != null) current.spindleRpm = rpmSlider.value;
            if (lightSlider != null) current.lightIntensity = lightSlider.value;
            if (materialDropdown != null) current.materialIndex = materialDropdown.value;

            ApplyToScene();
            SetStatus(HasUnsavedChanges ? "Є незбережені зміни" : "");
        }

        /// <summary>Виставити значення у форму (без подій UI) і застосувати до сцени.</summary>
        public void SetValues(WorkshopSettings settings)
        {
            current = (settings ?? WorkshopSettings.Defaults()).Clone();
            current.Clamp();

            updatingUI = true;
            try
            {
                // SetValueWithoutNotify не викликає onValueChanged — інакше форма «ловила» б сама себе.
                if (operatorInput != null) operatorInput.SetTextWithoutNotify(current.operatorName);
                if (machineToggle != null) machineToggle.SetIsOnWithoutNotify(current.machineOn);
                if (beaconToggle != null) beaconToggle.SetIsOnWithoutNotify(current.beaconOn);
                if (infoCardsToggle != null) infoCardsToggle.SetIsOnWithoutNotify(current.infoCardsOn);
                if (rpmSlider != null) rpmSlider.SetValueWithoutNotify(current.spindleRpm);
                if (lightSlider != null) lightSlider.SetValueWithoutNotify(current.lightIntensity);
                if (materialDropdown != null) materialDropdown.SetValueWithoutNotify(current.materialIndex);
            }
            finally
            {
                updatingUI = false;
            }

            ApplyToScene();
        }

        /// <summary>Кнопка «Зберегти».</summary>
        public void Save()
        {
            ReadFromUI();
            SettingsStorage.Save(current, storageKey);
            savedJson = current.ToJson();
            SetStatus("Збережено о " + DateTime.Now.ToString("HH:mm:ss"));
            Debug.Log("[Lab3] Налаштування збережено: " + savedJson);
        }

        /// <summary>Кнопка «Скинути»: типові значення, збережене видаляється.</summary>
        public void ResetToDefaults()
        {
            SettingsStorage.Clear(storageKey);
            SetValues(WorkshopSettings.Defaults());
            savedJson = current.ToJson();
            SetStatus("Скинуто до типових значень");
            Debug.Log("[Lab3] Налаштування скинуто.");
        }

        /// <summary>Завантажити збережене (або типове) і показати у формі.</summary>
        public void LoadSaved()
        {
            bool hasSaved = SettingsStorage.HasSaved(storageKey);
            SetValues(SettingsStorage.Load(storageKey));
            savedJson = current.ToJson();
            SetStatus(hasSaved ? "Відновлено збережені налаштування" : "Типові налаштування");
        }

        private void ApplyToScene()
        {
            if (rpmValueText != null)
                rpmValueText.text = Mathf.RoundToInt(current.spindleRpm) + " об/хв";
            if (lightValueText != null)
                lightValueText.text = Mathf.RoundToInt(current.lightIntensity * 100f) + " %";

            if (workshop != null)
                workshop.Apply(current);
            Changed?.Invoke(current.Clone());
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
                statusText.text = message;
        }
    }
}
