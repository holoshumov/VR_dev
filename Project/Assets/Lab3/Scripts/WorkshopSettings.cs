using System;
using UnityEngine;

namespace Lab3
{
    /// <summary>
    /// Значення форми «Налаштування цеху». Звичайний C#-клас з [Serializable]:
    /// JsonUtility перетворює його в JSON-рядок і назад (так налаштування зберігаються між запусками).
    /// </summary>
    [Serializable]
    public class WorkshopSettings
    {
        public const float MinRpm = 0f;
        public const float MaxRpm = 1000f;
        public const float MinLight = 0.2f;
        public const float MaxLight = 1.5f;

        /// <summary>Назви матеріалів заготовки (індекс зберігається в materialIndex).</summary>
        public static readonly string[] MaterialNames = { "Сталь", "Алюміній", "Латунь" };

        public string operatorName = "";      // поле введення
        public bool machineOn = true;         // перемикач «Верстат увімкнено»
        public float spindleRpm = 400f;       // слайдер обертів шпинделя, об/хв
        public float lightIntensity = 1f;     // слайдер освітлення (множник: 1 = 100 %)
        public bool beaconOn = false;         // перемикач «Сигнальна лампа»
        public bool infoCardsOn = true;       // перемикач «Інформаційні картки»
        public int materialIndex = 0;         // випадний список «Матеріал заготовки»

        /// <summary>Типові значення (кнопка «Скинути»).</summary>
        public static WorkshopSettings Defaults() => new WorkshopSettings();

        /// <summary>Копія об'єкта (щоб зміни в одній копії не зачіпали іншу).</summary>
        public WorkshopSettings Clone() => (WorkshopSettings)MemberwiseClone();

        /// <summary>Обмежує значення допустимими межами (захист від «зіпсованого» JSON).</summary>
        public void Clamp()
        {
            if (operatorName == null)
                operatorName = "";
            spindleRpm = Mathf.Clamp(spindleRpm, MinRpm, MaxRpm);
            lightIntensity = Mathf.Clamp(lightIntensity, MinLight, MaxLight);
            materialIndex = Mathf.Clamp(materialIndex, 0, MaterialNames.Length - 1);
        }

        public string ToJson() => JsonUtility.ToJson(this);

        public static WorkshopSettings FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return Defaults();
            try
            {
                WorkshopSettings settings = JsonUtility.FromJson<WorkshopSettings>(json) ?? Defaults();
                settings.Clamp();
                return settings;
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("[Lab3] Збережені налаштування пошкоджено — беру типові.");
                return Defaults();
            }
        }
    }

    /// <summary>
    /// Збереження налаштувань у PlayerPrefs (на Windows — реєстр, на Quest/Android — файл застосунку).
    /// Зберігається один рядок JSON під ключем key.
    /// </summary>
    public static class SettingsStorage
    {
        public const string DefaultKey = "Lab3.WorkshopSettings";

        public static void Save(WorkshopSettings settings, string key = DefaultKey)
        {
            PlayerPrefs.SetString(key, settings.ToJson());
            PlayerPrefs.Save(); // записати на диск одразу, а не при виході
        }

        public static bool HasSaved(string key = DefaultKey) => PlayerPrefs.HasKey(key);

        /// <summary>Збережені налаштування або типові, якщо нічого не збережено.</summary>
        public static WorkshopSettings Load(string key = DefaultKey)
        {
            return PlayerPrefs.HasKey(key) ? WorkshopSettings.FromJson(PlayerPrefs.GetString(key)) : WorkshopSettings.Defaults();
        }

        public static void Clear(string key = DefaultKey)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
