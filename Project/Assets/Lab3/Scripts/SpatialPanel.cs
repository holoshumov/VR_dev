using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Lab3
{
    /// <summary>
    /// Планшет оператора — World Space Canvas, який відкривається за запитом перед головою користувача.
    /// - Відкрити/закрити: кнопка Menu на лівому контролері (або B на правому), на клавіатурі — U
    ///   (дія Input System toggleAction з кількома прив'язками; налаштовується в Inspector).
    /// - При відкритті панель ставиться на distance метрів перед головою, трохи нижче очей і повертається до користувача.
    /// - «Ледачий» супровід (lazy follow): панель не «прилипає» до погляду, а наздоганяє його, лише коли
    ///   користувач відвернувся більше ніж на followAngle градусів або відійшов далі за followDistance.
    ///   Так її зручно натискати пальцем (poke): нахил голови не зсуває панель.
    /// - Сторінки (вкладки): «Налаштування», «Інструктаж», «Довідка».
    /// </summary>
    public class SpatialPanel : MonoBehaviour
    {
        [Header("Що відкриваємо")]
        [Tooltip("Canvas планшета (вмикається/вимикається)")]
        public GameObject panelRoot;
        [Tooltip("Голова користувача (камера XR Origin)")]
        public Transform head;
        public bool startOpen = false;

        [Header("Відкриття за кнопкою")]
        [Tooltip("Кнопка меню контролера + клавіша U для симулятора")]
        public InputActionProperty toggleAction;

        [Header("Положення перед головою")]
        [Tooltip("Відстань від голови, м (≈ довжина руки, щоб діставати пальцем)")]
        public float distance = 0.5f;
        [Tooltip("Наскільки нижче очей, м")]
        public float heightOffset = -0.15f;

        [Header("Ледачий супровід (lazy follow)")]
        public bool followHead = true;
        [Tooltip("Почати рух, якщо кут між поглядом і панеллю більший, °")]
        public float followAngle = 35f;
        [Tooltip("Почати рух, якщо панель далі від потрібної точки, м")]
        public float followDistance = 0.4f;
        [Tooltip("Швидкість наздоганяння (більше — швидше)")]
        public float followSpeed = 4f;

        [Header("Сторінки і кнопки")]
        public GameObject[] pages = new GameObject[0];
        public Button[] tabButtons = new Button[0];
        public Button closeButton;
        public Toggle followToggle;
        public Color tabNormalColor = new Color(0.22f, 0.27f, 0.36f);
        public Color tabActiveColor = new Color(0.15f, 0.45f, 0.85f);

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
        public int CurrentPage { get; private set; }

        /// <summary>Чи панель зараз рухається за головою.</summary>
        public bool IsFollowing { get; private set; }

        private bool listenersAdded;

        private void OnEnable()
        {
            toggleAction.action?.Enable();
        }

        private void OnDisable()
        {
            // Вимикаємо лише власну (вбудовану) дію; дію з InputActionReference вмикає/вимикає її власник.
            if (toggleAction.reference == null)
                toggleAction.action?.Disable();
        }

        private void Start()
        {
            AddListeners();
            ShowPage(CurrentPage);
            if (startOpen)
                Open();
            else if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        private void AddListeners()
        {
            if (listenersAdded)
                return;
            listenersAdded = true;

            for (int i = 0; i < tabButtons.Length; i++)
            {
                int index = i;
                if (tabButtons[i] != null)
                    tabButtons[i].onClick.AddListener(() => ShowPage(index));
            }
            if (closeButton != null)
                closeButton.onClick.AddListener(Close);
            if (followToggle != null)
            {
                followToggle.SetIsOnWithoutNotify(followHead);
                followToggle.onValueChanged.AddListener(value => followHead = value);
            }
        }

        private void Update()
        {
            InputAction action = toggleAction.action;
            if (action != null && action.WasPressedThisFrame() && !IsTypingText())
                Toggle();
        }

        private void LateUpdate()
        {
            if (IsOpen && followHead)
                FollowHead(Time.deltaTime);
        }

        // ================= Відкриття / закриття =================

        public void Toggle()
        {
            if (IsOpen)
                Close();
            else
                Open();
        }

        public void Open()
        {
            if (panelRoot == null)
                return;
            PlaceInFrontOfHead();
            panelRoot.SetActive(true);
        }

        /// <summary>Відкрити одразу на потрібній сторінці (кнопки на стенді: «Налаштування», «Інструктаж»).</summary>
        public void OpenPage(int page)
        {
            ShowPage(page);
            Open();
        }

        public void Close()
        {
            if (panelRoot != null)
                panelRoot.SetActive(false);
            IsFollowing = false;
        }

        /// <summary>Показати сторінку index, решту сховати; активна вкладка — синя.</summary>
        public void ShowPage(int index)
        {
            if (pages.Length == 0)
                return;
            CurrentPage = Mathf.Clamp(index, 0, pages.Length - 1);
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null)
                    pages[i].SetActive(i == CurrentPage);
            }
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null && tabButtons[i].targetGraphic != null)
                    tabButtons[i].targetGraphic.color = i == CurrentPage ? tabActiveColor : tabNormalColor;
            }
        }

        // ================= Розміщення =================

        private Transform Head => head != null ? head : (Camera.main != null ? Camera.main.transform : null);

        /// <summary>Погляд у горизонтальній площині (без нахилу голови вгору/вниз).</summary>
        private static Vector3 FlatForward(Transform t)
        {
            Vector3 forward = t.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = t.up; // дивимося прямо вниз/вгору — беремо «верх» голови
            forward.y = 0f;
            return forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
        }

        /// <summary>Де має бути панель: distance м перед головою, на heightOffset нижче очей.</summary>
        public void GetTargetPose(out Vector3 position, out Quaternion rotation)
        {
            Transform h = Head;
            if (h == null)
            {
                position = transform.position;
                rotation = transform.rotation;
                return;
            }

            Vector3 forward = FlatForward(h);
            position = h.position + forward * distance + Vector3.up * heightOffset;
            // Вісь +Z Canvas дивиться ВІД голови — тоді текст читається правильно; панель трохи нахилена до очей.
            rotation = Quaternion.LookRotation(position - h.position, Vector3.up);
        }

        /// <summary>Миттєво поставити панель перед головою.</summary>
        public void PlaceInFrontOfHead()
        {
            GetTargetPose(out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
            IsFollowing = false;
        }

        /// <summary>
        /// Ледачий супровід: якщо панель «відстала» (кут чи відстань більші за пороги) — плавно наздоганяємо,
        /// доки не опинимося майже в цільовій точці; інакше стоїмо на місці.
        /// </summary>
        public void FollowHead(float deltaTime)
        {
            Transform h = Head;
            if (h == null)
                return;

            GetTargetPose(out Vector3 targetPosition, out Quaternion targetRotation);

            if (!IsFollowing)
            {
                Vector3 toPanel = transform.position - h.position;
                toPanel.y = 0f;
                float angle = toPanel.sqrMagnitude > 0.0001f ? Vector3.Angle(FlatForward(h), toPanel) : 0f;
                float offset = Vector3.Distance(transform.position, targetPosition);
                IsFollowing = angle > followAngle || offset > followDistance;
            }

            if (!IsFollowing)
                return;

            // Експоненційне згладжування: за кадр проходимо частку t шляху (незалежно від FPS).
            float t = 1f - Mathf.Exp(-followSpeed * deltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, targetPosition, t),
                Quaternion.Slerp(transform.rotation, targetRotation, t));

            if (Vector3.Distance(transform.position, targetPosition) < 0.02f &&
                Quaternion.Angle(transform.rotation, targetRotation) < 2f)
                IsFollowing = false; // наздогнали
        }

        /// <summary>Під час введення тексту в поле клавіша U не повинна закривати панель.</summary>
        private static bool IsTypingText()
        {
            EventSystem es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null)
                return false;
            InputField field = es.currentSelectedGameObject.GetComponent<InputField>();
            return field != null && field.isFocused;
        }
    }
}
