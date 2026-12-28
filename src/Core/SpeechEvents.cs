using System;
using System.Collections.Generic;
using System.Linq;

namespace AccessMod.Core
{
    /// <summary>What kind of thing a message is. Each has its own on/off setting, except Review.</summary>
    public enum Category
    {
        Focus, Detail, Turn, Intent, Result, Status, Preview, Warning, Announcement, Dialogue, Review,
    }

    /// <summary>A fact taken from the game, with no wording. Text fields hold the game's raw text.</summary>
    public abstract class SpeechEvent { }

    /// <summary>The player landed on something, or a screen opened with it focused.</summary>
    public sealed class FocusLanded : SpeechEvent
    {
        public List<string> Headings = new List<string>();  // of a screen that has just opened, or a group just entered
        public List<string> Parts = new List<string>();     // what the control is, short
        public List<string> After = new List<string>();     // its longer text, said after it and cut by the next move
        public int Index, Count;                            // place among its neighbours; 0 when it has none worth saying
        public bool Sentences;                              // each part ends like a sentence: it is a card, and one part is its text
        public bool Waits;                                  // the game moved the focus, so nothing is cut
    }

    /// <summary>The focused control changed in place: a slider moved, a die went into a slot.</summary>
    public sealed class PartChanged : SpeechEvent
    {
        public string Text;
        public bool AnswersKeyPress;
    }

    /// <summary>A title and its text, from one of the game's tooltips or cards.</summary>
    public sealed class Passage
    {
        public string Title;
        public string Body;
        public Passage(string title, string body) { Title = title; Body = body; }

        /// <summary>Each passage once, without those that say only what has been heard.</summary>
        public static List<Passage> Fresh(IEnumerable<Passage> passages, IEnumerable<string> heard, Func<string, string> clean)
        {
            var known = new HashSet<string>(heard.Select(clean));
            var seen = new HashSet<string>();
            return passages.Where(p =>
            {
                string title = clean(p.Title), body = clean(p.Body);
                var news = body.Length > 0 ? body : title;
                return news.Length > 0 && !known.Contains(news) && seen.Add(title + "\n" + body);
            }).ToList();
        }
    }

    /// <summary>The longer text of what is focused, on request.</summary>
    public sealed class Details : SpeechEvent
    {
        public List<Passage> Passages = new List<Passage>();
    }

    /// <summary>Text the game put on screen by itself.</summary>
    public sealed class TextShown : SpeechEvent
    {
        public Category Category = Category.Announcement;
        public string Text;
        public bool AnswersKeyPress;
    }

    /// <summary>A line of the mod's own, by string-table key.</summary>
    public sealed class ModNotice : SpeechEvent
    {
        public Category Category = Category.Announcement;
        public string Key;
        public object[] Args = new object[0];
        public bool AnswersKeyPress;
    }

    public sealed class Message
    {
        public readonly Category Category;
        public readonly string Text;
        /// <summary>Cuts current speech. Otherwise it waits its turn.</summary>
        public readonly bool Interrupts;

        public Message(Category category, string text, bool interrupts)
        {
            Category = category;
            Text = text;
            Interrupts = interrupts;
        }
    }
}
