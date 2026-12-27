using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AccessMod.Core;
using TMPro;
using UnityEngine;
using Wiz.Tooltips;
using Wiz.UI;
using Wiz.Utility;

namespace AccessMod
{
    /// <summary>Text that is on the screen now.</summary>
    internal static class Texts
    {
        public static bool Shown(TMP_Text text) =>
            text != null && text.isActiveAndEnabled && !string.IsNullOrEmpty(text.text) && !string.IsNullOrWhiteSpace(text.text.Replace("\u200b", ""));

        /// <summary>Null when the text isn't on the screen.</summary>
        public static string Of(TMP_Text text) => Shown(text) ? text.text : null;

        public static IEnumerable<TMP_Text> Under(Component root) => root.GetComponentsInChildren<TMP_Text>(false).Where(Shown);

        public static bool Shown(GameObject thing) => thing != null && thing.activeInHierarchy;

        public static bool Shown(Component thing) => thing != null && thing.gameObject.activeInHierarchy && (!(thing is Behaviour b) || b.enabled);

        /// <summary>What hovering would show, in the game's order.</summary>
        public static IEnumerable<Passage> Tooltips(TooltipSupplier supplier)
        {
            if (supplier == null || !supplier.isActiveAndEnabled) yield break;
            foreach (var passage in Tooltips(supplier.GetTooltips())) yield return passage;
        }

        public static IEnumerable<Passage> Tooltips(IEnumerable<Tooltip> tooltips)
        {
            foreach (var tooltip in tooltips)
            {
                if (tooltip == null) continue;
                if (tooltip is EntryGizmoTooltip card)
                {
                    var drawn = Cards.Drawn(card.owner);
                    if (drawn != null) yield return drawn;
                    continue;
                }
                var passage = new Passage(Brackets(KindLast(tooltip.Header)), Brackets(tooltip.Description));
                if (!string.IsNullOrEmpty(passage.Title) || !string.IsNullOrEmpty(passage.Body)) yield return passage;
            }
        }

        private static readonly Regex Kind = new Regex(@"^((?:<[^>]+>)*)(\[(?:artifact|potion|ritual|spell|rune)\])(.*[^>\s].*?)((?:</[^>]+>)*)$", RegexOptions.Compiled);

        /// <summary>An item's title starts with the picture of its kind. The name comes first here, and the kind after it.</summary>
        private static string KindLast(string header) => string.IsNullOrEmpty(header) ? header : Kind.Replace(header, "$1$3$4, $2");

        /// <summary>The game fills in its [Token] names only as it draws them.</summary>
        public static string Brackets(string text) => string.IsNullOrEmpty(text) ? text : DescHelper.ApplyBracketFormatting(text);

        /// <summary>Everything that hovering over any part of this would show, each once.</summary>
        public static IEnumerable<Passage> TooltipsUnder(Component root)
        {
            var seen = new HashSet<string>();
            foreach (var supplier in root.GetComponentsInChildren<TooltipSupplier>(false))
                foreach (var passage in Tooltips(supplier))
                    if (seen.Add(passage.Title + "\n" + passage.Body)) yield return passage;
        }
    }
}
