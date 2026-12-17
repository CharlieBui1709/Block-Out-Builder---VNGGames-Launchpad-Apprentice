using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BlockOut.View
{
    /// <summary>Small helpers that build uGUI objects from code.</summary>
    public static class UiFactory
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>A flat image. It ignores the pointer unless the caller turns raycasts on.</summary>
        public static Image Box(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                if (sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            }

            return image;
        }

        public static Text Label(string name, Transform parent, string content, int size, Color color)
        {
            var text = Rect(name, parent).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>A thin dark outline around text, so white lettering stays readable on any colour.</summary>
        public static void AddOutline(Text text)
        {
            if (text.GetComponent<Outline>() != null) return;

            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);
        }

        /// <summary>
        /// Gives a button a flat shadow and a press animation. Safe to call twice. The saved scene's
        /// buttons are older than this, so the controller calls it for them at start-up.
        /// </summary>
        public static void StyleButton(Button button)
        {
            GameObject go = button.gameObject;
            if (go.GetComponent<Shadow>() == null)
            {
                var shadow = go.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
                shadow.effectDistance = new Vector2(0f, -6f);
            }

            if (go.GetComponent<PressFeedback>() == null) go.AddComponent<PressFeedback>();

            Text label = go.GetComponentInChildren<Text>();
            if (label != null) AddOutline(label);
        }

        public static Button Button(string name, Transform parent, string label, Vector2 position, Vector2 size,
            UnityAction onClick = null)
        {
            Sprite art = Skin.Find("button");
            // The art is plain white, so it is tinted with the button colour either way.
            Image image = Box(name, parent, Palette.Frame,
                art != null ? art : Sprites.Rounded);
            image.raycastTarget = true;
            Place(image.rectTransform, position, size);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            if (onClick != null) button.onClick.AddListener(onClick);

            Text text = Label("Label", image.transform, label, 34, Color.white);
            Stretch(text.rectTransform);
            StyleButton(button);
            return button;
        }
    }
}
