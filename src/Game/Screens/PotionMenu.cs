using WrathAccess.UI.Graph;
using Wiz.UI;

namespace AccessMod
{
    /// <summary>The little menu a potion opens, in a fight and on the map.</summary>
    internal sealed class PotionMenuScreen : Screen
    {
        private readonly PotionPanel _panel;
        private readonly ContextDropdown _menu;

        public PotionMenuScreen(PotionPanel panel, ContextDropdown menu)
        {
            _panel = panel;
            _menu = menu;
        }

        public override object Key => _menu;
        public override string Name => "PotionMenu";

        public override void Build(GraphBuilder b)
        {
            foreach (var entry in _menu.items)
            {
                if (entry == null) continue;
                var item = entry;
                b.AddItem(ControlId.ForObject(item), new Item(() => item.itemText.text)
                    .With(() => item.button.interactable ? null : Plugin.Strings.Get("control.unavailable"))
                    .Press(() => Act.Click(item.button)));
            }
        }

        /// <summary>The game draws a potion's effect while the mouse is on "use".</summary>
        public override void Moved(GraphNode from, GraphNode to)
        {
            if (from?.Id.Reference is ContextDropdownItem left && left != null) left.button.Hovered?.Invoke(false);
            if (to?.Id.Reference is ContextDropdownItem on && on != null && on.button.interactable) on.button.Hovered?.Invoke(true);
        }

        public override void Landed(GraphNode node) => Previews.SayIfDrawn();

        public override bool Back()
        {
            _panel.CloseContextMenu();
            Speech.Notice("target.cancelled");
            return true;
        }
    }
}
