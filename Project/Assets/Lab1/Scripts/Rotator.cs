using UnityEngine;

namespace Lab1
{
    /// <summary>
    /// Проста анімація: обертання навколо осі та (за бажанням) погойдування вгору-вниз.
    /// </summary>
    public class Rotator : MonoBehaviour
    {
        /// <summary>Вісь обертання (у локальних координатах).</summary>
        public Vector3 axis = Vector3.up;

        /// <summary>Швидкість обертання, градусів за секунду.</summary>
        public float degreesPerSecond = 90f;

        /// <summary>Амплітуда погойдування по Y (0 — без погойдування).</summary>
        public float bobAmplitude = 0f;

        /// <summary>Частота погойдування, коливань за секунду.</summary>
        public float bobFrequency = 1f;

        private Vector3 startLocalPosition;

        private void Start()
        {
            startLocalPosition = transform.localPosition;
        }

        private void Update()
        {
            // Множимо на Time.deltaTime, щоб швидкість не залежала від FPS.
            transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);

            if (bobAmplitude != 0f)
            {
                Vector3 position = startLocalPosition;
                position.y += Mathf.Sin(Time.time * bobFrequency * 2f * Mathf.PI) * bobAmplitude;
                transform.localPosition = position;
            }
        }
    }
}
