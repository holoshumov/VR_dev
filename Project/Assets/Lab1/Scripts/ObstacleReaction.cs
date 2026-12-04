using System.Collections;
using UnityEngine;

namespace Lab1
{
    /// <summary>
    /// Реакція ящика на удар гравця: рахує удари і ненадовго фарбується в інший колір.
    /// Колір змінюється через MaterialPropertyBlock, тому спільний матеріал не псується.
    /// </summary>
    public class ObstacleReaction : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit
        private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in Standard

        /// <summary>Колір «спалаху» при ударі.</summary>
        public Color hitColor = Color.red;

        /// <summary>Тривалість спалаху, с.</summary>
        public float flashTime = 0.3f;

        /// <summary>Скільки разів у ящик вдарили.</summary>
        public int HitCount { get; private set; }

        private Renderer targetRenderer;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            targetRenderer = GetComponentInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        /// <summary>Зарахувати удар і запустити спалах кольору.</summary>
        public void Hit()
        {
            HitCount++;

            // Корутину можна запустити лише на активному об'єкті з Renderer.
            if (!isActiveAndEnabled || targetRenderer == null)
            {
                return;
            }

            // Якщо в матеріалі немає властивості кольору — просто рахуємо удар.
            if (TryGetColorProperty(out int colorId))
            {
                StopAllCoroutines();
                StartCoroutine(Flash(colorId));
            }
        }

        private IEnumerator Flash(int colorId)
        {
            block.Clear();
            block.SetColor(colorId, hitColor);
            targetRenderer.SetPropertyBlock(block);

            yield return new WaitForSeconds(flashTime);

            // Порожній блок = повернення до кольору з матеріалу.
            block.Clear();
            targetRenderer.SetPropertyBlock(block);
        }

        /// <summary>Шукає в матеріалі властивість кольору (_BaseColor або _Color).</summary>
        private bool TryGetColorProperty(out int colorId)
        {
            Material material = targetRenderer.sharedMaterial;
            colorId = 0;
            if (material == null)
            {
                return false;
            }

            if (material.HasProperty(BaseColorId))
            {
                colorId = BaseColorId;
                return true;
            }

            if (material.HasProperty(ColorId))
            {
                colorId = ColorId;
                return true;
            }

            return false;
        }
    }
}
