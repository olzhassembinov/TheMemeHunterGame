using System;
using System.Collections.Generic;
using MemeHunter.Game;
using MemeHunter.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MemeHunter.UI.Onboarding
{
    /// <summary>
    /// The onboarding screens from Figma "Release" (3 · Onboarding &amp; permissions), built from code as full-screen
    /// overlays: Welcome, Nickname (+ year of birth), Consent, Privacy full text, Consent updated and the Permissions
    /// sheet. RunNewPlayer is the whole first start; Run is for players who already registered.
    /// </summary>
    public static class ConsentFlow
    {
        const int Sorting = 850;

        static readonly Color Ink = Fig.Hex("262E5B");
        static readonly Color Soft = Fig.Hex("3E4A7D");
        static readonly Color Blue = Fig.Hex("2B6CC4");
        static readonly Color ErrorRed = Fig.Hex("D64545");
        static readonly Color NoticeFill = Fig.Hex("E8F8FF");

        static GameObject open;
        static Action backAction;                                           // what Android's Back does on the open screen

        /// <summary>Android Back on an onboarding screen. False when the screen has no way back (Welcome, Consent updated).</summary>
        public static bool HandleBack()
        {
            if (backAction == null) return false;
            backAction();
            return true;
        }

        /// <summary>True while one of the onboarding screens is on screen.</summary>
        public static bool IsOpen => open != null;

        // ---------- Entry points ----------

        /// <summary>A registered player: consent when it is missing, then the permissions.</summary>
        public static void Run(Action onDone)
        {
            if (MemeHunter.Net.ApiConfig.SkipConsentScreens) { onDone?.Invoke(); return; }   // beta: straight into the game
            if (open != null) return;
            if (!Consent.Accepted) ShowConsent(Consent.EverAccepted, () => ShowPermissions(onDone));
            else ShowPermissions(onDone);
        }

        /// <summary>The first start: Welcome, Nickname, Consent, Permissions, then onDone.</summary>
        public static void RunNewPlayer(Action onDone)
        {
            if (open != null) return;
            ShowWelcome(() => ShowNickname(() =>
            {
                if (Consent.Accepted) ShowPermissions(onDone);
                else ShowConsent(false, () => ShowPermissions(onDone));
            }));
        }

        /// <summary>The player agreed to an older notice: ask again (progress is safe).</summary>
        public static void ShowUpdated(Action done) => ShowConsent(true, done);

        // ---------- 1. Welcome ----------

        public static void ShowWelcome(Action next)
        {
            var root = NewScreen("Welcome Screen", blobs: true, out var content);

            // Card fan (Figma "Card fan"): two tilted cards behind, the legendary one in front.
            var fan = Ui.Rect("Card Fan", content).At(26f, 170f, 446f, 375f);
            FanCard(fan, 108f, 190f, 12f, "RARE", RareInk, RareFill, PickMeme(MemeRarity.Rare, "DOGE"));
            FanCard(fan, 332f, 228f, -12f, "EPIC", EpicInk, EpicFill, PickMeme(MemeRarity.Uncommon, "GIGACHAD"));
            FanCard(fan, 224.5f, 134.5f, 0f, "LEGENDARY", LegendInk, LegendFill, PickMeme(MemeRarity.Legendary, "B-HOPPING"));

            var title = Fig.Display(content, "Meme Hunter", 64f, Ink);
            title.alignment = TextAlignmentOptions.Center;
            title.rectTransform.At(32f, 650f, 434f, 73f);

            var line = Fig.Body(content, "Memes are hiding around your campus. Find them, catch them, collect them.", 21f, Soft);
            line.alignment = TextAlignmentOptions.Center;
            line.rectTransform.At(32f, 735f, 434f, 64f);

            Primary(content, "LET'S GO", () => { Close(root); next?.Invoke(); });
        }

        // Figma RarityTag colours (as drawn on the Welcome screen).
        static readonly Color RareInk = Fig.Hex("1E8A4C"), RareFill = Fig.Hex("99D3E3");
        static readonly Color EpicInk = Fig.Hex("5B24E0"), EpicFill = Fig.Hex("A2C5F7");
        static readonly Color LegendInk = Fig.Hex("B47A00"), LegendFill = Fig.Hex("AED1D8");
        static readonly Color CardFill = Fig.Hex("ADDFFB");
        static readonly Color ArtFill = Fig.Hex("99CFF4");

        /// <summary>
        /// A meme for the Welcome fan: the preferred one (short name that fits the card), else the shortest name of
        /// that rarity that has a picture, else null (Figma placeholder).
        /// </summary>
        static MemeData PickMeme(MemeRarity rarity, string preferredName)
        {
            MemeData best = null;
            foreach (var meme in MemeCatalog.All)
            {
                if (meme == null || meme.Rarity != rarity || meme.Artwork == null) continue;
                if (string.Equals(meme.DisplayName, preferredName, StringComparison.OrdinalIgnoreCase)) return meme;
                if (meme.DisplayName.Length <= 10 && (best == null || meme.DisplayName.Length < best.DisplayName.Length)) best = meme;
            }
            return best;
        }

        /// <summary>Figma MemeCard 200x269 (art + name + rarity tag), centred at (cx, cy), tilted.</summary>
        static void FanCard(RectTransform fan, float cx, float cy, float angle, string rarity, Color ink, Color fill, MemeData meme)
        {
            const float w = 200f, h = 269f;
            var card = Ui.Rounded("Card " + rarity, fan, CardFill, 22f);
            card.raycastTarget = false;
            var rect = card.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(cx, -cy);
            rect.sizeDelta = new Vector2(w, h);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);

            var art = Ui.Rounded("Art", card.transform, ArtFill, 16f);
            art.raycastTarget = false;
            art.rectTransform.At(12f, 12f, w - 24f, 150f);
            if (meme != null)
            {
                Ui.CroppedPicture("Picture", art.transform, meme.Artwork, 16f).Stretch();
            }
            else
            {
                var icon = Ui.Image("Icon", art.transform, Icons.Get("cards"));
                icon.color = Blue;
                icon.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
            }

            var name = Fig.Display(card.transform, meme != null ? meme.DisplayName.ToUpperInvariant() : "MEME NAME", 28f, Ink);
            name.alignment = TextAlignmentOptions.Center;
            name.enableAutoSizing = true;                                    // a long server name shrinks, never overflows
            name.fontSizeMin = 16f;
            name.fontSizeMax = 28f;
            name.rectTransform.At(0f, 174f, w, 34f);

            var tagWidth = rarity == "LEGENDARY" ? 144f : rarity == "RARE" ? 79f : 74f;
            var tag = Ui.BorderedCard("Rarity Tag", card.transform, fill, ink, 17.5f, 1.5f);
            tag.At((w - tagWidth) / 2f, 218f, tagWidth, 35f);
            var label = Fig.Body(tag, rarity, 17f, ink, TextWeight.Bold);
            label.alignment = TextAlignmentOptions.Center;
            label.Tracking(2f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.Stretch();
        }

        // ---------- 2. Nickname + year of birth ----------

        public static void ShowNickname(Action next)
        {
            var root = NewScreen("Nickname Screen", blobs: false, out var content);
            backAction = () => { Close(root); ShowWelcome(() => ShowNickname(next)); };
            BackButton(content, backAction);
            StepHeader(content, "STEP 1 OF 2", "What should we call you?");

            var nick = Field(content, "Nickname", "Player Name", 244f, "At least 3 letters. Other hunters see it on the leaderboard.", TMP_InputField.ContentType.Standard, 20);
            var year = Field(content, "Year of birth (optional)", "For example 2004", 424f, "Only the year. Never shown to other players.", TMP_InputField.ContentType.IntegerNumber, 4);
            nick.field.text = PlayerPrefs.GetString("Nickname", string.Empty);
            if (PlayerPrefs.HasKey("Year")) year.field.text = PlayerPrefs.GetInt("Year").ToString();

            Primary(content, "CONTINUE", () =>
            {
                var name = nick.field.text.Trim();
                var yearText = year.field.text.Trim();
                var yearValue = 0;
                var nickOk = name.Length >= 3;
                var yearOk = yearText.Length == 0 || (int.TryParse(yearText, out yearValue) && yearValue >= 1920 && yearValue <= DateTime.Today.Year);
                nick.SetError(!nickOk, "Please use at least 3 letters.");
                year.SetError(!yearOk, "Enter a 4-digit year, for example 2004.");
                if (!nickOk || !yearOk) return;

                PlayerPrefs.SetString("Nickname", name);
                if (yearText.Length > 0) PlayerPrefs.SetInt("Year", yearValue); else PlayerPrefs.DeleteKey("Year");
                PlayerPrefs.Save();
                Close(root);
                next?.Invoke();
            });
        }

        sealed class FieldView
        {
            public TMP_InputField field;
            public RoundedRectGraphic border;
            public TextMeshProUGUI hint;
            public string normalHint;

            public void SetError(bool error, string message)
            {
                border.color = error ? ErrorRed : Fig.Hex("7BB8FF");
                hint.text = error ? message : normalHint;
                hint.color = error ? ErrorRed : Soft;
            }
        }

        /// <summary>Figma FormInput: bold label, pale box with a blue border, small hint under it.</summary>
        static FieldView Field(RectTransform parent, string label, string placeholder, float y, string hint, TMP_InputField.ContentType type, int limit)
        {
            var caption = Fig.Body(parent, label, 20f, Ink, TextWeight.Bold);
            caption.rectTransform.At(32f, y, 434f, 28f);

            var box = Ui.BorderedCard("Input", parent, NoticeFill, Fig.Hex("7BB8FF"), 18f, 2f);
            box.At(32f, y + 36f, 434f, 62f);
            var border = box.GetComponent<RoundedRectGraphic>();
            box.gameObject.SetActive(false);                                  // set the fields before Awake runs

            var area = Ui.Rect("Text Area", box).Stretch();
            area.offsetMin = new Vector2(18f, 6f);
            area.offsetMax = new Vector2(-18f, -6f);
            area.gameObject.AddComponent<RectMask2D>();

            var text = Fig.Body(area, string.Empty, 22f, Ink);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.Stretch();
            var holder = Fig.Body(area, placeholder, 22f, Fig.SubText);
            holder.alignment = TextAlignmentOptions.MidlineLeft;
            holder.textWrappingMode = TextWrappingModes.NoWrap;
            holder.rectTransform.Stretch();

            var input = box.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = border;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = holder;
            input.contentType = type;
            input.characterLimit = limit;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.caretColor = Blue;
            box.gameObject.SetActive(true);

            var note = Fig.Body(parent, hint, 16f, Soft);
            note.rectTransform.At(32f, y + 104f, 434f, 48f);
            return new FieldView { field = input, border = border, hint = note, normalHint = hint };
        }

        // ---------- 3. Consent / Consent updated ----------

        static readonly string[] Bullets =
        {
            "Photos are checked by volunteers. Useful ones go to doskaz.kz, the public accessibility map of Kazakhstan.",
            "Hidden photo data (GPS tag, phone model, time) is removed.",
            "Photos are deleted after 14–90 days. Your progress stays.",
            "Don't photograph faces, number plates or restricted sites.",
        };

        public static void ShowConsent(bool updated, Action next)
        {
            var root = NewScreen(updated ? "Consent Updated Screen" : "Consent Screen", blobs: false, out var content);
            float boxY;
            if (updated)
            {
                var tag = Ui.Rounded("Updated Tag", content, Fig.Hex("DD6B0E"), 16f);
                tag.raycastTarget = false;
                tag.rectTransform.At(32f, 56f, 114f, 32f);
                var tagText = Fig.Body(tag.transform, "UPDATED", 15f, Color.white, TextWeight.Bold);
                tagText.alignment = TextAlignmentOptions.Center;
                tagText.Tracking(2f);
                tagText.rectTransform.Stretch();

                var title = Fig.Display(content, "We updated our privacy notice", 38f, Ink);
                title.textWrappingMode = TextWrappingModes.Normal;
                title.alignment = TextAlignmentOptions.TopLeft;
                title.rectTransform.At(32f, 108f, 434f, 84f);
                var lead = Fig.Body(content, "Please read it and agree to keep playing. Your progress is safe.", 19f, Soft);
                lead.rectTransform.At(32f, 204f, 434f, 60f);
                boxY = 284f;
            }
            else
            {
                backAction = () => { Close(root); ShowNickname(() => ShowConsent(false, next)); };
                BackButton(content, backAction);
                StepHeader(content, "STEP 2 OF 2", "Before you start hunting");
                boxY = 244f;
            }

            var notice = Ui.BorderedCard("Notice", content, NoticeFill, Fig.Hex("9CCBF5"), 24f, 2f);
            notice.At(32f, boxY, 434f, 445f);
            var intro = Fig.Body(notice, "To play, we store your nickname, year of birth, game progress, and the photos you send with the place they were taken.", 21f, Ink);
            intro.rectTransform.At(22f, 22f, 390f, 124f);
            var y = 154f;
            var heights = new[] { 78f, 52f, 52f, 52f };
            for (var i = 0; i < Bullets.Length; i++)
            {
                var dot = Ui.Rounded("Dot", notice, Blue, 3f);
                dot.raycastTarget = false;
                dot.rectTransform.At(22f, y + 9f, 6f, 6f);
                var line = Fig.Body(notice, Bullets[i], 17f, Soft);
                line.rectTransform.At(38f, y, 376f, heights[i] + 8f);
                y += heights[i] + 12f;
            }

            var link = Fig.Body(content, "<u>Read the full text</u>", 20f, Blue, TextWeight.Bold);
            link.raycastTarget = true;
            link.rectTransform.At(32f, boxY + 465f, 220f, 32f);
            AddClick(link.gameObject, link, () => ShowPrivacy());

            var note = Fig.Body(content, "You can withdraw consent and ask to delete your data at any time.", 16f, Soft);
            note.alignment = TextAlignmentOptions.Center;
            note.rectTransform.AtBottom(32f, 912f, 434f, 52f);
            Primary(content, updated ? "I AGREE · CONTINUE" : "I AGREE · START", () =>
            {
                Consent.Accept();
                Close(root);
                next?.Invoke();
            });
        }

        // ---------- Privacy full text ----------

        public static void ShowPrivacy()
        {
            var previous = open;
            var backBelow = backAction;                                     // NewScreen clears it
            var root = NewScreen("Privacy Screen", blobs: false, out var content);
            open = previous != null ? previous : root.gameObject;             // the screen below stays "open"

            backAction = () => { CloseOver(root, previous); backAction = backBelow; };
            var closePrivacy = backAction;
            BackButton(content, closePrivacy);
            var title = Fig.Display(content, "Privacy notice", 34f, Ink);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.rectTransform.At(112f, 66f, 354f, 44f);

            var viewport = Ui.Rect("Viewport", content);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 120f);
            viewport.offsetMax = new Vector2(0f, -134f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;

            var body = Ui.Rect("Content", viewport);
            body.anchorMin = new Vector2(0f, 1f);
            body.anchorMax = new Vector2(1f, 1f);
            body.pivot = new Vector2(0.5f, 1f);
            body.anchoredPosition = Vector2.zero;
            body.sizeDelta = Vector2.zero;
            var layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 0, 24);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            foreach (var section in Consent.NoticeSections())
            {
                if (!string.IsNullOrEmpty(section.Title))
                {
                    var heading = Fig.Display(body, section.Title, 26f, Ink);
                    heading.alignment = TextAlignmentOptions.TopLeft;
                    heading.textWrappingMode = TextWrappingModes.Normal;
                }
                var text = Fig.Body(body, section.Body, 19f, Soft);
                text.alignment = TextAlignmentOptions.TopLeft;
                var spacer = Ui.Rect("Gap", body);
                spacer.gameObject.AddComponent<LayoutElement>().preferredHeight = 10f;
            }

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = body;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            Primary(content, "BACK", closePrivacy);
        }

        // ---------- 4. Permissions (bottom sheet) ----------

        public static void ShowPermissions(Action done, bool force = false)
        {
            if (!force && Consent.HasLocation && Consent.HasCamera) { done?.Invoke(); return; }

            var root = NewScreen("Permissions Screen", blobs: false, out var content, scrim: true);
            var sheet = Ui.Rounded("Sheet", content, Color.white, 36f);
            sheet.color = Fig.Background;
            sheet.rectTransform.anchorMin = new Vector2(0f, 0f);
            sheet.rectTransform.anchorMax = new Vector2(1f, 0f);
            sheet.rectTransform.pivot = new Vector2(0.5f, 0f);
            sheet.rectTransform.offsetMin = new Vector2(0f, -60f);
            sheet.rectTransform.offsetMax = new Vector2(0f, 497f);

            var handle = Ui.Rounded("Handle", sheet.transform, Fig.Hex("9CCBF5"), 2.5f);
            handle.raycastTarget = false;
            handle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(48f, 5f));

            var title = Fig.Display(sheet.transform, "Two quick permissions", 34f, Ink);
            title.alignment = TextAlignmentOptions.TopLeft;
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(32f, -33f), new Vector2(434f, 42f));
            title.rectTransform.pivot = new Vector2(0f, 1f);

            PermissionRow(sheet.transform, 91f, "locate", "Location", "Shows memes near you. Used only while the game is open, never stored.");
            PermissionRow(sheet.transform, 219f, "camera", "Camera", "Lets you catch memes and photograph the place.");

            var allow = Ui.PillButton("Allow", sheet.transform, "ALLOW", () =>
            {
                Consent.RequestLocation(_ => Consent.RequestCamera(__ => { Close(root); done?.Invoke(); }));
            }, 26f);
            StyleButton(allow);
            var allowRect = (RectTransform)allow.transform;
            allowRect.anchorMin = allowRect.anchorMax = new Vector2(0f, 1f);
            allowRect.pivot = new Vector2(0f, 1f);
            allowRect.anchoredPosition = new Vector2(32f, -347f);
            allowRect.sizeDelta = new Vector2(434f, 64f);

            var later = Fig.Body(sheet.transform, "Not now", 20f, Blue, TextWeight.Bold);
            later.alignment = TextAlignmentOptions.Center;
            later.raycastTarget = true;
            later.rectTransform.anchorMin = later.rectTransform.anchorMax = new Vector2(0f, 1f);
            later.rectTransform.pivot = new Vector2(0f, 1f);
            later.rectTransform.anchoredPosition = new Vector2(150f, -427f);
            later.rectTransform.sizeDelta = new Vector2(198f, 30f);
            backAction = () => { Close(root); done?.Invoke(); };
            AddClick(later.gameObject, later, backAction);
        }

        static void PermissionRow(Transform sheet, float y, string icon, string title, string text)
        {
            var row = Ui.Rounded("Row " + title, sheet, NoticeFill, 22f);
            row.raycastTarget = false;
            var rect = row.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(32f, -y);
            rect.sizeDelta = new Vector2(434f, 112f);

            var disc = Ui.Rounded("Disc", row.transform, Fig.Hex("C9E3FA"), 24f);
            disc.raycastTarget = false;
            disc.rectTransform.At(16f, 32f, 48f, 48f);
            var glyph = Ui.Image("Icon", disc.transform, Icons.Get(icon));
            glyph.color = Blue;
            glyph.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));

            var head = Fig.Body(row.transform, title, 22f, Ink, TextWeight.Bold);
            head.rectTransform.At(78f, 14f, 340f, 30f);
            var line = Fig.Body(row.transform, text, 17f, Soft);
            line.rectTransform.At(78f, 44f, 340f, 56f);
        }

        // ---------- Shared pieces ----------

        static RectTransform NewScreen(string name, bool blobs, out RectTransform content, bool scrim = false)
        {
            var canvas = Ui.OverlayCanvas(name, Sorting);
            open = canvas.gameObject;
            backAction = null;

            if (scrim)
            {
                var dim = Ui.Rounded("Scrim", canvas, new Color(0.12f, 0.17f, 0.33f, 0.5f), 0f);
                dim.rectTransform.Stretch();                                  // swallows taps on the screen behind
            }
            else
            {
                var bg = Ui.Rounded("Background", canvas, Fig.Background, 0f);
                bg.rectTransform.Stretch();
                if (blobs)
                {
                    // Figma "OnboardingBackground": soft pastel blobs, exported from Figma as a picture.
                    var texture = Resources.Load<Texture2D>("Onboarding/OnboardingBackground");
                    var sprite = texture != null ? Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f)) : null;
                    var box = Ui.Rect("Blobs", canvas).Stretch();
                    box.gameObject.AddComponent<RectMask2D>();
                    var image = Ui.Image("Onboarding Background", box, sprite, false);
                    image.rectTransform.anchorMin = Vector2.zero;
                    image.rectTransform.anchorMax = Vector2.one;
                    image.rectTransform.sizeDelta = Vector2.zero;
                    var fit = image.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fit.aspectRatio = 498f / 1080f;
                }
            }

            // Content sits inside the safe area (notch, home indicator).
            content = Ui.Rect("Content", canvas).Stretch();
            var scale = Mathf.Sqrt(Screen.width / 498f * (Screen.height / 1080f));
            var safe = Screen.safeArea;
            content.offsetMin = new Vector2(0f, safe.yMin / scale);
            content.offsetMax = new Vector2(0f, -(Screen.height - safe.yMax) / scale);
            return canvas;
        }

        static void StepHeader(RectTransform content, string step, string title)
        {
            var label = Fig.Body(content, step, 16f, Blue, TextWeight.Bold);
            label.Tracking(2f);
            label.rectTransform.At(32f, 140f, 300f, 24f);
            var head = Fig.Display(content, title, 38f, Ink);
            head.alignment = TextAlignmentOptions.MidlineLeft;
            head.rectTransform.At(32f, 176f, 434f, 48f);
        }

        static void BackButton(RectTransform content, Action onClick)
        {
            var back = Chip.Round(content, "Back", "back", 64f, onClick);
            ((RectTransform)back.transform).At(32f, 56f, 64f, 64f);
        }

        /// <summary>Figma Button / Primary: full width, blue pill, 64 px high, 40 px above the bottom.</summary>
        static Button Primary(RectTransform content, string label, Action onClick)
        {
            var button = Ui.PillButton("Primary", content, label, onClick, 26f);
            StyleButton(button);
            ((RectTransform)button.transform).AtBottom(32f, 976f, 434f, 64f);
            return button;
        }

        static void StyleButton(Button button)
        {
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            var theme = UiTheme.Get();
            if (theme != null) text.font = theme.Body(TextWeight.Bold);
            text.characterSpacing = 4f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 16f;
            text.fontSizeMax = 26f;
        }

        static void AddClick(GameObject go, Graphic target, Action onClick)
        {
            var button = go.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onClick());
        }

        static void Close(RectTransform root)
        {
            if (open == root.gameObject) open = null;
            Destroy(root);
        }

        /// <summary>Closes a screen that was opened over another one (Privacy over Consent).</summary>
        static void CloseOver(RectTransform root, GameObject below)
        {
            open = below;
            Destroy(root);
        }

        static void Destroy(RectTransform root)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(root.gameObject);
            else UnityEngine.Object.DestroyImmediate(root.gameObject);
        }
    }
}
