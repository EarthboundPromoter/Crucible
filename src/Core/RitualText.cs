using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AccessMod.Core
{
    /// <summary>A ritual is written as all its strengths at once: "-2/-4/-4 Countdown", and "3 Energy: ..." on lines of their own. These take
    /// one strength out of it. The text goes in and comes out as the game writes it, for Markup to clean.</summary>
    public static class RitualText
    {
        private static readonly Regex Off = new Regex(@"^\s*<style=""?Disable""?>(?!\s*[-+\u2212]?[\d.,%x]+</style>).*$", RegexOptions.Compiled);
        private static readonly Regex Condition = new Regex(@"<style=""?Req""?>(.*?)</style>\s*[:\uff1a]?", RegexOptions.Compiled);
        private static readonly Regex Styles = new Regex(@"</?style[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Amounts = new Regex(@"[-+\u2212]?[\dx]+%?(?:/[-+\u2212]?[\dx]+%?)+", RegexOptions.Compiled);
        private static readonly Regex Shown = new Regex(@"<style=""?(Glow|Disable)""?>([-+\u2212]?[\d.,%x]+)</style>/?", RegexOptions.Compiled);
        private static readonly Regex Number = new Regex(@"^\D*(\d+)", RegexOptions.Compiled);

        private static IEnumerable<string> Lines(string text) => (text ?? "").Replace("\r", "").Split('\n').Where(l => l.Trim().Length > 0);

        /// <summary>What it would do now: the lit amounts, and no line whose condition isn't met.</summary>
        public static string Now(string text) => string.Join("\n", Lines(text).Where(l => !Off.IsMatch(l))
            .Select(l => Shown.Replace(l, m => m.Groups[1].Value == "Glow" ? m.Groups[2].Value : "")).Select(l => Styles.Replace(Condition.Replace(l, ""), "").Trim()));

        /// <summary>What it does with this much Energy.</summary>
        /// <param name="most">The Energy it holds when full, which is how many amounts a list has.</param>
        /// <param name="holds">Whether a line that asks for the first amount works with the second.</param>
        public static string At(string text, int energy, int most, Func<int, int, bool> holds)
        {
            var kept = new List<string>();
            foreach (var line in Lines(text))
            {
                var bare = Shown.Replace(line, m => m.Groups[2].Value + (m.Value.EndsWith("/") ? "/" : ""));
                var condition = Condition.Match(bare);
                if (condition.Success && Number.Match(Regex.Replace(condition.Groups[1].Value, "<[^>]*>", "")) is Match asks && asks.Success)
                {
                    if (!holds(int.Parse(asks.Groups[1].Value), energy)) continue;
                    bare = Condition.Replace(bare, "", 1);
                }
                bare = Amounts.Replace(bare, m =>
                {
                    var all = m.Value.Split('/');
                    return all.Length == most && energy >= 1 ? all[energy - 1] : m.Value;
                });
                kept.Add(Styles.Replace(bare, "").Trim());
            }
            return string.Join("\n", kept);
        }
    }
}
