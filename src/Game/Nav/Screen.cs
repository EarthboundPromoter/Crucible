using System;
using System.Collections.Generic;
using System.Linq;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>One thing the player can be in: a popup, the map, a fight, choosing a target. It declares its controls anew each time it is
    /// asked, from what the game shows then. The host keeps the place, moves it, and says it.</summary>
    internal abstract class Screen
    {
        /// <summary>The game object or name it stands for. The place in it is kept while this stays the same.</summary>
        public abstract object Key { get; }

        public virtual string Name => GetType().Name;

        /// <summary>Said once, before the first control, when the screen opens. The game's raw text.</summary>
        public virtual IEnumerable<string> Heading() { yield break; }

        public abstract void Build(GraphBuilder b);

        /// <summary>The back key. False when there is nothing to cancel here.</summary>
        public virtual bool Back() => false;

        /// <summary>The focus moved. Either can be null. This runs before the control is read, so what the game draws in answer is read too.</summary>
        public virtual void Moved(GraphNode from, GraphNode to) { }

        /// <summary>The control's own line has been raised. What is raised here is said after it.</summary>
        public virtual void Landed(GraphNode node) { }

        /// <summary>The screen is no longer the one the player is in.</summary>
        public virtual void Left() { }

        /// <summary>False while the game is still laying it out or playing a change on it. Nothing is read until a signal comes with this
        /// true, so it may only wait for what the game announces.</summary>
        public virtual bool Ready => true;

        /// <summary>A list of ours that lies over a screen. The screen below is still where the player is, and keeps what was begun in it.</summary>
        public virtual bool IsOverlay => false;
    }

    /// <summary>Shorthand for declaring a control. Everything is read when it is spoken, not when it is declared.</summary>
    internal sealed class Item
    {
        /// <summary>Longer text, sent after the rest as its own message.</summary>
        public const string After = "after";

        /// <summary>What a card says it does, in its place in the line. It is longer text too, and follows the same switch.</summary>
        public const string Body = "body";

        private readonly List<NodeAnnouncement> _parts = new List<NodeAnnouncement>();
        private readonly NodeVtable _table = new NodeVtable();
        private Func<IEnumerable<Core.Passage>> _details;

        public Item(Func<string> label) => Say(label, AnnouncementKinds.Label);
        public Item(string label) : this(() => label) { }

        private Item Say(Func<string> text, string kind, bool live = false)
        {
            _parts.Add(new NodeAnnouncement(text, live, kind));
            return this;
        }

        public Item With(Func<string> text) => Say(text, null);

        /// <summary>Also spoken by itself when it changes while focused.</summary>
        public Item Live(Func<string> text) => Say(text, AnnouncementKinds.Value, true);

        /// <summary>The same, but only changes that come while this holds are spoken.</summary>
        public Item LiveWhile(Func<bool> aloud, Func<string> text)
        {
            Live(text);
            _parts[_parts.Count - 1].Aloud = aloud;
            return this;
        }

        /// <summary>The one chosen of its group. Tab lands on it, and it is spoken when it becomes the one.</summary>
        public Item Chosen(Func<string> text) => Say(text, AnnouncementKinds.Selected, true);

        public Item Then(Func<string> text) => Say(text, After);

        public Item Text(Func<string> text) => Say(text, Body);

        /// <summary>A card: its parts are said as sentences.</summary>
        public Item Sentences()
        {
            _table.Sentences = true;
            return this;
        }

        /// <summary>Said without its place among its neighbours, and not counted there.</summary>
        public Item Unplaced()
        {
            _table.SpeaksOwnPosition = true;
            return this;
        }

        /// <summary>The card line by line, when it is another than the parts and the details one after the other.</summary>
        public Item Lines(Func<List<string>> read)
        {
            _table.Lines = read;
            return this;
        }

        public Item Press(Action action)
        {
            _table.OnActivate = action;
            return this;
        }

        public Item Adjust(Action<int, bool> action)
        {
            _table.OnAdjust = action;
            return this;
        }

        /// <summary>What the details key reads.</summary>
        public Item Details(Func<IEnumerable<Core.Passage>> read)
        {
            _details = read;
            _table.OnTooltip = () => DetailsList.Show(read(), _parts.Select(part => part.Text()));
            return this;
        }

        public Item If(bool condition, Func<Item, Item> more) => condition ? more(this) : this;

        /// <summary>Each fact a line, each thing it does a line, and then what isn't in the spoken line at all.</summary>
        private List<string> Card()
        {
            var lines = new List<string>();
            foreach (var part in _parts)
                if (part.Kind == After || part.Kind == Body) lines.AddRange(Speech.Lines(part.Text()));
                else lines.Add(Speech.Clean(part.Text()));
            if (_details != null) lines.AddRange(Extra(_details(), _parts.Select(part => part.Text())));
            return lines.Where(line => line.Length > 0).ToList();
        }

        /// <summary>What kind of thing it is, which has no title, comes before what its terms mean.</summary>
        public static IEnumerable<string> Extra(IEnumerable<Core.Passage> passages, IEnumerable<string> heard) =>
            Core.Passage.Fresh(passages, heard, Speech.Clean).OrderBy(p => string.IsNullOrEmpty(p.Title) ? 0 : 1)
                .Select(p => Core.Composer.Join(". ", new[] { Speech.Clean(p.Title), Speech.Clean(p.Body) }));

        public static implicit operator NodeVtable(Item item)
        {
            item._table.Announcements = item._parts;
            if (item._table.Lines == null) item._table.Lines = item.Card;
            return item._table;
        }
    }
}
