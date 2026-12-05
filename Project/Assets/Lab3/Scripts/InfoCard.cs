using UnityEngine;
using UnityEngine.UI;

namespace Lab3
{
    /// <summary>
    /// Спливаюча інформаційна картка (World Space Canvas) — одна на всю сцену.
    /// Show() наповнює її даними з <see cref="EquipmentInfo"/> і ставить над об'єктом,
    /// LateUpdate щокадру тримає картку над об'єктом і повертає її «обличчям» до користувача.
    /// Хто саме відкрив картку, запам'ятовується в Owner: закрити її може лише той самий тригер
    /// (інакше вихід променя зі старого об'єкта закрив би картку нового).
    /// </summary>
    public class InfoCard : MonoBehaviour
    {
        [Header("Що показуємо/ховаємо")]
        [Tooltip("Візуальна частина картки (Canvas); вмикається/вимикається")]
        public GameObject cardRoot;

        [Header("Тексти картки")]
        public Text titleText;
        public Text descriptionText;
        public Text specsText;
        public Text hintText;
        public Image accentBar;

        [Header("Кнопка закриття (необов'язково)")]
        public Button closeButton;

        [Header("Розміщення")]
        [Tooltip("Голова користувача (камера XR Origin); якщо порожньо — Camera.main")]
        public Transform head;

        [Tooltip("Глобальний вимикач карток (перемикач «Інформаційні картки» у формі)")]
        public bool cardsEnabled = true;

        /// <summary>Чи показана картка зараз.</summary>
        public bool IsVisible => cardRoot != null && cardRoot.activeSelf;

        /// <summary>Дані, які зараз на картці.</summary>
        public EquipmentInfo CurrentInfo { get; private set; }

        /// <summary>Хто відкрив картку (тригер на об'єкті).</summary>
        public Object Owner { get; private set; }

        /// <summary>Скільки разів картку відкривали (для тестів і журналу).</summary>
        public int ShowCount { get; private set; }

        private Transform anchor;
        private Vector3 anchorOffset;
        private bool listenersAdded;

        private void Start()
        {
            if (closeButton != null && !listenersAdded)
            {
                closeButton.onClick.AddListener(Hide);
                listenersAdded = true;
            }
        }

        /// <summary>
        /// Показати картку з даними info над точкою anchor + offset (offset — у світових координатах).
        /// Повертає false, якщо картки вимкнено у формі або немає даних.
        /// </summary>
        public bool Show(EquipmentInfo info, Transform anchorTransform, Vector3 offset, Object owner = null)
        {
            if (!cardsEnabled || info == null || cardRoot == null)
                return false;

            CurrentInfo = info;
            Owner = owner;
            anchor = anchorTransform;
            anchorOffset = offset;
            ShowCount++;

            if (titleText != null)
                titleText.text = info.equipmentName;
            if (descriptionText != null)
                descriptionText.text = info.description;
            if (specsText != null)
                specsText.text = info.FormatSpecs();
            if (accentBar != null)
                accentBar.color = info.accentColor;

            cardRoot.SetActive(true);
            UpdatePose();
            return true;
        }

        /// <summary>Сховати картку (кнопка «X» або вихід променя з об'єкта).</summary>
        public void Hide()
        {
            if (cardRoot != null)
                cardRoot.SetActive(false);
            CurrentInfo = null;
            Owner = null;
            anchor = null;
        }

        /// <summary>Сховати, лише якщо картку відкрив саме цей власник.</summary>
        public void HideIfOwner(Object owner)
        {
            if (IsVisible && Owner == owner)
                Hide();
        }

        /// <summary>Вимкнути/увімкнути картки (налаштування форми). Вимкнення одразу ховає картку.</summary>
        public void SetCardsEnabled(bool value)
        {
            cardsEnabled = value;
            if (!value)
                Hide();
        }

        private void LateUpdate()
        {
            if (IsVisible)
                UpdatePose();
        }

        /// <summary>Картка над об'єктом і повернута до голови (лише навколо вертикальної осі, щоб текст не «лягав»).</summary>
        public void UpdatePose()
        {
            if (anchor != null)
                transform.position = anchor.position + anchorOffset;

            Transform viewer = head != null ? head : (Camera.main != null ? Camera.main.transform : null);
            if (viewer == null)
                return;

            // Canvas читається з боку -Z, тому його вісь +Z має дивитися ВІД користувача.
            Vector3 away = transform.position - viewer.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
