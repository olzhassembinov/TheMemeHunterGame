using System;
using System.Collections;
using MemeHunter.Game;
using MemeHunter.Net;
using MemeHunter.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MemeHunter.UI.Hunt
{
    /// <summary>
    /// "Meme caught!" popup with a card-flip reveal: the card back (navy, MH) turns over to the meme card
    /// (art, name, rarity in its colour, glow in the rarity colour), then the coin / XP rewards.
    /// Rewards are instant: never "pending". Real catches show what the server credited (ShowServer):
    /// coins, XP with the booster, the daily streak and a rank-up.
    /// </summary>
    public static class CatchReveal
    {
        const float CardWidth = 220f;
        const float CardHeight = 300f;

        /// <summary>A real catch: the rewards come from the submission answer; `before` is the profile before the catch.</summary>
        public static Popup ShowServer(string cardId, string serverRarity, SubmissionResultDto result, PlayerDto before, Action onClosed = null)
        {
            var xp = $"+{result.Xp}";
            if (before != null && before.BoosterActive) xp += $" x{before.Booster.Multiplier}";
            var extra = string.Empty;
            if (result.Streak > 0 && before != null && !before.StreakDoneToday) extra = "Streak saved! Come back tomorrow.";
            if (before != null)
            {
                var newRank = Ranks.NumberForXp(before.Xp + result.Xp);
                if (newRank > Ranks.Number(before.Rank)) extra += (extra.Length > 0 ? "\n" : string.Empty) + $"Rank up! New rank: {Ranks.NameOf(newRank)}.";
            }
            var streak = result.Streak > 0 ? (result.Streak == 1 ? "1 DAY" : result.Streak + " DAYS") : "-";
            return Build(MemeCatalog.ForCard(cardId, serverRarity), serverRarity, $"+{result.Reward}", xp, streak, extra, onClosed);
        }

        /// <summary>The DEV test meme and the editor previews: rewards counted on the phone.</summary>
        public static Popup Show(PlayerProgress.CatchResult result, string serverRarity, int coins, Action onClosed = null)
        {
            var extra = string.Empty;
            if (result.IsDuplicate) extra = "You already had it: turned into coins!";
            if (result.LeveledUp) extra += (extra.Length > 0 ? "\n" : string.Empty) + $"Level up! You are now level {PlayerProgress.Level}.";
            return Build(result.Meme, serverRarity, $"+{coins}", $"+{result.XpGained}", "-", extra, onClosed);
        }

        static Popup Build(MemeData meme, string serverRarity, string coins, string xp, string streak, string extra, Action onClosed)
        {
            var rarity = Rarity.Parse(serverRarity);
            var color = Rarity.ColorOf(rarity);

            var popup = Popup.Create("Meme caught!", extra, CardHeight + 30f + 112f, onClosed);
            popup.Content.SetSiblingIndex(popup.Body.transform.GetSiblingIndex());   // the card first, rewards under it

            // Glow (rarity colour) behind the card.
            var stage = Ui.Rect("Stage", popup.Content).Place(new Vector2(0.5f, 1f), new Vector2(0f, -15f), new Vector2(CardWidth, CardHeight));
            var glow = Ui.Rounded("Glow", stage, new Color(color.r, color.g, color.b, 0.55f), 34f);
            glow.raycastTarget = false;
            glow.rectTransform.Stretch(-10f);

            // Front: the meme card (Figma collection card style).
            var front = Ui.BorderedCard("Front", stage, new Color32(168, 216, 255, 255), color, 26f, 4f);
            front.Stretch();
            var art = Ui.CroppedPicture("Art", front, meme != null ? meme.Artwork : null, 16f);
            art.Place(new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(CardWidth - 28f, CardHeight * 0.58f));
            var title = Ui.Text("Name", front, meme != null ? meme.DisplayName : "MEME", 26f,
                MemeHunterUiColors.DarkNavy, display: true);
            title.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(CardWidth - 20f, 40f));
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true;
            title.fontSizeMin = 16f;
            title.fontSizeMax = 26f;
            var rarityText = Ui.Text("Rarity", front, Rarity.Name(rarity).ToUpperInvariant(), 18f, color, display: true);
            rarityText.characterSpacing = 18f;
            rarityText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(CardWidth - 20f, 30f));

            // Back: navy with the MH logo text, shown first.
            var back = Ui.BorderedCard("Back", stage, MemeHunterUiColors.DarkNavy, color, 26f, 4f);
            back.Stretch();
            var logo = Ui.Text("Logo", back, "MH", 72f, MemeHunterUiColors.Lime, display: true);
            logo.rectTransform.Stretch();

            // Rewards (Figma: COINS / XP / STREAK tiles), then the two buttons instead of the round check.
            var tiles = Ui.Rect("Rewards", popup.Content).Place(new Vector2(0.5f, 0f), Vector2.zero, new Vector2(386f, 96f));
            var canvasGroup = tiles.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            var values = new[] { ("COINS", coins), ("XP", xp), ("STREAK", streak) };
            for (var i = 0; i < 3; i++)
            {
                var tile = Widgets.StatTile(tiles, values[i].Item1, values[i].Item2);
                tile.Place(new Vector2(0f, 0.5f), new Vector2(i * (118f + 16f), 0f), new Vector2(118f, 96f));
            }

            popup.AcceptButton.gameObject.SetActive(false);
            popup.AcceptButton.transform.parent.GetComponent<LayoutElement>().preferredHeight = 0f;
            var again = Ui.PillButton("Hunt Again", popup.Card, "HUNT AGAIN", () =>
            {
                popup.SetAcceptAction(null);
                popup.Close();
                AppNav.OpenHunt(startHunting: true);
            }, 24f);
            again.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            var (collection, _) = Widgets.Secondary(popup.Card, "OPEN COLLECTION", () =>
            {
                popup.SetAcceptAction(null);
                popup.Close();
                AppNav.OpenScreen(AppNav.Collections);
            });
            collection.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

            popup.Body.gameObject.SetActive(!string.IsNullOrEmpty(extra));
            popup.StartCoroutine(Flip(stage, front.gameObject, back.gameObject, canvasGroup, glow));
            return popup;
        }

        static IEnumerator Flip(RectTransform stage, GameObject front, GameObject back, CanvasGroup rewards, RoundedRectGraphic glow)
        {
            front.SetActive(false);
            back.SetActive(true);
            yield return new WaitForSecondsRealtime(0.35f);

            const float half = 0.22f;
            for (var t = 0f; t < half; t += Time.unscaledDeltaTime)          // back turns away
            {
                stage.localScale = new Vector3(Mathf.Lerp(1f, 0f, t / half), 1f, 1f);
                yield return null;
            }
            back.SetActive(false);
            front.SetActive(true);
            for (var t = 0f; t < half; t += Time.unscaledDeltaTime)          // front turns in with a small overshoot
            {
                var k = t / half;
                stage.localScale = new Vector3(Mathf.Lerp(0f, 1.06f, k), 1f + 0.06f * Mathf.Sin(k * Mathf.PI), 1f);
                yield return null;
            }
            stage.localScale = Vector3.one;

            for (var t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                rewards.alpha = t / 0.3f;
                yield return null;
            }
            rewards.alpha = 1f;

            // Gentle glow pulse while the popup is open.
            var baseColor = glow.color;
            while (glow != null)
            {
                var a = 0.4f + 0.2f * Mathf.Sin(Time.unscaledTime * 3f);
                glow.color = new Color(baseColor.r, baseColor.g, baseColor.b, a);
                yield return null;
            }
        }
    }
}
