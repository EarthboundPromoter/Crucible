using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AccessMod.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wiz.MainMenu;
using Wiz.UI;
using Wiz.UI.Summary;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>Turns any screen of the game's into controls, knowing only how the game builds them: which controls it lists as reachable, the
    /// component that owns each one, the text and cards drawn on it, and the markers it switches on and off.</summary>
    internal static class Reader
    {
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        /// <summary>The controls, and before them the screen's other text, each piece a line of its own.</summary>
        public static void Build(GraphBuilder b, Component root, IEnumerable<Selectable> reachable, ICollection<Selectable> tabs = null, Func<Selectable> open = null)
        {
            var controls = Usable(reachable);
            var owners = Owners(controls, root.transform);

            if (tabs != null && tabs.Count > 0)
            {
                b.BeginStop("tabs");
                foreach (var one in controls.Where(tabs.Contains))
                {
                    var tab = one;
                    b.AddItem(ControlId.ForObject(tab), Control(tab, owners[tab]).Chosen(() => open?.Invoke() == tab ? S("control.selected") : null));
                }
                // Each page keeps a place of its own. With one place for all, the Back button they share would be the place left from the last page.
                var page = open?.Invoke();
                b.BeginStop(page == null ? "content" : "content " + page.GetInstanceID());
                controls.RemoveAll(tabs.Contains);
            }

            var cards = Cards.Under(root).Where(c => !owners.Values.Any(o => c.Gizmo.transform.IsChildOf(o) || o.IsChildOf(c.Gizmo.transform))).ToList();
            // A text comes before the first control that is laid out after it, so a title is met on the way to what it is over.
            var texts = Loose(root, owners.Values, cards).Where(t => !IsWizardLevel(t) && Unwritten.Line(t) != null).ToList();
            var places = controls.Select(c => Place(owners[c], root.transform)).ToList();
            var before = texts.ToLookup(t =>
            {
                var place = Place(t.transform, root.transform);
                int next = places.FindIndex(p => Compare(p, place) > 0);
                return next < 0 ? controls.Count : next;
            });
            void Labels(int at)
            {
                foreach (var text in before[at])
                {
                    var shown = text;
                    b.AddLabel(ControlId.ForObject(text), () => Texts.Shown(shown) ? Unwritten.Line(shown) : null);
                }
            }
            if (controls.Count > 0) Labels(0);
            foreach (var card in cards) b.AddItem(ControlId.ForObject(card.Gizmo), Of(card));
            for (int i = 0; i < controls.Count; i++)
            {
                if (i > 0) Labels(i);
                b.AddItem(ControlId.ForObject(controls[i]), Control(controls[i], owners[controls[i]]));
            }
            Labels(controls.Count);
            if (controls.Count > 0) b.SetStart(ControlId.ForObject(controls[0]));
        }

        /// <summary>Where a thing stands in the layout: its number among its neighbours, at each level from the top.</summary>
        private static List<int> Place(Transform t, Transform root)
        {
            var place = new List<int>();
            for (; t != null && t != root; t = t.parent) place.Insert(0, t.GetSiblingIndex());
            return place;
        }

        private static int Compare(List<int> a, List<int> b)
        {
            for (int i = 0; i < a.Count && i < b.Count; i++)
                if (a[i] != b[i]) return a[i].CompareTo(b[i]);
            return a.Count.CompareTo(b.Count);
        }

        /// <summary>The screen's text as it would be read out on opening. A long page is left to be read line by line.</summary>
        public static IEnumerable<string> Heading(Component root, IEnumerable<Selectable> reachable)
        {
            var owners = Owners(Usable(reachable), root.transform);
            int length = 0;
            foreach (var text in Loose(root, owners.Values, Cards.Under(root)))
            {
                var line = Unwritten.Line(text);
                if (line == null) continue;
                yield return line;
                length += text.text.Length;
                if (length > 500) yield break;
            }
        }

        public static List<Selectable> Usable(IEnumerable<Selectable> reachable) =>
            reachable.Where(s => s != null && !(s is Scrollbar) && (s.isActiveAndEnabled || Unwritten.Run(s) != null)).Distinct().ToList();

        /// <summary>The run in the pause menu is numbers whose meaning is in their place, so RunPanels.Info reads it.</summary>
        public static bool IsRunInfo(Component part) => part != null && part.GetComponentInParent<Wiz.UI.Pause.RunInfoMenu>() != null;

        /// <summary>The wizard's level at the end of a run, which RunPanels.Level reads.</summary>
        private static bool IsWizardLevel(TMP_Text text) => text.GetComponentInParent<SummaryUi>() is SummaryUi end
            && (text == end.wizardNameText || text.GetComponentInParent<WizardLevelGizmo>() != null);

        private static IEnumerable<TMP_Text> Loose(Component root, ICollection<Transform> owned, List<Card> cards) =>
            Texts.Under(root).Where(t => !IsRunInfo(t) && !owned.Any(o => t.transform.IsChildOf(o)) && !cards.Exists(c => t.transform.IsChildOf(c.Gizmo.transform)));

        // ---- which part of the screen belongs to a control ----

        /// <summary>For each control, the highest thing above it that the game made a component for and that holds no other control.</summary>
        public static Dictionary<Selectable, Transform> Owners(List<Selectable> controls, Transform root)
        {
            var counts = new Dictionary<Transform, int>();
            foreach (var control in controls)
            {
                // The upgrade boxes on a card are part of it, and don't make its own button share it.
                var box = control.GetComponentInParent<UpgradeBox>();
                for (var t = control.transform; t != null && t != root; t = t.parent)
                {
                    counts.TryGetValue(t, out int n);
                    counts[t] = n + 1;
                    if (box != null && t == box.transform) break;
                }
            }
            var owners = new Dictionary<Selectable, Transform>();
            foreach (var control in controls)
            {
                var best = control.transform;
                for (var t = control.transform; t != null && t != root && counts.TryGetValue(t, out int n) && n == 1; t = t.parent)
                    if (IsOwner(t)) best = t;
                owners[control] = best;
            }
            return owners;
        }

        private static readonly Assembly GameCode = typeof(UiPopup).Assembly;

        private static bool IsOwner(Transform t)
        {
            bool own = false;
            foreach (var part in t.GetComponents<MonoBehaviour>())
            {
                if (part == null || part.GetType().Assembly != GameCode) continue;
                // A whole panel is never the label of the one button on it.
                if (part is UiPanel || part is IControlsUi || part is TabMenu) return false;
                if (part is Selectable || part is TooltipSupplier || part is Fader) continue;
                own = true;
            }
            return own;
        }

        // ---- one control ----

        public static Item Of(Card card) => new Item(() => card.Name).With(() => string.Join(", ", card.Facts().Where(s => !string.IsNullOrEmpty(s))))
            .Text(card.Text).With(() => Needs(card)).Details(card.Details).Sentences();

        private static string Needs(Card card) => Composer.Join(". ", card.Needs().Select(Speech.Clean));

        public static Item Control(Selectable control, Transform owner, Func<string> label = null)
        {
            if (label == null && Unwritten.Run(control) is RunHistoryGizmo run) return Unwritten.RunRow(run);
            var cards = Cards.Under(owner);
            var beside = Unwritten.SliderBeside(control, out var amount);
            var value = amount ?? ValueText(control, owner);
            // What it is comes before what is written by it, such as a price.
            string Drawn() => Composer.Join(", ", cards.SelectMany(card => card.Short).Select(Speech.Clean));
            var item = label != null ? new Item(label) : cards.Count > 0 ? new Item(Drawn).With(() => Label(control, owner, value)) : new Item(() => Label(control, owner, value));
            switch (control)
            {
                case Toggle toggle:
                    item.Live(() => S(toggle.isOn ? "control.on" : "control.off"));
                    break;
                case Slider slider:
                    item.Live(() => value != null ? value.text : slider.wholeNumbers ? slider.value.ToString("0") : slider.value.ToString("0.##"));
                    item.Adjust((sign, large) => Slide(slider, sign));
                    break;
                case TMP_Dropdown dropdown:
                    item.Live(() => value != null ? value.text : dropdown.options.ElementAtOrDefault(dropdown.value)?.text);
                    item.Adjust((sign, large) => Choose(dropdown, sign));
                    break;
                case TMP_InputField field:
                    item.With(() => S("control.edit")).Live(() => field.text);
                    break;
            }
            if (beside != null) item.Live(() => amount.text).Adjust((sign, large) => Slide(beside, sign));
            item.Live(() => Marked(owner, Selected) || Unwritten.IsOpenElement(control) || Unwritten.IsActiveProfile(control) ? S("control.selected") : null);
            item.With(() => Marked(owner, New) ? S("control.new") : null);
            item.With(() => Marked(owner, Locked) ? S("control.locked") : null);
            item.With(() => Marked(owner, Completed) ? S("control.completed") : null);
            item.With(() => control.IsInteractable() ? null : S("control.unavailable"));
            foreach (var one in cards)
            {
                var card = one;
                item.Text(card.Text).With(() => Needs(card));
            }
            if (cards.Count > 0) item.Sentences();
            if (label == null && cards.Count == 0) item.Then(() => About(control, owner, value));
            return item.Press(() => Press(control)).Details(() => Details(owner, cards));
        }

        private static IEnumerable<Passage> Details(Transform owner, List<Card> cards)
        {
            foreach (var card in cards)
                foreach (var passage in card.Details()) yield return passage;
            foreach (var supplier in owner.GetComponentsInChildren<TooltipSupplier>(false))
                if (!cards.Exists(c => supplier.transform.IsChildOf(c.Gizmo.transform)))
                    foreach (var passage in Texts.Tooltips(supplier)) yield return passage;
        }

        private static void Press(Selectable control)
        {
            switch (control)
            {
                case Slider _: return;
                case TMP_Dropdown dropdown:
                    Choose(dropdown, 1);
                    return;
                case TMP_InputField field:
                    Speech.Notice("control.typing");
                    field.Select();
                    field.ActivateInputField();
                    return;
                default:
                    // Only in the spell book does a click on one buy it.
                    if (Unwritten.CannotAfford(control)) Speech.Notice("shop.cannot-afford");
                    else if (control.GetComponentInParent<UpgradeBox>() != null) Speech.Notice("book.only-shown");
                    else Act.Click(control);
                    return;
            }
        }

        private static void Slide(Slider slider, int sign)
        {
            if (!slider.IsInteractable()) { Speech.Notice("control.unavailable"); return; }
            float step = slider.wholeNumbers ? Mathf.Max(1, Mathf.Round((slider.maxValue - slider.minValue) / 20f)) : (slider.maxValue - slider.minValue) / 20f;
            if (slider.maxValue - slider.minValue <= 20) step = slider.wholeNumbers ? 1 : step;
            slider.value = Mathf.Clamp(slider.value + sign * step, slider.minValue, slider.maxValue);
        }

        private static void Choose(TMP_Dropdown dropdown, int sign)
        {
            if (!dropdown.IsInteractable()) { Speech.Notice("control.unavailable"); return; }
            int count = dropdown.options.Count;
            if (count > 0) dropdown.value = (dropdown.value + sign + count) % count;
        }

        /// <summary>The text that shows a slider's or a list's value, which is said after the name and again as it changes.</summary>
        private static TMP_Text ValueText(Selectable control, Transform owner) =>
            control is Slider ? owner.GetComponentInChildren<LabeledSlider>()?.label
            : control is TMP_Dropdown dropdown ? dropdown.captionText : null;

        private static string Label(Selectable control, Transform owner, TMP_Text value)
        {
            if (Unwritten.IsSearch(control)) return S("control.search");
            var cards = Cards.Under(owner);
            var texts = Texts.Under(owner)
                .Where(t => t != value && !(control is TMP_InputField) && !cards.Exists(c => t.transform.IsChildOf(c.Gizmo.transform)))
                .Select(t => Speech.Clean(t.text)).Where(t => t.Length > 0).Distinct().ToList();
            if (texts.Count > 0) return Composer.Join(", ", texts);
            if (cards.Count > 0) return null;

            // A row in the settings has its name beside the control and not on it.
            var row = Beside(control, value);
            if (row != null) return row;
            var tooltip = NamedByTooltip(control, owner, value);
            if (tooltip != null) return tooltip.Title;
            return KnownPicture(control) ?? Named(control) ?? Unnamed(control);
        }

        /// <summary>What a tooltip says of the control itself, and not of some term on it: the one it has its name from, or one that is headed
        /// with that name or with nothing.</summary>
        private static string About(Selectable control, Transform owner, TMP_Text value)
        {
            var named = NamedByTooltip(control, owner, value);
            if (named != null) return named.Body;
            var tooltip = Texts.TooltipsUnder(owner).FirstOrDefault();
            if (tooltip == null) return null;
            var title = Speech.Clean(tooltip.Title);
            return title.Length == 0 || title == Speech.Clean(Label(control, owner, value)) ? tooltip.Body : null;
        }

        /// <summary>The tooltip a control with no text of its own takes its name from. One with a body alone is named by that.</summary>
        private static Passage NamedByTooltip(Selectable control, Transform owner, TMP_Text value)
        {
            if (Texts.Under(owner).Any(t => t != value) || Beside(control, value) != null) return null;
            // While a draft is open the game switches off the tooltips of the rewards behind it, which are all the name they have.
            var tooltip = Texts.TooltipsUnder(owner).FirstOrDefault() ?? (owner.GetComponentInChildren<RewardGizmo>() is RewardGizmo reward && reward.tooltipSupplier != null
                ? Texts.Tooltips(reward.tooltipSupplier.GetTooltips()).FirstOrDefault() : null);
            return tooltip == null || !string.IsNullOrEmpty(tooltip.Title) ? tooltip : new Passage(tooltip.Body, null);
        }

        private static string Beside(Selectable control, TMP_Text value)
        {
            if (!(control is Toggle || control is Slider || control is TMP_Dropdown || control is TMP_InputField)) return null;
            var t = control.transform.parent;
            for (int up = 0; up < 3 && t != null; up++, t = t.parent)
            {
                if (t.GetComponentsInChildren<Selectable>(false).Count(s => s != control && !(s is Scrollbar) && !s.transform.IsChildOf(control.transform)) > 0) return null;
                var text = Texts.Under(t).FirstOrDefault(x => x != value && !x.transform.IsChildOf(control.transform));
                if (text != null) return text.text;
            }
            return null;
        }

        /// <summary>Buttons with only a picture, by the field the game keeps them in.</summary>
        private static string KnownPicture(Selectable control)
        {
            var popup = control.GetComponentInParent<UiPopup>();
            if (popup != null && control == popup.closeButton) return S("control.close");
            if (popup is HideablePopup hideable && control == hideable.hideButton) return S("control.hide");
            return null;
        }

        /// <summary>A link shown as a logo is called after it in the scene: TweenButton_Discord.</summary>
        private static string Named(Selectable control)
        {
            var match = Regex.Match(control.name, @"Button_(\p{L}[^()]*)");
            return match.Success ? match.Groups[1].Value.Replace('_', ' ').Trim() : null;
        }

        private static readonly HashSet<string> Reported = new HashSet<string>();

        private static string Unnamed(Selectable control)
        {
            var path = Paths.Of(control.transform);
            if (Reported.Add(path)) Plugin.Log.LogWarning("[read] no name for " + path + " (" + control.GetType().Name + ")");
            return S("control.unlabeled");
        }

        // ---- what a control shows by a mark alone ----

        internal static readonly Regex Selected = new Regex("^_?((selected|pick(ed)?|active|toggled|using)(Highlight|Marker|Overlay|Mark|Image)|checkMark)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        internal static readonly Regex New = new Regex("^_?(newlyUnlockMarker|newStuffFX)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        internal static readonly Regex Locked = new Regex("^_?(lock(ed)?(Image|Marker|Icon|Overlay)|unlockableOverlay)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        internal static readonly Regex Completed = new Regex("^_?completionMarker$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Dictionary<KeyValuePair<Type, Regex>, FieldInfo[]> Marks = new Dictionary<KeyValuePair<Type, Regex>, FieldInfo[]>();

        /// <summary>The fields of a component that hold such a mark. The game names them the same way throughout.</summary>
        internal static FieldInfo[] MarksOn(Type type, Regex names)
        {
            var key = new KeyValuePair<Type, Regex>(type, names);
            if (Marks.TryGetValue(key, out var fields)) return fields;
            var found = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                found.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(f => names.IsMatch(f.Name) && (f.FieldType == typeof(GameObject) || typeof(Component).IsAssignableFrom(f.FieldType))));
            return Marks[key] = found.ToArray();
        }

        public static bool Marked(Transform owner, Regex names)
        {
            foreach (var part in owner.GetComponents<MonoBehaviour>())
            {
                if (part == null || part.GetType().Assembly != GameCode) continue;
                foreach (var field in MarksOn(part.GetType(), names))
                {
                    var mark = field.GetValue(part);
                    if (mark is GameObject thing ? Texts.Shown(thing) : mark is Component c && Texts.Shown(c)) return true;
                }
            }
            return false;
        }
    }
}
