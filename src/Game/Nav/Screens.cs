using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using UnityEngine;
using UnityEngine.UI;
using Wiz;
using Wiz.MainMenu;
using Wiz.UI;
using Wiz.UI.Pause;
using Wiz.EndScreen;
using Wiz.UI.Codex;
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
            return DetailsList.Over(SpellMenu.Over(Under()));
        }

        private static Screen Under()
        {
            if (Menus.I == null || SceneController.I == null || SceneController.I.IsLoadingScene) return null;

            var session = GameSessionManager.Session;
            DropClosed();
            var popup = Menus.I.GetTopPopup();
            // A potion's menu can be opened over a window, and lies on top of it. Only the pause menu comes over both.
            var menu = session?.sessionUi?.potionPanel == null ? null : session.sessionUi.potionPanel.Dropdown;
            if (menu != null && menu.isActiveAndEnabled && !(popup is PausePopup)) return new PotionMenuScreen(session.sessionUi.potionPanel, menu);
            // The summary of a past run is a scene that opens over the menu it was asked for in, which stays open under it.
            if (Scenes.IsOpen(Scenes.Summary) && !(popup is SpellInfoPopup) && Scene<SummaryUi>("Summary") is Screen summary) return summary;
            if (popup != null && !(popup is HideablePopup hideable && hideable.isHidden))
            {
                if (!Popups.TryGetValue(popup, out var screen))
                    Popups[popup] = screen = popup is SpellBookPopup book ? new SpellBookScreen(book) : (Screen)new PopupScreen(popup);
                return screen;
            }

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
                // What was found can be taken once it has come up. Until then its button is off.
                if (_popup is ChooseRewardPopup found)
                {
                    var things = found.GetComponentsInChildren<RewardGizmo>(false);
                    return things.Length == 0 || things.Any(t => t.RewardButton.interactable);
                }
                var picks = _popup.GetComponentsInChildren<ItemSelectGizmo>(false);
                return picks.Length == 0 || picks.Any(p => p.pickButton != null && p.pickButton.IsInteractable());
            }
        }

        private IEnumerable<Selectable> Reachable()
        {
            if (_popup is IControlsUi listed)
            {
                var controls = listed.GetNavigationSelectables().Where(s => !Reader.IsRunInfo(s)).ToList();
                Unwritten.AddSearch(controls, _popup);
                if (Reader.Usable(controls).Count > 0) return controls;
            }
            return _popup.GetComponentsInChildren<Selectable>(false);
        }

        /// <summary>The texts of a shop are titles over its shelves, and are met on the way.</summary>
        public override IEnumerable<string> Heading() =>
            _popup is Wiz.WorldMap.ShopPopup ? new[] { Plugin.Strings.Get("region.shop") } : Reader.Heading(_popup, Reachable());

        public override void Build(GraphBuilder b)
        {
            b.Unnumbered = _popup is RewardPopup;
            var setup = (_popup as ITabsUi)?.Tabs;
            var tabs = setup?.tabButtons;
            Reader.Build(b, _popup, Reachable(), tabs?.Where(t => t.button != null).Select(t => (Selectable)t.button.button).ToList(),
                () => setup?.ActiveTab?.button?.button);
            if (_popup is PausePopup pause && Texts.Shown(pause.runInfoMenu)) RunPanels.Info(b, pause.runInfoMenu);
            if (_popup is UnlockPopup unlock && Unlocked.Of(unlock) is GameObject shown && shown != null)
                foreach (var picture in new Component[] { shown.GetComponentInChildren<GameModeGizmo>(false), shown.GetComponentInChildren<MutationStageGizmo>(false) })
                    if (Texts.Shown(picture)) b.AddItem(ControlId.ForObject(picture), RunPanels.Tipped(picture));
            RunPanels.Over(b);
        }

        private static readonly Member<UnlockPopup, GameObject> Unlocked = new Member<UnlockPopup, GameObject>("_unlockObject");
        private static readonly Member<SpellInfoPopup, SpellGizmo> InfoSpell = new Member<SpellInfoPopup, SpellGizmo>("spellGizmo");

        /// <summary>What the mouse would do by resting there, where the game shows something for it: a row of past runs comes into view, and the
        /// full card of a spell shows it with an upgrade, or without any.</summary>
        public override void Moved(GraphNode from, GraphNode to)
        {
            if (from?.Id.Reference is Component left && left != null) Hover(left, false);
            _preview = null;
            if (!(to?.Id.Reference is Component on) || on == null) return;
            if (Unwritten.Run(on) is RunHistoryGizmo run) Unwritten.Show(run);
            if (!(_popup is SpellInfoPopup info)) return;
            var card = Cards.Of(InfoSpell.Of(info));
            string Shown() => string.Join("\n", new[] { card.Text() }.Concat(card.Needs()).Where(t => !string.IsNullOrEmpty(t)));
            var before = Shown();
            Hover(on, true);
            var after = Shown();
            if (after != before) _preview = after;
        }

        private string _preview;

        private static void Hover(Component on, bool rests)
        {
            if (on.GetComponentInParent<UpgradeBox>() is UpgradeBox box) box.hovered?.Invoke(rests);
            else if (on.GetComponentInParent<BaseVersionBox>() is BaseVersionBox plain) plain.hovered?.Invoke(rests);
        }

        /// <summary>In the codex, resting on a thing takes the mark of a new one off it. That is done once it has been read.</summary>
        public override void Landed(GraphNode node)
        {
            if (_preview != null)
            {
                var text = _preview;
                Speech.RaiseLast(() => new TextShown { Category = Category.Preview, Text = text });
            }
            if (node.Id.Reference is Selectable control && control != null && control.GetComponentInParent<CatalogGizmo>() is CatalogGizmo thing && Texts.Shown(thing.newlyUnlockMarker))
            {
                thing.button.Hovered?.Invoke(true);
                thing.button.Hovered?.Invoke(false);
            }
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
        public override void Build(GraphBuilder b)
        {
            Reader.Build(b, Root, Reachable());
            if (Root is SummaryUi end && !end.ShowingRunSummary && Texts.Shown(end.wizardLevelGizmo)) RunPanels.Level(b, end.wizardLevelGizmo, end.wizardNameText);
        }
    }
}
