using System;
using MemeHunter.Game;
using MemeHunter.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MemeHunter.UI.Hunt
{
    /// <summary>
    /// Figma "HuntPanel" on the Map: a light card above the tab bar with a navy direction tile (lime arrow toward
    /// the meme, turned by where the phone points), what the target is (nearest / hunting) with its rarity dot,
    /// the distance in big Jaro digits and the START HUNT button that opens the AR camera.
    /// </summary>
    public sealed class DirectionPanel : MonoBehaviour
    {
        /// <summary>Space from the bottom edge to the top of the card: other Map elements stay above this.</summary>
        public const float Height = 120f + 201f + 12f;
        const float Margin = 24f;

        static readonly Color Navy = Fig.Hex("262E5B");

        RectTransform needle;
        TriangleGraphic arrow;
        TextMeshProUGUI caption;
        TextMeshProUGUI distance;
        TextMeshProUGUI buttonLabel;
        RoundedRectGraphic rarityDot;
        RectTransform button;
        bool hasTarget;
        double targetLat, targetLng;
        float shownAngle;
        bool glow;

        public static DirectionPanel Create(RectTransform parent, Action onHunt)
        {
            // Raycast target on: a tap on the card must not pan the map underneath.
            var card = Ui.BorderedCard("Hunt Panel", parent, Chip.Pale, Chip.Border, 28f, 2f);
            card.anchorMin = new Vector2(0f, 0f);
            card.anchorMax = new Vector2(1f, 0f);
            card.pivot = new Vector2(0.5f, 0f);
            card.anchoredPosition = new Vector2(0f, 120f);
            card.offsetMin = new Vector2(Margin, 120f);
            card.offsetMax = new Vector2(-Margin, 120f + 201f);

            var panel = card.gameObject.AddComponent<DirectionPanel>();
            panel.Build(card, onHunt);
            return panel;
        }

        // ---------- Called by MapHud ----------

        public void SetTarget(double lat, double lng)
        {
            hasTarget = true;
            targetLat = lat;
            targetLng = lng;
        }

        public void ClearTarget() => hasTarget = false;

        /// <summary>Caption (e.g. "NEAREST MEME · RARE"), its rarity colour (null: no dot) and the big value line.</summary>
        public void Show(string what, Color? rarity, string value)
        {
            caption.text = what;
            rarityDot.gameObject.SetActive(rarity.HasValue);
            if (rarity.HasValue) rarityDot.color = rarity.Value;
            caption.rectTransform.offsetMin = new Vector2(rarity.HasValue ? 118f + 18f : 118f, caption.rectTransform.offsetMin.y);
            distance.text = value;
        }

        public void SetButtonLabel(string label) => buttonLabel.text = label;

        /// <summary>Pulsing Hunt button (a meme is close or a hunt is active).</summary>
        public void SetHuntGlow(bool on) => glow = on;

        // ---------- Per frame ----------

        void Update()
        {
            if (Geo.TryGetFix(out var fix)) PointFrom(fix.Lat, fix.Lng, smooth: true);
            Pulse(Time.unscaledTime);
        }

        /// <summary>Turns the arrow toward the target as seen from this position (the editor preview calls it once).</summary>
        public void PointFrom(double lat, double lng, bool smooth = false)
        {
            arrow.gameObject.SetActive(hasTarget);
            if (!hasTarget) return;

            var relative = GeoCompass.Bearing(lat, lng, targetLat, targetLng) - GeoCompass.Heading;
            shownAngle = smooth ? Mathf.LerpAngle(shownAngle, relative, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime)) : relative;
            needle.localRotation = Quaternion.Euler(0f, 0f, -shownAngle);      // UI rotation is counter-clockwise
        }

        public void Pulse(float time)
        {
            var k = glow ? 0.5f + 0.5f * Mathf.Sin(time * 4f) : 0f;
            button.localScale = Vector3.one * (1f + 0.025f * k);
        }

        // ---------- Construction ----------

        void Build(RectTransform card, Action onHunt)
        {
            var theme = UiTheme.Get();

            // Direction tile (Figma: 72x72 navy rounded square with a lime arrow).
            var tile = Ui.Rounded("Direction", card, Navy, 18f);
            tile.raycastTarget = false;
            tile.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(72f, 72f));
            tile.rectTransform.pivot = new Vector2(0f, 1f);
            needle = Ui.Rect("Needle", tile.transform).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f));
            arrow = Ui.Rect("Arrow", needle).gameObject.AddComponent<TriangleGraphic>();
            arrow.color = MemeHunterUiColors.Lime;
            arrow.raycastTarget = false;
            arrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(28f, 36f));

            // Caption with a rarity dot.
            rarityDot = Ui.Rounded("Rarity", card, Color.white, 6f);
            rarityDot.raycastTarget = false;
            rarityDot.rectTransform.Place(new Vector2(0f, 1f), new Vector2(118f, -31f), new Vector2(12f, 12f));
            rarityDot.rectTransform.pivot = new Vector2(0f, 1f);

            caption = Ui.Text("Caption", card, string.Empty, 15f, Chip.Blue);
            if (theme != null) caption.font = theme.Body(TextWeight.Bold);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            caption.characterSpacing = 4f;
            caption.rectTransform.anchorMin = new Vector2(0f, 1f);
            caption.rectTransform.anchorMax = new Vector2(1f, 1f);
            caption.rectTransform.pivot = new Vector2(0f, 1f);
            caption.rectTransform.offsetMin = new Vector2(118f, -44f);
            caption.rectTransform.offsetMax = new Vector2(-16f, -20f);

            distance = Ui.Text("Distance", card, string.Empty, 44f, Navy, display: true);
            distance.alignment = TextAlignmentOptions.MidlineLeft;
            distance.textWrappingMode = TextWrappingModes.NoWrap;
            distance.enableAutoSizing = true;
            distance.fontSizeMin = 22f;
            distance.fontSizeMax = 44f;
            distance.rectTransform.anchorMin = new Vector2(0f, 1f);
            distance.rectTransform.anchorMax = new Vector2(1f, 1f);
            distance.rectTransform.pivot = new Vector2(0f, 1f);
            distance.rectTransform.offsetMin = new Vector2(118f, -98f);
            distance.rectTransform.offsetMax = new Vector2(-16f, -44f);

            // START HUNT: blue pill across the bottom of the card.
            var huntButton = Ui.PillButton("Hunt", card, "START HUNT", onHunt, 24f);
            button = (RectTransform)huntButton.transform;
            button.anchorMin = new Vector2(0f, 0f);
            button.anchorMax = new Vector2(1f, 0f);
            button.pivot = new Vector2(0.5f, 0f);
            button.offsetMin = new Vector2(20f, 20f);
            button.offsetMax = new Vector2(-20f, 20f + 64f);
            buttonLabel = huntButton.GetComponentInChildren<TextMeshProUGUI>();
            if (theme != null) buttonLabel.font = theme.Body(TextWeight.Bold);
            buttonLabel.characterSpacing = 4f;
        }
    }
}
