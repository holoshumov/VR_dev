using UnityEngine;

namespace Lab3
{
    /// <summary>
    /// Обертання шпинделя верстата (або маячка) із заданою швидкістю в об/хв.
    /// 1 об/хв = 360° за 60 с = 6°/с. Реальні 400 об/хв (2400°/с) на екрані з частотою 72–90 Гц
    /// виглядали б як «стробоскоп» (ефект колеса), тому для наочності обертання сповільнено в visualScale разів.
    /// </summary>
    public class MachineSpindle : MonoBehaviour
    {
        [Tooltip("Швидкість, об/хв (задає форма налаштувань)")]
        public float rpm = 400f;

        [Tooltip("Вісь обертання в локальних координатах")]
        public Vector3 localAxis = Vector3.right;

        [Tooltip("Сповільнення для наочності (0.1 = у 10 разів повільніше за реальне)")]
        public float visualScale = 0.1f;

        /// <summary>Кутова швидкість на екрані, °/с.</summary>
        public float VisualDegreesPerSecond => rpm * 6f * visualScale;

        private void Update()
        {
            if (rpm > 0f)
                transform.Rotate(localAxis, VisualDegreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
