using System;
using MemeHunter.Net;
using MemeHunter.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MemeHunter.UI
{
    /// <summary>
    /// Figma "TabBar": Map / Cards / Hunt / Top / Me along the bottom edge. Added at runtime to the main screens
    /// (Map, Collections, Leaderboard, Profile); the round Hunt button opens the AR hunt.
    /// </summary>
    public sealed class TabBar : MonoBehaviour
    {
        public const float Height = 108f;

        static readonly Color BarFill = Fig.Hex("E8F8FF");
        static readonly Color ActivePill = Fig.Hex("C9E3FA");
        static readonly Color ActiveInk = Fig.Hex("2B6CC4");
        static readonly Color InactiveInk = Fig.Hex("3E4A7D");
        static readonly Color HuntFill = Fig.Hex("3A86E0");

        string activeScreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Hook() => SceneManager.sceneLoaded += (_, _) => Attach();

        static void Attach()
        {
            foreach (var view in FindObjectsByType<ScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var id = view.ScreenId;
                if (id != AppNav.Map && id != AppNav.Collections && id != AppNav.Leaderboard && id != AppNav.Profile) continue;
                if (view.GetComponentInChildren<TabBar>(true) != null) continue;
                var rect = Ui.Rect("Tab Bar", view.transform);
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(0f, Height);
                rect.gameObject.AddComponent<TabBar>().Build(rect, id);
            }
        }

        void OnEnable() => transform.SetAsLastSibling();             // above the screen content added later

        void Build(RectTransform bar, string screenId)
        {
            activeScreen = screenId;

            // Fill goes below the edge too, so the bar looks flush on phones with a bottom inset.
            var fill = Ui.Rounded("Fill", bar, BarFill, 24f);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = new Vector2(0f, -40f);
            fill.rectTransform.offsetMax = Vector2.zero;             // raycasts on: taps on the bar do not reach the map

            AddTab(bar, 0, "Map", "map", AppNav.Map, () => AppNav.OpenScreen(AppNav.Map));
            AddTab(bar, 1, "Cards", "cards", AppNav.Collections, () => AppNav.OpenScreen(AppNav.Collections));
            AddHunt(bar, 2);
            AddTab(bar, 3, "Top", "trophy", AppNav.Leaderboard, () => AppNav.OpenScreen(AppNav.Leaderboard));
            AddTab(bar, 4, "Me", "user", AppNav.Profile, () => AppNav.OpenScreen(AppNav.Profile));
        }

        static RectTransform Slot(RectTransform bar, int index)
        {
            var slot = Ui.Rect("Tab " + index, bar);
            slot.anchorMin = new Vector2(index / 5f, 0f);
            slot.anchorMax = new Vector2((index + 1) / 5f, 1f);
            slot.offsetMin = slot.offsetMax = Vector2.zero;
            return slot;
        }

        void AddTab(RectTransform bar, int index, string label, string icon, string screenId, Action onClick)
        {
            var slot = Slot(bar, index);
            var active = screenId == activeScreen;
            var theme = UiTheme.Get();

            var pill = Ui.Rounded("Pill", slot, active ? ActivePill : Color.clear, 16f);
            pill.raycastTarget = false;
            pill.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(76f, 40f));

            var image = Ui.Image("Icon", slot, Icons.Get(icon));
            image.color = active ? ActiveInk : InactiveInk;
            image.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -17f), new Vector2(26f, 26f));

            var text = Ui.Text("Label", slot, label, 17f, active ? ActiveInk : InactiveInk);
            if (theme != null) text.font = theme.Body(active ? TextWeight.Bold : TextWeight.Regular);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(96f, 24f));

            var button = slot.gameObject.AddComponent<Image>();
            button.color = Color.clear;
            var click = slot.gameObject.AddComponent<Button>();
            click.targetGraphic = button;
            click.transition = Selectable.Transition.None;
            click.onClick.AddListener(() => { if (!active) onClick(); });
        }

        void AddHunt(RectTransform bar, int index)
        {
            var slot = Slot(bar, index);
            var theme = UiTheme.Get();

            var shadow = Ui.Rounded("Shadow", slot, new Color(0.15f, 0.3f, 0.6f, 0.25f), 36f);
            shadow.raycastTarget = false;
            shadow.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(72f, 72f));
            var circle = Ui.Rounded("Circle", slot, HuntFill, 34f);
            circle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(68f, 68f));
            var image = Ui.Image("Icon", circle.transform, Icons.Get("camera"));
            image.color = Color.white;
            image.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(32f, 32f));

            var text = Ui.Text("Label", slot, "Hunt", 17f, InactiveInk);
            if (theme != null) text.font = theme.Body(TextWeight.Regular);
            text.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(96f, 24f));

            var click = circle.gameObject.AddComponent<Button>();
            click.targetGraphic = circle;
            click.transition = Selectable.Transition.None;
            click.onClick.AddListener(() => AppNav.OpenHunt(startHunting: Session.ActiveHunt == null));
        }
    }
}
