using UnityEngine;

namespace Lab4
{
    /// <summary>Лампа цеху: вмикає/вимикає джерело світла і світіння плафона (керується тумблером).</summary>
    public class LampSwitch : MonoBehaviour
    {
        public Light lampLight;
        public Renderer bulb;
        public Color onColor = new Color(1f, 0.9f, 0.6f);
        public bool IsOn { get; private set; }

        private MaterialPropertyBlock block;

        private void Awake() => SetOn(IsOn);

        public void SetOn(bool on)
        {
            IsOn = on;
            if (lampLight != null)
                lampLight.enabled = on;
            if (bulb != null)
            {
                if (block == null)
                    block = new MaterialPropertyBlock();
                bulb.GetPropertyBlock(block);
                block.SetColor("_BaseColor", on ? onColor : new Color(0.3f, 0.3f, 0.3f));
                block.SetColor("_EmissionColor", on ? onColor * 3f : Color.black);
                bulb.SetPropertyBlock(block);
            }
        }
    }
}
