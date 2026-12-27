using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>What the terms on the focused thing mean, one to a line. It lies over the screen it was opened on and goes away with it.
    /// The game knows nothing of it.</summary>
    internal sealed class DetailsList : Screen
    {
        public static DetailsList Open { get; private set; }

        private readonly object _over;
        private readonly List<string> _lines;

        private DetailsList(object over, List<string> lines)
        {
            _over = over;
            _lines = lines;
        }

        /// <summary>One thing to say is said at once. More open the list. What was heard on landing is left out.</summary>
        public static void Show(IEnumerable<Passage> passages, IEnumerable<string> heard)
        {
            var fresh = Passage.Fresh(passages, heard, Speech.Clean);
            if (fresh.Count < 2)
            {
                Speech.Raise(() => new Details { Passages = fresh });
                return;
            }
            Open = new DetailsList(Host.Screen.Key, fresh.Select(p => Composer.Join(". ", new[] { Speech.Clean(p.Title), Speech.Clean(p.Body) })).ToList());
        }

        /// <summary>The list while the screen under it is still the one it was opened on.</summary>
        public static Screen Over(Screen under)
        {
            if (Open == null) return under;
            if (under != null && Equals(under.Key, Open._over)) return Open;
            Close();
            return under;
        }

        public static void Close()
        {
            Open = null;
            Signals.Changed("details");
        }

        public override object Key => this;
        public override string Name => "Details";
        public override bool IsOverlay => true;

        public override void Build(GraphBuilder b)
        {
            for (int i = 0; i < _lines.Count; i++)
            {
                var line = _lines[i];
                b.AddItem(ControlId.Structural("detail " + i), new Item(line));
            }
        }

        public override bool Back()
        {
            Close();
            return true;
        }
    }
}
