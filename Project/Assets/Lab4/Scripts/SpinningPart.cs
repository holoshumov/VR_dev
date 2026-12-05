using UnityEngine;

namespace Lab4
{
    /// <summary>
    /// Обертова деталь (двигун, вентилятор): крутиться навколо локальної осі, коли увімкнена.
    /// Керується кнопками (Старт/Стоп), тумблером (SetRunning) і слайдером швидкості (SetSpeed01).
    /// </summary>
    public class SpinningPart : MonoBehaviour
    {
        public Vector3 localAxis = Vector3.up;
        [Tooltip("Максимальна швидкість, град/с.")]
        public float maxDegreesPerSecond = 360f;
        [Range(0f, 1f)] public float speed01 = 0.5f;
        public bool isRunning;

        public void StartRotation() => isRunning = true;
        public void StopRotation() => isRunning = false;
        public void SetRunning(bool running) => isRunning = running;
        public void SetSpeed01(float value) => speed01 = Mathf.Clamp01(value);

        public float DegreesPerSecond => isRunning ? speed01 * maxDegreesPerSecond : 0f;

        private void Update()
        {
            if (isRunning)
                transform.Rotate(localAxis, DegreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
