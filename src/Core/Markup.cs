using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace AccessMod.Core
{
    /// <summary>Turns one piece of the game's TextMeshPro text into speakable text. Icons become their names, colours and
    /// sizes go. Runs on each part before parts are joined, never across a join.</summary>
    public sealed class Markup
    {
        private const char Break = '\u001e', Icon = '\u001f';

        private static readonly Regex Tag = new Regex(@"<(/?)([A-Za-z#][^<>=\s]*)([^<>]*)>", RegexOptions.Compiled);
        private static readonly Regex SpriteName = new Regex(@"name\s*=\s*""?([^""\s>]+(?:\s[^""=>]+(?=""))?)""?|^\s*=\s*""?([^""\s>]+)""?", RegexOptions.Compiled);
        private static readonly Regex IconMark = new Regex("\\s*\u001f([^\u001f]*)\u001f\\s*", RegexOptions.Compiled);
        private static readonly Regex Fraction = new Regex(@"(?<![\w/])(\d+)\s*/\s*(\d+)(?![\w/])", RegexOptions.Compiled);
        private static readonly Regex Times = new Regex(@"\s*\u00d7\s*(?=\d)|(?<=\d)\s*\u00d7", RegexOptions.Compiled);
        private static readonly Regex Plus = new Regex(@"(?<!\w)\+\s*(?=\d)", RegexOptions.Compiled);
        private static readonly Regex Minus = new Regex(@"(?<![\w)])[-\u2212](?=\d)", RegexOptions.Compiled);
        private static readonly Regex Breaks = new Regex(@"\s*\u001e[\s\u001e]*", RegexOptions.Compiled);
        private static readonly Regex Stutter = new Regex(@"([.,])(?:\s*[.,])+", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s{2,}", RegexOptions.Compiled);
        private static readonly Regex DieFace = new Regex(@"^dice(\d+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LooseMark = new Regex(@"\s+([.,;:!?])", RegexOptions.Compiled);

        private readonly Func<string, string> _iconName;
        private readonly Strings _strings;
        private readonly Action<string> _warn;
        private readonly HashSet<string> _reported = new HashSet<string>();

        /// <param name="iconName">The game's own name for a picture inside text, or null when it has none.</param>
        public Markup(Func<string, string> iconName, Strings strings, Action<string> warn)
        {
            _iconName = iconName;
            _strings = strings;
            _warn = warn;
        }

        public string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00a0', ' ').Replace("\u200b", "");
            text = StripTags(text);
            text = text.Replace('\n', Break);
            text = PlaceIcons(text);
            text = Fraction.Replace(text, m => _strings.Get("sign.of", m.Groups[1].Value, m.Groups[2].Value));
            text = Times.Replace(text, " " + _strings.Get("sign.times") + " ");
            text = Plus.Replace(text, _strings.Get("sign.plus") + " ");
            text = Minus.Replace(text, _strings.Get("sign.minus") + " ");
            text = ResolveBreaks(text);
            text = Spaces.Replace(text, " ");
            text = LooseMark.Replace(text, "$1");
            text = Stutter.Replace(text, CollapseStutter);
            return text.Trim();
        }

        /// <summary>The game says which effect of a spell would work now only by its style: Glow for yes, Disable for
        /// no. Those become words at the end of the styled stretch. Every other tag is looks alone.</summary>
        private string StripTags(string text)
        {
            var sb = new StringBuilder(text.Length);
            var styles = new Stack<string>();
            int at = 0;
            foreach (Match m in Tag.Matches(text))
            {
                sb.Append(text, at, m.Index - at);
                at = m.Index + m.Length;
                bool closes = m.Groups[1].Length > 0;
                switch (m.Groups[2].Value.ToLowerInvariant())
                {
                    case "br":
                        sb.Append('\n');
                        break;
                    case "sprite":
                        sb.Append(Icon).Append(IconWord(m.Groups[3].Value)).Append(Icon);
                        break;
                    case "style" when !closes:
                        styles.Push(m.Groups[3].Value.Trim('=', '"', ' '));
                        break;
                    case "style" when styles.Count > 0:
                    {
                        var style = styles.Pop();
                        var key = style == "Glow" ? "style.met" : style == "Disable" ? "style.unmet" : null;
                        if (key == null) break;
                        // Put it before a full stop or line end, so it stays in the sentence it is about.
                        int end = sb.Length;
                        while (end > 0 && (char.IsWhiteSpace(sb[end - 1]) || sb[end - 1] == '.')) end--;
                        if (end > 0) sb.Insert(end, ", " + _strings.Get(key));
                        break;
                    }
                }
            }
            return sb.Append(text, at, text.Length - at).ToString();
        }

        private string IconWord(string attributes)
        {
            var match = SpriteName.Match(attributes);
            var name = match.Success ? match.Groups[1].Length > 0 ? match.Groups[1].Value : match.Groups[2].Value : null;
            if (name == null)
            {
                ReportOnce("a picture with no name was dropped: " + attributes);
                return "";
            }
            var word = _iconName(name);
            if (word != null) return word.Trim();
            word = _strings.TryGet("icon." + name.ToLowerInvariant());
            if (word != null) return word;
            var face = DieFace.Match(name);
            if (face.Success) return _strings.Get("die", face.Groups[1].Value);
            ReportOnce("no word for the picture \"" + name + "\", so its file name is spoken");
            return name.Replace('_', ' ').ToLowerInvariant();
        }

        /// <summary>The game often draws a picture and then writes the same word beside it. It is said once.</summary>
        private static string PlaceIcons(string text)
        {
            var sb = new StringBuilder();
            int at = 0;
            bool afterIcon = false;
            foreach (Match m in IconMark.Matches(text))
            {
                sb.Append(text, at, m.Index - at);
                afterIcon &= m.Index == at;
                at = m.Index + m.Length;
                var word = m.Groups[1].Value;
                if (sb.Length > 0 && sb[sb.Length - 1] != '(') sb.Append(' ');
                bool written = StartsWithWord(text, at, word) || !afterIcon && EndsWithWord(sb, word)
                    || One(word) is string one && (StartsWithWord(text, at, one) || !afterIcon && EndsWithWord(sb, one));
                if (word.Length > 0 && !written) sb.Append(word).Append(' ');
                afterIcon = true;
            }
            return sb.Append(text, at, text.Length - at).ToString();
        }

        /// <summary>The game names some pictures in the plural and writes the singular beside them: the picture Spells, then "Spell".</summary>
        private static string One(string word) => word.Length > 3 && word.EndsWith("s", StringComparison.OrdinalIgnoreCase) ? word.Substring(0, word.Length - 1) : null;

        private static bool StartsWithWord(string text, int at, string word) =>
            string.Compare(text, at, word, 0, word.Length, StringComparison.CurrentCultureIgnoreCase) == 0
            && (at + word.Length >= text.Length || !char.IsLetter(text[at + word.Length]) || text[at + word.Length] == 's');

        private static bool EndsWithWord(StringBuilder sb, string word)
        {
            var before = sb.ToString().TrimEnd();
            return before.EndsWith(word, StringComparison.CurrentCultureIgnoreCase)
                && (before.Length == word.Length || !char.IsLetter(before[before.Length - word.Length - 1]));
        }

        private void ReportOnce(string what)
        {
            if (_reported.Add(what)) _warn("[markup] " + what);
        }

        private static string ResolveBreaks(string text) => Breaks.Replace(text, m =>
        {
            if (m.Index == 0 || m.Index + m.Length == text.Length) return "";
            return EndsSentence(text[m.Index - 1]) ? " " : ". ";
        });

        /// <summary>True when nothing needs adding between this character and what follows it.</summary>
        internal static bool EndsSentence(char c) => ".,:;!?\u2026\u3002\uff01\uff1f\uff1a\u3001".IndexOf(c) >= 0;

        /// <summary>Doubled punctuation collapses to its first mark. Three or more dots are the writer's own pause.</summary>
        private static string CollapseStutter(Match m)
        {
            foreach (char c in m.Value)
                if (c != '.') return m.Value.Substring(0, 1);
            return m.Value.Length >= 3 ? "..." : ".";
        }
    }
}
