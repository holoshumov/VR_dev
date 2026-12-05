using UnityEngine;

namespace Lab3
{
    /// <summary>
    /// Застосовує налаштування з форми до сцени, щоб зміни було видно одразу:
    /// яскравість світла цеху, оберти шпинделя (і чи працює верстат), сигнальна лампа,
    /// матеріал заготовки, табло на верстаті, увімкнення інформаційних карток.
    /// </summary>
    public class WorkshopController : MonoBehaviour
    {
        [Header("Освітлення цеху")]
        public Light[] lights;
        [Tooltip("Початкова яскравість кожного світла (множник форми множиться на неї)")]
        public float[] baseIntensities;

        [Header("Верстат")]
        public MachineSpindle spindle;
        public GameObject beacon;
        public Renderer workpiece;
        public Material[] workpieceMaterials;
        public TextMesh machineDisplay;

        [Header("Картки")]
        public InfoCard infoCard;

        /// <summary>Останні застосовані налаштування.</summary>
        public WorkshopSettings Applied { get; private set; }

        private void Awake()
        {
            CaptureBaseIntensities();
        }

        /// <summary>Запам'ятати початкову яскравість, якщо її не задав Editor-скрипт.</summary>
        public void CaptureBaseIntensities()
        {
            if (lights == null)
                return;
            if (baseIntensities != null && baseIntensities.Length == lights.Length)
                return;

            baseIntensities = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++)
                baseIntensities[i] = lights[i] != null ? lights[i].intensity : 1f;
        }

        public void Apply(WorkshopSettings settings)
        {
            if (settings == null)
                return;
            Applied = settings.Clone();
            CaptureBaseIntensities();

            // 1. Світло: базова яскравість × множник зі слайдера.
            if (lights != null)
            {
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null)
                        lights[i].intensity = baseIntensities[i] * settings.lightIntensity;
                }
            }

            // 2. Верстат: вимкнений верстат не обертається.
            if (spindle != null)
                spindle.rpm = settings.machineOn ? settings.spindleRpm : 0f;

            // 3. Сигнальна лампа.
            if (beacon != null)
                beacon.SetActive(settings.beaconOn);

            // 4. Матеріал заготовки (випадний список).
            if (workpiece != null && workpieceMaterials != null && workpieceMaterials.Length > 0)
            {
                int index = Mathf.Clamp(settings.materialIndex, 0, workpieceMaterials.Length - 1);
                workpiece.sharedMaterial = workpieceMaterials[index];
            }

            // 5. Табло на верстаті.
            if (machineDisplay != null)
                machineDisplay.text = DisplayText(settings);

            // 6. Інформаційні картки.
            if (infoCard != null)
                infoCard.SetCardsEnabled(settings.infoCardsOn);
        }

        /// <summary>Текст табло верстата: стан, оберти, матеріал.</summary>
        public static string DisplayText(WorkshopSettings settings)
        {
            string state = settings.machineOn ? "ПРАЦЮЄ" : "ЗУПИНЕНО";
            float rpm = settings.machineOn ? settings.spindleRpm : 0f;
            string material = WorkshopSettings.MaterialNames[Mathf.Clamp(settings.materialIndex, 0, WorkshopSettings.MaterialNames.Length - 1)];
            return state + "\n" + Mathf.RoundToInt(rpm) + " об/хв\n" + material;
        }
    }
}
