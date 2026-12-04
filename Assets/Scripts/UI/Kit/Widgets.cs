using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MemeHunter.UI.Kit
{
    /// <summary>Figma components shared by the screens: secondary button, stat tile, section title.</summary>
    public static class Widgets
    {
        public static readonly Color TileFill = Fig.Hex("AEDBFA");

        /// <summary>Figma Button / Type=Secondary: pale fill, blue border, blue bold label.</summary>
        public static (Button button, TextMeshProUGUI label) Secondary(Transform parent, string text, Action onClick)
        {
            var card = Ui.BorderedCard("Secondary Button", parent, Chip.Pale, Chip.Blue, 32f, 2f);
            var label = Ui.Text("Label", card, text, 24f, Chip.Blue);
            var theme = UiTheme.Get();
            if (theme != null) label.font = theme.Body(TextWeight.Bold);
            label.characterSpacing = 4f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 24f;
            label.rectTransform.Stretch(8f);
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card.GetComponent<Graphic>();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            return (button, label);
        }

        /// <summary>Figma StatTile 137x96: small caption over a big Jaro value.</summary>
        public static RectTransform StatTile(Transform parent, string caption, string value)
        {
            var tile = Ui.Rounded("Stat " + caption, parent, TileFill, 20f);
            tile.raycastTarget = false;
            var small = Ui.Text("Caption", tile.transform, caption, 15f, Fig.Hex("3E4A7D"));
            var theme = UiTheme.Get();
            if (theme != null) small.font = theme.Body(TextWeight.Bold);
            small.characterSpacing = 3f;
            small.textWrappingMode = TextWrappingModes.NoWrap;
            small.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(130f, 22f));
            var big = Ui.Text("Value", tile.transform, value, 40f, Fig.MainText, display: true);
            big.textWrappingMode = TextWrappingModes.NoWrap;
            big.enableAutoSizing = true;
            big.fontSizeMin = 20f;
            big.fontSizeMax = 40f;
            big.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(124f, 54f));
            return tile.rectTransform;
        }

        /// <summary>Figma SectionTitle: spaced caps between two thin lines. Positions are Figma's (x, y from the top).</summary>
        public static void SectionTitle(RectTransform root, string text, float x, float y, float width)
        {
            var label = Fig.Body(root, text, 15f, Fig.Hex("3E4A7D"), TextWeight.Bold);
            label.alignment = TextAlignmentOptions.Center;
            label.Tracking(3f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var textWidth = Mathf.Min(width - 40f, 12f + text.Length * 12.5f);
            label.rectTransform.At(x + (width - textWidth) / 2f, y, textWidth, 24f);
            Fig.Line(root, x, y + 12f, (width - textWidth) / 2f - 8f, Chip.Border);
            Fig.Line(root, x + (width + textWidth) / 2f + 8f, y + 12f, (width - textWidth) / 2f - 8f, Chip.Border);
        }
    }
}
