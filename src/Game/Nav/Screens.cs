using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Wiz;
using Wiz.MainMenu;
using Wiz.UI;
using Wiz.UI.Pause;
using Wiz.UI.Summary;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>Which screen the player is in. The topmost thing that takes the mouse's clicks is the one.</summary>
    internal static class Screens
    {
        private static readonly Dictionary<UiPopup, Screen> Popups = new Dictionary<UiPopup, Screen>();
        private static CombatScreen _combat;
        private static MapScreen _map;
        private static SceneScreen _scene;

        public static Screen Pick()
        {
            if (HelpScreen.IsOpen) return HelpScreen.Instance;
            return DetailsList.Over(Under());
        }

        private static Screen Under()
        {
            if (Menus.I == null || SceneController.I == null || SceneController.I.IsLoadingScene) return null;

            var session = GameSessionManager.Session;
            DropClosed();
            var popup = Menus.I.GetTopPopup();
            if (popup != null && !(popup is HideablePopup hideable && hideable.isHidden))
            {
                if (!Popups.TryGetValue(popup, out var screen))
                    Popups[popup] = screen = popup is SpellBookPopup book ? new SpellBookScreen(book) : (Screen)new PopupScreen(popup);
                return screen;
            }

            var menu = session?.sessionUi?.potionPanel == null ? null : session.sessionUi.potionPanel.Dropdown;
            if (menu != null && menu.isActiveAndEnabled) return new PotionMenuScreen(session.sessionUi.potionPanel, menu);

            if (Scenes.IsOpen(Scenes.Combat) && session?.Combat != null && !session.Combat.isCopy)
            {
                var combat = session.Combat;
                if (combat.combatUi?.Panel == null || combat.controls == null || combat.entities?.wizard == null) return null;
                if (Targeting.IsUp(combat)) return Targeting.Screen(combat);
                if (_combat == null || _combat.Combat != combat) _combat = new CombatScreen(combat);
                return _combat;
            }
            if (Scenes.IsOpen(Scenes.World) && session?.map != null)
            {
                if (_map == null || _map.Map != session.map) _map = new MapScreen(session);
                return _map;
            }
            if (Scenes.IsOpen(Scenes.Summary)) return Scene<SummaryUi>("Summary");
            if (Scenes.IsOpen(Scenes.WizardSelect) && InputController.I?.WizardSelectControls != null)
                return WizardSelectScreen.For(InputController.I.WizardSelectControls);
            if (Scenes.IsOpen(Scenes.MainMenu)) return Scene<MainMenuUi>("MainMenu");
            return null;
        }

        private static void DropClosed()
        {
            if (Popups.Count == 0) return;
            foreach (var popup in Popups.Keys.ToList())
                if (popup == null || !Menus.I.openPopups.Contains(popup))
                {
                    Popups.Remove(popup);
                    Host.Forget(popup);
                }
        }

        private static Screen Scene<T>(string name) where T : MonoBehaviour, IControlsUi
        {
            if (_scene == null || _scene.Root == null || !(_scene.Root is T))
            {
                var root = Object.FindFirstObjectByType<T>();
                if (root == null) return null;
                _scene = new SceneScreen(root, name);
            }
            return _scene;
        }
    }

    /// <summary>Any popup, from what the game itself lists as its controls.</summary>
    internal sealed class PopupScreen : Screen
    {
        private readonly UiPopup _popup;

        public PopupScreen(UiPopup popup) { _popup = popup; }

        public override object Key => _popup;
        public override string Name => _popup == null ? "closed popup" : _popup.GetType().Name;

        private static readonly Member<RewardPopup, BaseButton> Skip = new Member<RewardPopup, BaseButton>("skipButton");

        /// <summary>Rewards come up one by one, and the skip button last. What a draft offers can be picked once all of it is dealt.</summary>
        public override bool Ready
        {
            get
            {
                if (_popup is RewardPopup rewards) return Texts.Shown(Skip.Of(rewards));
                var picks = _popup.GetComponentsInChildren<ItemSelectGizmo>(false);
                return picks.Length == 0 || picks.Any(p => p.pickButton != null && p.pickButton.IsInteractable());
            }
        }

        private IEnumerable<Selectable> Reachable()
        {
            if (_popup is IControlsUi listed)
            {
                var controls = listed.GetNavigationSelectables().Where(s => !Reader.IsRunInfo(s)).ToList();
                if (Reader.Usable(controls).Count > 0) return controls;
            }
            return _popup.GetComponentsInChildren<Selectable>(false);
        }

        /// <summary>The texts of a shop are titles over its shelves, and are met on the way.</summary>
        public override IEnumerable<string> Heading() =>
            _popup is Wiz.WorldMap.ShopPopup ? new[] { Plugin.Strings.Get("region.shop") } : Reader.Heading(_popup, Reachable());

        public override void Build(GraphBuilder b)
        {
            var setup = (_popup as ITabsUi)?.Tabs;
            var tabs = setup?.tabButtons;
            Reader.Build(b, _popup, Reachable(), tabs?.Where(t => t.button != null).Select(t => (Selectable)t.button.button).ToList(),
                () => setup?.ActiveTab?.button?.button);
            if (_popup is PausePopup pause && Texts.Shown(pause.runInfoMenu)) RunPanels.Info(b, pause.runInfoMenu);
        }

        public override bool Back()
        {
            if (!_popup.IsClosable || _popup.closeButton == null || !_popup.closeButton.isActiveAndEnabled) return false;
            return Act.Click(_popup.closeButton);
        }
    }

    /// <summary>A scene whose interface is one object, read the same way.</summary>
    internal sealed class SceneScreen : Screen
    {
        public readonly MonoBehaviour Root;
        private readonly string _name;

        public SceneScreen(MonoBehaviour root, string name)
        {
            Root = root;
            _name = name;
        }

        public override object Key => Root;
        public override string Name => _name;
        private IEnumerable<Selectable> Reachable() => ((IControlsUi)Root).GetNavigationSelectables();
        public override IEnumerable<string> Heading() => Reader.Heading(Root, Reachable());
        public override void Build(GraphBuilder b) => Reader.Build(b, Root, Reachable());
    }
}
