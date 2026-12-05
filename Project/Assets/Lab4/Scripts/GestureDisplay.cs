using UnityEngine;

namespace Lab4
{
    /// <summary>
    /// Табло жестів на стіні цеху — видима реакція на обробку суглобів пальців:
    /// текст із жестом і силою щипка для кожної руки, лампа кольору жесту,
    /// смужка сили щипка, а на «великий палець вгору» — зелений знак «OK» на 2 секунди.
    /// </summary>
    public class GestureDisplay : MonoBehaviour
    {
        public HandGestureReader leftHand;
        public HandGestureReader rightHand;

        [Tooltip("Текст табло.")]
        public TextMesh label;

        public Renderer leftLamp;
        public Renderer rightLamp;

        [Tooltip("Смужки сили щипка (масштаб по X = 0..1).")]
        public Transform leftPinchBar;
        public Transform rightPinchBar;

        [Tooltip("Знак «OK», що з'являється на жест «великий палець вгору».")]
        public GameObject okSign;
        public float okSignSeconds = 2f;

        /// <summary>Скільки разів показано «OK» (для тестів).</summary>
        public int ThumbsUpCount { get; private set; }

        private float okSignHideTime;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (okSign != null)
                okSign.SetActive(false);
        }

        private void OnEnable()
        {
            if (leftHand != null) leftHand.GestureChanged += OnGestureChanged;
            if (rightHand != null) rightHand.GestureChanged += OnGestureChanged;
        }

        private void OnDisable()
        {
            if (leftHand != null) leftHand.GestureChanged -= OnGestureChanged;
            if (rightHand != null) rightHand.GestureChanged -= OnGestureChanged;
        }

        private void OnGestureChanged(HandGesture gesture)
        {
            if (gesture != HandGesture.ThumbsUp)
                return;

            ThumbsUpCount++;
            okSignHideTime = Time.time + okSignSeconds;
            if (okSign != null)
                okSign.SetActive(true);
            Debug.Log("[Lab4] Жест «великий палець вгору» — OK!");
        }

        private void Update()
        {
            Refresh();
            if (okSign != null && okSign.activeSelf && Time.time > okSignHideTime)
                okSign.SetActive(false);
        }

        /// <summary>Оновлює текст, лампи та смужки з поточного стану рук.</summary>
        public void Refresh()
        {
            if (label != null)
                label.text = "ЖЕСТИ РУК\n" + Line("Ліва", leftHand) + "\n" + Line("Права", rightHand);

            UpdateHand(leftHand, leftLamp, leftPinchBar);
            UpdateHand(rightHand, rightLamp, rightPinchBar);
        }

        private static string Line(string name, HandGestureReader hand)
        {
            if (hand == null || !hand.IsTracked)
                return name + ": не відстежується";
            return name + ": " + HandGestureMath.DisplayName(hand.CurrentGesture) + " (щипок " + hand.PinchStrength.ToString("0.00") + ")";
        }

        private void UpdateHand(HandGestureReader hand, Renderer lamp, Transform bar)
        {
            bool tracked = hand != null && hand.IsTracked;
            if (lamp != null)
                SetLampColor(lamp, tracked ? GestureColor(hand.CurrentGesture) : new Color(0.2f, 0.2f, 0.2f));

            if (bar != null)
            {
                Vector3 s = bar.localScale;
                s.x = Mathf.Max(0.001f, tracked ? hand.PinchStrength : 0f);
                bar.localScale = s;
            }
        }

        /// <summary>Колір лампи для кожного жесту.</summary>
        public static Color GestureColor(HandGesture gesture)
        {
            switch (gesture)
            {
                case HandGesture.OpenPalm: return new Color(0.2f, 0.6f, 1f);   // синій
                case HandGesture.ThumbsUp: return new Color(0.2f, 0.9f, 0.3f);  // зелений
                case HandGesture.Pinch: return new Color(1f, 0.8f, 0.1f);       // жовтий
                case HandGesture.Point: return Color.white;
                case HandGesture.Fist: return new Color(0.9f, 0.2f, 0.2f);      // червоний
                default: return new Color(0.45f, 0.45f, 0.45f);
            }
        }

        /// <summary>Фарбує лампу і її світіння (емісію) через MaterialPropertyBlock.</summary>
        public void SetLampColor(Renderer lamp, Color color)
        {
            if (block == null)
                block = new MaterialPropertyBlock();
            lamp.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_EmissionColor", color * 1.5f);
            lamp.SetPropertyBlock(block);
        }
    }
}
