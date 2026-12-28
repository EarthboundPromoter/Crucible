using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AccessMod.Core
{
    /// <summary>Turns one piece of the game's TextMeshPro text into speakable text. Icons become their names, colours and
    /// sizes go. Runs on each part before parts are joined, never across a join.</summary>
    public sealed class Markup
    {
        private const char Break = '\u001e', Icon = '\u001f';

        // A die's face, and the die of any value, are kept as single marks until the signs around them are settled.
        private const char Face = '\ue000', AnyDie = '\ue020';
        private const string Faces = "[\ue001-\ue009]";

        private static readonly Regex Tag = new Regex(@"<(/?)([A-Za-z#][^<>=\s]*)([^<>]*)>", RegexOptions.Compiled);
        private static readonly Regex SpriteName = new Regex(@"name\s*=\s*""?([^""\s>]+(?:\s[^""=>]+(?=""))?)""?|^\s*=\s*""?([^""\s>]+)""?", RegexOptions.Compiled);
        private static readonly Regex IconMark = new Regex("\\s*\u001f([^\u001f]*)\u001f\\s*", RegexOptions.Compiled);
        private static readonly Regex DieFace = new Regex(@"^dice(\d)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Values = new Regex(@"<style=""?(?:Glow|Disable)""?>[-+\u2212]?[\d.,%x]+</style>(?:/<style=""?(?:Glow|Disable)""?>[-+\u2212]?[\d.,%x]+</style>)*", RegexOptions.Compiled);
        private static readonly Regex Value = new Regex(@"<style=""?(Glow|Disable)""?>([^<]*)</style>", RegexOptions.Compiled);

        private static readonly Regex Total = new Regex("(^|\u001e)\\s*\\(\\s*([-+\u2212]?[\\d\ue020][^()\u001e]*[^()\\s\\d\u001e][^()\u001e]*?)\\s*\\)", RegexOptions.Compiled);
        private static readonly Regex Count = new Regex(@"\s*\(x\s?(\d+)\)", RegexOptions.Compiled);
        private static readonly Regex Roll = new Regex("(?:(?<n>\\d+(?:/\\d+)*|\ue020)\\s+)?(?<a>" + Faces + ")\\s*[-\u2013]\\s*(?<b>" + Faces + ")", RegexOptions.Compiled);
        private static readonly Regex NamedDice = new Regex(@"\d\s+[^\s.,:;]+\s*$", RegexOptions.Compiled);
        private static readonly Regex LoneFace = new Regex(Faces, RegexOptions.Compiled);
        private static readonly Regex Fraction = new Regex(@"(?<![\w/])(\d+)\s*/\s*(\d+)(?![\w/])", RegexOptions.Compiled);
        private static readonly Regex Range = new Regex(@"(?<![\w/.,-])(\d+)\s?[-\u2013]\s?(\d+)(?![\w/-])", RegexOptions.Compiled);
        private static readonly Regex OrMore = new Regex("(\\d)\\+(?!\\s*[\\d\ue020])", RegexOptions.Compiled);
        private static readonly Regex Percent = new Regex(@"\s*%", RegexOptions.Compiled);
        private static readonly Regex Times = new Regex(@"\s*\u00d7\s*|(?<![\p{L}\d])x\s?(?=\d)|(?<=\d)x(?![\p{L}\d])", RegexOptions.Compiled);
        private static readonly Regex Plus = new Regex(@"[ ]*\+[ ]*", RegexOptions.Compiled);
        private static readonly Regex EqualSign = new Regex(@"[ ]*=[ ]*", RegexOptions.Compiled);
        private static readonly Regex Arrow = new Regex(@"[ ]*\u2192[ ]*", RegexOptions.Compiled);
        private static readonly Regex Minus = new Regex("(?<![\\w)])[-\u2212\u2013](?=\\d|\\s?\ue020)\\s?", RegexOptions.Compiled);
        private static readonly Regex Per = new Regex(@"\s*/(?=(?:turn|cast|enemy|battle|hit|round)\b)", RegexOptions.Compiled);
        private static readonly Regex Breaks = new Regex(@"\s*\u001e[\s\u001e]*", RegexOptions.Compiled);
        private static readonly Regex Stutter = new Regex(@"([.,])(?:\s*[.,])+", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s{2,}", RegexOptions.Compiled);
        private static readonly Regex LooseMark = new Regex(@"\s+([.,;:!?)])", RegexOptions.Compiled);
        private static readonly Regex LooseOpening = new Regex(@"\(\s+", RegexOptions.Compiled);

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

        public string Clean(string text) => Finish(ResolveBreaks(Words(text)));

        /// <summary>The same text, one entry for each line the game draws.</summary>
        public List<string> Lines(string text) =>
            Words(text).Split(Break).Select(line => Finish(line.Trim())).Where(line => line.Any(char.IsLetterOrDigit)).ToList();

        private string Words(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00a0', ' ').Replace("\u200b", "");
            text = Values.Replace(text, OneValue);
            text = StripTags(text).Replace('\n', Break);
            return Signs(PlaceIcons(text));
        }

        private static string Finish(string text)
        {
            text = Spaces.Replace(text, " ");
            text = LooseOpening.Replace(text, "(");
            text = LooseMark.Replace(text, "$1");
            return Stutter.Replace(text, CollapseStutter).Trim();
        }

        /// <summary>A screen reader skips most signs, or says them only at some settings, so each is a word here.</summary>
        private string Signs(string text)
        {
            text = Total.Replace(text, m => m.Groups[1].Value + _strings.Get("text.total", m.Groups[2].Value));
            text = Count.Replace(text, " $1");
            text = Roll.Replace(text, m =>
            {
                int a = m.Groups["a"].Value[0] - Face, b = m.Groups["b"].Value[0] - Face;
                var n = m.Groups["n"].Value;
                if (n.Length > 0) return _strings.Get(n == "1" ? "dice.one-of" : "dice.some-of", n, a, b);
                return NamedDice.IsMatch(text.Substring(0, m.Index)) ? ", " + _strings.Get("sign.range", a, b) : _strings.Get("dice.of", a, b);
            });
            text = LoneFace.Replace(text, m => _strings.Get("die", m.Value[0] - Face));
            text = Fraction.Replace(text, m => _strings.Get("sign.of", m.Groups[1].Value, m.Groups[2].Value));
            text = Range.Replace(text, m => _strings.Get("sign.range", m.Groups[1].Value, m.Groups[2].Value));
            text = OrMore.Replace(text, m => _strings.Get("slot.min", m.Groups[1].Value));
            text = Percent.Replace(text, " " + _strings.Get("sign.percent"));
            text = Times.Replace(text, " " + _strings.Get("sign.times") + " ");
            text = Minus.Replace(text, " " + _strings.Get("sign.minus") + " ");
            text = Plus.Replace(text, " " + _strings.Get("sign.plus") + " ");
            text = EqualSign.Replace(text, " " + _strings.Get("sign.equals") + " ");
            text = Arrow.Replace(text, " " + _strings.Get("sign.becomes") + " ");
            text = Per.Replace(text, " " + _strings.Get("sign.per") + " ");
            return text.Replace(AnyDie.ToString(), _strings.Get("icon.dicex"));
        }

        /// <summary>A ritual writes one value for each amount of Energy and lights the one that counts now. With none lit, all are said.</summary>
        private static string OneValue(Match m)
        {
            var all = new List<string>();
            foreach (Match value in Value.Matches(m.Value))
            {
                if (value.Groups[1].Value == "Glow") return value.Groups[2].Value;
                all.Add(value.Groups[2].Value);
            }
            return string.Join(", ", all);
        }

        /// <summary>The game says which effect of a spell would work now only by its style: Glow for yes, Disable for no. The one that would is
        /// marked in words, between its condition and what it does. Every other tag is looks alone.</summary>
        private string StripTags(string text)
        {
            var sb = new StringBuilder(text.Length);
            var styles = new Stack<KeyValuePair<string, int>>();
            int at = 0, condition = -1;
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
                    {
                        bool inCondition = false;
                        foreach (var style in styles) inCondition |= IsCondition(style.Key);
                        sb.Append(Icon).Append(IconWord(m.Groups[3].Value, inCondition)).Append(Icon);
                        break;
                    }
                    case "style" when !closes:
                        styles.Push(new KeyValuePair<string, int>(m.Groups[3].Value.Trim('=', '"', ' '), sb.Length));
                        break;
                    case "style" when styles.Count > 0:
                    {
                        var style = styles.Pop();
                        if (IsCondition(style.Key)) condition = sb.Length;
                        if (style.Key != "Glow" || sb.Length == style.Value) break;
                        if (condition > style.Value)
                        {
                            while (condition > style.Value && (char.IsWhiteSpace(sb[condition - 1]) || ":\uff1a.".IndexOf(sb[condition - 1]) >= 0)) condition--;
                            sb.Insert(condition, ", " + _strings.Get("style.met"));
                        }
                        else sb.Insert(style.Value, _strings.Get("style.met") + ": ");
                        condition = -1;
                        break;
                    }
                }
            }
            return sb.Append(text, at, text.Length - at).ToString();
        }

        private static bool IsCondition(string style) => style.StartsWith("Req", StringComparison.OrdinalIgnoreCase) || style.StartsWith("Trig", StringComparison.OrdinalIgnoreCase);

        private string IconWord(string attributes, bool inCondition)
        {
            var match = SpriteName.Match(attributes);
            var name = match.Success ? match.Groups[1].Length > 0 ? match.Groups[1].Value : match.Groups[2].Value : null;
            if (name == null)
            {
                ReportOnce("a picture with no name was dropped: " + attributes);
                return "";
            }
            if (string.Equals(name, "dicex", StringComparison.OrdinalIgnoreCase)) return AnyDie.ToString();
            var face = DieFace.Match(name);
            // "If 6" needs no more than the number. Elsewhere it is a die to be rolled or got.
            if (face.Success) return inCondition ? face.Groups[1].Value : ((char)(Face + int.Parse(face.Groups[1].Value))).ToString();
            var word = _iconName(name);
            if (word != null) return word.Trim();
            word = _strings.TryGet("icon." + name.ToLowerInvariant());
            if (word != null) return word;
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
                bool written = StartsWithWord(text, at, word) || !afterIcon && EndsWithWord(sb, word);
                if (word.Length > 0 && !written) sb.Append(word).Append(' ');
                afterIcon = true;
            }
            return sb.Append(text, at, text.Length - at).ToString();
        }

        private static readonly char[] WordEnds = " .,;:!?()/+-=%\n\u001e\u001f".ToCharArray();

        private static bool StartsWithWord(string text, int at, string word)
        {
            int end = at;
            for (int left = WordsIn(word); left > 0 && end < text.Length; left--)
            {
                if (end > at) end++;
                int next = text.IndexOfAny(WordEnds, end);
                end = next < 0 ? text.Length : next;
            }
            return Same(text.Substring(at, end - at), word);
        }

        private static bool EndsWithWord(StringBuilder sb, string word)
        {
            var before = sb.ToString().TrimEnd();
            int start = before.Length;
            for (int left = WordsIn(word); left > 0 && start > 0; left--) start = before.LastIndexOfAny(WordEnds, Math.Max(0, start - 1)) is int i && i >= 0 ? i : 0;
            return Same(before.Substring(start).Trim(WordEnds), word);
        }

        private static int WordsIn(string word) => word.Split(' ').Length;

        /// <summary>The picture and the word beside it can differ in their ending: Spells and Spell, Health Lost and Health Loss.</summary>
        private static bool Same(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase)) return a.Length > 0;
            int alike = 0;
            while (alike < a.Length && alike < b.Length && char.ToLowerInvariant(a[alike]) == char.ToLowerInvariant(b[alike])) alike++;
            return alike >= Math.Max(4, Math.Max(a.Length, b.Length) - 2);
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
