using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Lab3.EditorTools
{
    /// <summary>
    /// Допоміжні методи для створення UGUI-елементів у World Space (те саме, що GameObject → UI → … у редакторі).
    /// Координати задаються в пікселях Canvas від лівого верхнього кута: x вправо, y вниз.
    /// Розмір у метрах = пікселі × масштаб Canvas (наприклад, 1000 px × 0.0005 = 0.5 м).
    /// </summary>
    public static class Lab3Ui
    {
        public static readonly Color PanelColor = new Color(0.07f, 0.09f, 0.14f, 1f);
        public static readonly Color HeaderColor = new Color(0.11f, 0.15f, 0.23f, 1f);
        public static readonly Color ButtonColor = new Color(0.22f, 0.27f, 0.36f);
        public static readonly Color AccentColor = new Color(0.15f, 0.45f, 0.85f);
        public static readonly Color SaveColor = new Color(0.18f, 0.55f, 0.28f);
        public static readonly Color ResetColor = new Color(0.55f, 0.35f, 0.15f);
        public static readonly Color TextColor = new Color(0.95f, 0.96f, 1f);
        public static readonly Color MutedTextColor = new Color(0.70f, 0.76f, 0.86f);

        private static Font font;
        private static DefaultControls.Resources resources;

        public static Font Font
        {
            get
            {
                if (font == null)
                    font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Стандартні спрайти UGUI (ті самі, що бере меню GameObject → UI).</summary>
        private static DefaultControls.Resources Res
        {
            get
            {
                if (resources.standard == null)
                {
                    resources = new DefaultControls.Resources
                    {
                        standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                        background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                        inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
                        knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                        checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
                        dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
                        mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
                    };
                }
                return resources;
            }
        }

        /// <summary>
        /// World Space Canvas: Canvas + CanvasScaler + TrackedDeviceGraphicRaycaster.
        /// TrackedDeviceGraphicRaycaster — «промінь» для XR: дозволяє натискати UI променем контролера і пальцем (poke).
        /// Звичайний GraphicRaycaster працює лише з мишею/екраном.
        /// </summary>
        public static Canvas CreateWorldCanvas(string name, Transform parent, float widthPx, float heightPx, float metersPerPixel, Camera eventCamera)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("UI");

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eventCamera;

            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(widthPx, heightPx);
            rt.localScale = Vector3.one * metersPerPixel;
            rt.localPosition = Vector3.zero;
            rt.localRotation = Quaternion.identity;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f; // чіткіший текст у World Space
            scaler.referencePixelsPerUnit = 100f;

            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            return (RectTransform)go.transform;
        }

        /// <summary>Позиція й розмір від лівого верхнього кута батька.</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Розтягнути на весь батьківський прямокутник.</summary>
        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static Image CreateImage(string name, Transform parent, float x, float y, float w, float h, Color color, bool raycastTarget = false)
        {
            RectTransform rt = CreateRect(name, parent);
            Place(rt, x, y, w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Res.standard;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        public static Text CreateText(string name, Transform parent, string text, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            RectTransform rt = CreateRect(name, parent);
            Place(rt, x, y, w, h);
            var label = rt.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Шрифт і розмір для всіх Text усередині створеного елемента.</summary>
        private static void StyleTexts(GameObject root, int size, Color color)
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                text.font = Font;
                text.fontSize = size;
                text.color = color;
            }
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        /// <summary>Кольори станів кнопки: множаться на колір Image (normal — білий, тобто «як є»).</summary>
        private static ColorBlock Colors(ColorBlock block)
        {
            block.normalColor = Color.white;
            block.highlightedColor = new Color(0.80f, 0.90f, 1.00f);  // наведення променем/пальцем
            block.pressedColor = new Color(0.65f, 0.75f, 0.90f);
            block.selectedColor = Color.white;
            block.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.7f); // неактивна кнопка (напр. «Далі» до відповіді)
            block.fadeDuration = 0.08f;
            return block;
        }

        public static Button CreateButton(string name, Transform parent, string label, float x, float y, float w, float h, Color color, int fontSize = 28)
        {
            GameObject go = DefaultControls.CreateButton(Res);
            go.name = name;
            go.transform.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place((RectTransform)go.transform, x, y, w, h);

            var button = go.GetComponent<Button>();
            button.targetGraphic.color = color;
            button.colors = Colors(button.colors);

            StyleTexts(go, fontSize, TextColor);
            Text text = go.GetComponentInChildren<Text>(true);
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return button;
        }

        public static Toggle CreateToggle(string name, Transform parent, string label, float x, float y, float w, float h, bool isOn, int fontSize = 28)
        {
            GameObject go = DefaultControls.CreateToggle(Res);
            go.name = name;
            go.transform.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place((RectTransform)go.transform, x, y, w, h);

            var toggle = go.GetComponent<Toggle>();
            toggle.isOn = isOn;
            toggle.colors = Colors(toggle.colors);

            // Квадратик-«галочка» 44×44 зліва, підпис праворуч.
            var background = (RectTransform)go.transform.Find("Background");
            background.anchorMin = new Vector2(0f, 0.5f);
            background.anchorMax = new Vector2(0f, 0.5f);
            background.pivot = new Vector2(0f, 0.5f);
            background.anchoredPosition = Vector2.zero;
            background.sizeDelta = new Vector2(44f, 44f);

            var checkmark = (RectTransform)background.Find("Checkmark");
            checkmark.sizeDelta = new Vector2(38f, 38f);
            checkmark.GetComponent<Image>().color = AccentColor;

            StyleTexts(go, fontSize, TextColor);
            Text text = go.GetComponentInChildren<Text>(true);
            text.text = label;
            text.alignment = TextAnchor.MiddleLeft;
            var textRt = text.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(58f, 0f);
            textRt.offsetMax = Vector2.zero;
            return toggle;
        }

        public static Slider CreateSlider(string name, Transform parent, float x, float y, float w, float h)
        {
            GameObject go = DefaultControls.CreateSlider(Res);
            go.name = name;
            go.transform.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place((RectTransform)go.transform, x, y, w, h);

            var slider = go.GetComponent<Slider>();
            slider.colors = Colors(slider.colors);
            go.transform.Find("Background").GetComponent<Image>().color = new Color(0.30f, 0.33f, 0.40f);
            go.transform.Find("Fill Area/Fill").GetComponent<Image>().color = AccentColor;

            // Більша «ручка», щоб легше влучати променем і пальцем.
            var handle = (RectTransform)go.transform.Find("Handle Slide Area/Handle");
            handle.sizeDelta = new Vector2(40f, 16f);
            return slider;
        }

        public static InputField CreateInputField(string name, Transform parent, string placeholder, float x, float y, float w, float h, int fontSize = 28)
        {
            GameObject go = DefaultControls.CreateInputField(Res);
            go.name = name;
            go.transform.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place((RectTransform)go.transform, x, y, w, h);

            var field = go.GetComponent<InputField>();
            field.colors = Colors(field.colors);
            field.characterLimit = 32;
            field.lineType = InputField.LineType.SingleLine;

            StyleTexts(go, fontSize, new Color(0.1f, 0.1f, 0.12f));
            field.textComponent.alignment = TextAnchor.MiddleLeft;
            var placeholderText = (Text)field.placeholder;
            placeholderText.text = placeholder;
            placeholderText.alignment = TextAnchor.MiddleLeft;
            placeholderText.color = new Color(0.45f, 0.45f, 0.5f);
            return field;
        }

        public static Dropdown CreateDropdown(string name, Transform parent, string[] options, float x, float y, float w, float h, int fontSize = 28)
        {
            GameObject go = DefaultControls.CreateDropdown(Res);
            go.name = name;
            go.transform.SetParent(parent, false);
            SetLayerRecursive(go, parent.gameObject.layer);
            Place((RectTransform)go.transform, x, y, w, h);

            var dropdown = go.GetComponent<Dropdown>();
            dropdown.colors = Colors(dropdown.colors);
            StyleTexts(go, fontSize, new Color(0.1f, 0.1f, 0.12f));

            dropdown.ClearOptions();
            dropdown.AddOptions(new System.Collections.Generic.List<string>(options));

            // Більші пункти списку (стандартні 20 px — замалі для VR).
            var arrow = (RectTransform)go.transform.Find("Arrow");
            arrow.sizeDelta = new Vector2(34f, 34f);
            arrow.anchoredPosition = new Vector2(-24f, 0f);
            dropdown.captionText.rectTransform.offsetMax = new Vector2(-50f, 0f);

            var template = (RectTransform)go.transform.Find("Template");
            template.sizeDelta = new Vector2(0f, 60f * options.Length + 12f);
            var content = (RectTransform)template.Find("Viewport/Content");
            content.sizeDelta = new Vector2(0f, 60f);
            var item = (RectTransform)content.Find("Item");
            item.sizeDelta = new Vector2(0f, 56f);
            var itemCheck = (RectTransform)item.Find("Item Checkmark");
            itemCheck.sizeDelta = new Vector2(34f, 34f);
            itemCheck.anchoredPosition = new Vector2(24f, 0f);
            var itemLabel = (RectTransform)item.Find("Item Label");
            itemLabel.offsetMin = new Vector2(50f, 1f);
            return dropdown;
        }
    }
}
