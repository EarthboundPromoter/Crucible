using System;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>What can be done with one spell or ritual of the spell book. It lies over the book and goes away with it. The game knows
    /// nothing of it.</summary>
    internal sealed class SpellMenu : Screen
    {
        private static SpellMenu _open;
        public static bool IsOpen => _open != null;

        private readonly object _over;
        private readonly Func<bool> _holds;
        private readonly Action<GraphBuilder> _build;

        private SpellMenu(object over, Func<bool> holds, Action<GraphBuilder> build)
        {
            _over = over;
            _holds = holds;
            _build = build;
        }

        /// <param name="holds">False once what the menu is about is gone.</param>
        public static void Show(object over, Func<bool> holds, Action<GraphBuilder> build) => _open = new SpellMenu(over, holds, build);

        /// <summary>The menu while the screen under it is still the one it was opened on.</summary>
        public static Screen Over(Screen under)
        {
            if (_open == null) return under;
            if (under != null && Equals(under.Key, _open._over) && _open._holds()) return _open;
            Close();
            return under;
        }

        public static void Close()
        {
            _open = null;
            Signals.Changed("spell menu");
        }

        public override object Key => this;
        public override string Name => "SpellMenu";
        public override bool IsOverlay => true;
        public override void Build(GraphBuilder b) => _build(b);

        public override bool Back()
        {
            Close();
            return true;
        }
    }
}
