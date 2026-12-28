using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AccessMod.Core
{
    /// <summary>The one place wording is made. An event goes in, finished messages come out. It reads nothing from
    /// the game and keeps nothing between calls.</summary>
    public sealed partial class Composer
    {
        private readonly Markup _markup;
        private readonly Strings _strings;

        public Composer(Markup markup, Strings strings)
        {
            _markup = markup;
            _strings = strings;
        }

        public string Clean(string text) => _markup.Clean(text);
        public List<string> Lines(string text) => _markup.Lines(text);

        public List<Message> Compose(SpeechEvent e)
        {
            var messages = new List<Message>();
            switch (e)
            {
                case FocusLanded focus:
                    Add(messages, Category.Focus, Landing(focus), !focus.Waits);
                    Add(messages, Category.Detail, Join(". ", focus.After.Select(_markup.Clean)), false);
                    break;
                case PartChanged change:
                    Add(messages, Category.Focus, _markup.Clean(change.Text), change.AnswersKeyPress);
                    break;
                case Details details:
                {
                    var text = Join(". ", details.Passages.Select(Passage));
                    Add(messages, Category.Review, text.Length > 0 ? text : _strings.Get("details.none"), true);
                    break;
                }
                case TextShown shown:
                    Add(messages, shown.Category, _markup.Clean(shown.Text), shown.AnswersKeyPress);
                    break;
                case ModNotice notice:
                    Add(messages, notice.AnswersKeyPress ? Category.Review : notice.Category,
                        _strings.Get(notice.Key, notice.Args), notice.AnswersKeyPress);
                    break;
                default:
                    if (ComposeCombat(e, messages)) break;
                    throw new ArgumentException("no wording for " + e.GetType().Name);
            }
            return messages;
        }

        private string Landing(FocusLanded focus)
        {
            var parts = focus.Parts.Select(_markup.Clean).ToList();
            if (focus.Count > 1) parts.Add(_strings.Get("position", focus.Index, focus.Count));
            // A line of text can be both the screen's heading and what is focused.
            var label = focus.Parts.Count > 0 ? parts[0] : null;
            return Join(". ", Unrepeated(focus.Headings.Select(_markup.Clean)).Where(line => line != label).Append(Join(focus.Sentences ? ". " : ", ", parts)));
        }

        private string Passage(Passage passage) =>
            Join(". ", new[] { _markup.Clean(passage.Title), _markup.Clean(passage.Body) });

        /// <summary>A screen can show the same line twice, as a title and again below it.</summary>
        private static IEnumerable<string> Unrepeated(IEnumerable<string> lines)
        {
            var seen = new HashSet<string>();
            return lines.Where(line => line.Length > 0 && seen.Add(line));
        }

        private static void Add(List<Message> messages, Category category, string text, bool interrupts)
        {
            if (!string.IsNullOrEmpty(text)) messages.Add(new Message(category, text, interrupts));
        }

        /// <summary>Joins finished parts. Empty ones vanish, and a part that already ends in punctuation is followed
        /// by a plain space.</summary>
        public static string Join(string separator, IEnumerable<string> parts)
        {
            var sb = new StringBuilder();
            foreach (var part in parts)
            {
                if (string.IsNullOrEmpty(part)) continue;
                if (sb.Length > 0) sb.Append(Markup.EndsSentence(sb[sb.Length - 1]) ? " " : separator);
                sb.Append(part);
            }
            return sb.ToString();
        }
    }
}
