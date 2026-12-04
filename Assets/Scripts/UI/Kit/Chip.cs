using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MemeHunter.UI.Kit
{
    /// <summary>Figma "Chip" (coins, streak, freezes, boost) and the round map button ("IconButton").</summary>
    public static class Chip
    {
        public static readonly Color Pale = Fig.Hex("E8F8FF");
        public static readonly Color Border = Fig.Hex("7BB8FF");
        public static readonly Color Ink = Fig.Hex("2B3A7A");
        public static readonly Color Blue = Fig.Hex("2B6CC4");
        public static readonly Color Orange = Fig.Hex("DD6B0E");

        /// <summary>Pill with an icon and a number/word. Returns the root; the label is its "Label" child.</summary>
        public static RectTransform Create(Transform parent, string name, string icon, string value, bool filled, Color fill, Color ink, float width)
        {
            var root = filled ? Ui.Rounded(name, parent, fill, 20f).rectTransform : Ui.BorderedCard(name, parent, Pale, Border, 20f, 2f);
            root.sizeDelta = new Vector2(width, 40f);

            var glyph = Ui.Image("Icon", root, Icons.Get(icon));
            glyph.color = ink;
            glyph.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(20f, 20f));

            var label = Ui.Text("Label", root, value, 20f, ink);
            var theme = UiTheme.Get();
            if (theme != null) label.font = theme.Body(TextWeight.Bold);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMinMax(36f, 0f, -8f, 0f);
            return root;
        }

        public static void SetText(RectTransform chip, string value)
        {
            var label = chip.Find("Label");
            if (label != null) label.GetComponent<TMP_Text>().text = value;
        }

        /// <summary>Round map button: pale disc, light-blue border, blue line icon.</summary>
        public static Button Round(Transform parent, string name, string icon, float size, System.Action onClick)
        {
            var disc = Ui.BorderedCard(name, parent, Pale, Border, size / 2f, 2f);
            disc.sizeDelta = new Vector2(size, size);
            var glyph = Ui.Image("Icon", disc, Icons.Get(icon));
            glyph.color = Blue;
            glyph.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.42f, size * 0.42f));
            var button = disc.gameObject.AddComponent<Button>();
            button.targetGraphic = disc.GetComponent<Graphic>();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            return button;
        }

        static void offsetMinMax(this RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(right, top);
        }
    }
}
