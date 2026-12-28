using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wiz;
using Wiz.UI;
using Wiz.MainMenu;
using Wiz.Modes.UI;
using Wiz.UI.Codex;
using Wiz.UI.Summary;
using Wiz.UserData.UI;
using Wiz.Utility;
using Wiz.WorldMap;
using Wiz.WorldMap.Data;

namespace AccessMod
{
    /// <summary>What the game shows on some screens by a picture, a place or a scroll bar alone, which reading its texts can't find.</summary>
    internal static class Unwritten
    {
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        // ---- past runs ----

        private static readonly Member<RunHistoryGizmo, TMP_Text> RunDate = new Member<RunHistoryGizmo, TMP_Text>("dateText");
        private static readonly Member<RunHistoryGizmo, TMP_Text> RunMode = new Member<RunHistoryGizmo, TMP_Text>("modeText");
        private static readonly Member<RunHistoryGizmo, TMP_Text> RunName = new Member<RunHistoryGizmo, TMP_Text>("nameText");
        private static readonly Member<RunHistoryGizmo, TMP_Text> RunLoadout = new Member<RunHistoryGizmo, TMP_Text>("loadoutText");
        private static readonly Member<RunHistoryGizmo, TMP_Text> RunScore = new Member<RunHistoryGizmo, TMP_Text>("scoreText");
        private static readonly Member<RunHistoryGizmo, RunProgressIcons> RunIcons = new Member<RunHistoryGizmo, RunProgressIcons>("progressIcons");

        /// <summary>The game switches off the rows that are scrolled out of view. Their texts are filled in all the same.</summary>
        public static RunHistoryGizmo Run(Component control) => control.GetComponentInParent<RunHistoryGizmo>(true);

        public static Item RunRow(RunHistoryGizmo run)
        {
            var icons = RunIcons.Of(run);
            int descent = icons.mutationStageIcon.gameObject.activeSelf ? AbstractDataTable<UiTable>.I.descent.levelIcons.ToList().IndexOf(icons.mutationStageIcon.sprite) : 0;
            return new Item(() => RunName.Of(run).text)
                .With(() => S(icons.trueVictoryMarker.activeSelf ? "history.true-victory" : icons.victoryMarker.activeSelf ? "history.won" : "history.lost"))
                .With(() => RunMode.Of(run).text)
                .With(() => RunLoadout.Of(run).text)
                .With(() => descent > 0 ? S("history.descent", descent) : null)
                .With(() => S("history.encounters", icons.encountersBox.labelText.text))
                .With(() => S("history.score", RunScore.Of(run).text))
                .With(() => RunDate.Of(run).text)
                .Press(() => Act.Click(run.itemButton));
        }

        /// <summary>Brings a row of the past runs into view, which switches it on.</summary>
        public static void Show(RunHistoryGizmo run)
        {
            var scroll = run.GetComponentInParent<RunHistoryMenu>()?.scroll;
            if (scroll == null) return;
            float hidden = scroll.content.rect.height - scroll.viewport.rect.height;
            if (hidden <= 0) return;
            float top = Mathf.Abs(run.RectTrans.anchoredPosition.y) - scroll.viewport.rect.height / 2;
            scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(top / hidden);
        }

        // ---- the summary of a run ----

        private static Dictionary<Sprite, string> _tiles;

        /// <summary>One line for a text that is half of a pair: a title with its value, or a number with a picture of what it counts. Null
        /// for the half that is said with the other.</summary>
        public static string Line(TMP_Text text)
        {
            var line = text.GetComponentInParent<SummaryLine>();
            if (line != null && Texts.Shown(line.labelText) && Texts.Shown(line.valueText))
            {
                if (text == line.valueText) return null;
                if (text == line.labelText) return Speech.Clean(text.text) + ", " + Speech.Clean(line.valueText.text);
            }
            var met = text.GetComponentInParent<EncounterMarker>();
            if (met == null || met.amountLabel != text || met.icon.sprite == null) return text.text;
            if (_tiles == null)
            {
                _tiles = new Dictionary<Sprite, string>();
                foreach (var kind in Entries.LoadAll(alsoLoadExcluded: true).OfType<TileEntry>().Where(t => t.summaryIcon != null && t.showSummaryCounter).GroupBy(t => t.summaryIcon))
                    _tiles[kind.Key] = string.Join(", ", kind.Select(t => t.NameLoc.Get()).Distinct());
            }
            return _tiles.TryGetValue(met.icon.sprite, out var name) ? name + ", " + text.text.Replace("x", "").Trim() : text.text;
        }

        // ---- the codex ----

        private static readonly Member<SpellCatalogMenu, TabMenuSetup> Elements = new Member<SpellCatalogMenu, TabMenuSetup>("elementTabs");

        /// <summary>The spells have tabs of their own inside the codex's.</summary>
        public static bool IsOpenElement(Selectable control)
        {
            var menu = control.GetComponentInParent<SpellCatalogMenu>();
            return menu != null && Elements.Of(menu)?.ActiveTab?.button?.button == control;
        }

        /// <summary>The game leaves the search field out of its own list. It goes beside the sorting.</summary>
        public static void AddSearch(List<Selectable> controls, Component root)
        {
            foreach (var bar in root.GetComponentsInChildren<CatalogTopBar>(false))
                if (bar.searchInput != null && Texts.Shown(bar.searchContainer) && !controls.Contains(bar.searchInput))
                    controls.Insert(controls.IndexOf(bar.sortByButton) + 1 is int at && at > 0 ? at : controls.Count, bar.searchInput);
        }

        public static bool IsSearch(Selectable control) => control is TMP_InputField && control.GetComponentInParent<CatalogTopBar>() is CatalogTopBar bar && bar.searchInput == control;

        // ---- smaller ones ----

        private static readonly Member<RangedModifierEntryGizmo, TMP_Text> ModeAmount = new Member<RangedModifierEntryGizmo, TMP_Text>("amountText");

        /// <summary>The slider of a rule in the custom mode. The game lists only the button beside it, and drives the slider from there too.</summary>
        public static Slider SliderBeside(Selectable control, out TMP_Text amount)
        {
            amount = null;
            var rule = control.GetComponentInParent<RangedModifierEntryGizmo>();
            if (rule == null || control != rule.button || rule.slider == null || !rule.slider.isActiveAndEnabled) return null;
            amount = ModeAmount.Of(rule);
            return rule.slider;
        }

        public static bool IsActiveProfile(Selectable control) =>
            control.GetComponentInParent<ProfileGizmo>() is ProfileGizmo profile && control == profile.loadProfileButton && Texts.Shown(profile.activeMarker);

        /// <summary>The game says nothing when a buy fails for want of money: it only draws the price in red.</summary>
        public static bool CannotAfford(Selectable control) =>
            control.GetComponentInParent<ShopServiceGizmo>() is ShopServiceGizmo service && control == service.Button && !service.CanAfford(GameSessionManager.Session);
    }
}
