using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using UnityEngine;
using UnityEngine.UI;
using Wiz;
using Wiz.Cam;
using Wiz.UI;
using Wiz.UserData;
using Wiz.WizardSelect;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>The menu the game opens on: the wizards, an unfinished run, the profile, and once a wizard is chosen, how to start.</summary>
    internal sealed class WizardSelectScreen : Screen
    {
        private static readonly Member<WizardSelectControls, WizardSelectHandler> Handler = new Member<WizardSelectControls, WizardSelectHandler>("_selectHandler");
        private static readonly Member<WizardSelectModelHandler, Dictionary<WizardEntry, WizardInfoGizmo>> Infos =
            new Member<WizardSelectModelHandler, Dictionary<WizardEntry, WizardInfoGizmo>>("_infoGizmos");

        private WizardSelectHandler _handler;

        /// <summary>Null when the scene is there but not set up yet.</summary>
        public static WizardSelectScreen For(WizardSelectControls controls)
        {
            var handler = Handler.Of(controls);
            if (handler?.setup == null || handler.Ui == null || handler.ActivePhase == null) return null;
            // Continue was pressed: the camera flies out, and the run opens when it is there. The buttons left on the screen are done with.
            if (CameraController.I != null && CameraController.I.blendCompleteEvent != null) return null;
            Instance._handler = handler;
            return Instance;
        }

        private static readonly WizardSelectScreen Instance = new WizardSelectScreen();

        // Each half keeps its own place.
        public override object Key => "wizard select " + _handler.ActivePhase;
        public override string Name => "WizardSelect " + _handler.ActivePhase;
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);
        private WizardSelectUi Ui => _handler.Ui;
        private WizardDetailsPanel Panel => _handler.Ui.wizardDetails;

        public override IEnumerable<string> Heading()
        {
            if (_handler.IsInMainPhase())
            {
                foreach (var text in Texts.Under(Ui.phaseInfoPanel)) yield return text.text;
                if (Texts.Shown(Ui.activeGamePanel)) yield return Texts.Of(Ui.activeGamePanel.runInfoText);
            }
            else
            {
                yield return Texts.Of(Panel.nameText);
                if (Texts.Of(Panel.levelGizmo.levelText) is string level) yield return S("wizard.level", level);
            }
        }

        public override void Build(GraphBuilder b)
        {
            if (!Ui.IsFocused) return;
            if (_handler.IsInMainPhase()) Main(b);
            else Wizard(b);
        }

        private void Main(GraphBuilder b)
        {
            Plain(b, Ui.activeGamePanel.continueButton);
            Plain(b, Ui.activeGamePanel.abandonButton);
            foreach (var one in _handler.models.characterButtons)
            {
                var wizard = one.Key;
                var model = one.Value;
                if (model == null || !Usable(model.button)) continue;
                b.AddItem(ControlId.ForObject(model), new Item(() => Unlocked(wizard) ? Info(wizard).nameText.text : S("control.locked"))
                    .With(() => Unlocked(wizard) ? S("wizard.level", Info(wizard).levelText.text) : null)
                    .Then(() => Texts.Tooltips(model.tooltipSupplier).Select(t => Composer.Join(". ", new[] { t.Title, t.Body })).FirstOrDefault())
                    .Press(() => { if (Unlocked(wizard)) Act.Click(model.button); else Speech.Notice("control.locked"); }));
            }
            if (_handler.models.codexButton != null) Plain(b, _handler.models.codexButton.button, "control.codex");
            Plain(b, Ui.profileButton, "control.profiles");
            Plain(b, Ui.whatsNewButton, "control.whats-new");
            Plain(b, Ui.dailyRunButton.button);
            Plain(b, Ui.demoButton);
        }

        private static bool Unlocked(WizardEntry wizard) => User.Profile.profileData.progress.IsUnlocked(wizard);
        private WizardInfoGizmo Info(WizardEntry wizard) => Infos.Of(_handler.models)[wizard];

        private void Wizard(GraphBuilder b)
        {
            b.BeginStop("setup");
            Plain(b, Panel.startButton);
            foreach (var pair in _handler.wizardUi.loadoutButtons.ToList())
            {
                var loadout = pair.Key;
                var one = pair.Value;
                if (!Usable(one.button)) continue;
                // A locked set shows its name and how to get it. Its spells are not shown, and the ones on the screen are the chosen set's.
                b.AddItem(ControlId.ForObject(one), Reader.Control(one.button, one.transform, () => loadout.NameLoc.Get())
                    .Then(() => User.Profile.profileData.progress.IsUnlocked(loadout) ? LoadoutSpells() : Texts.TooltipsUnder(one).FirstOrDefault()?.Body));
            }
            foreach (var one in _handler.wizardUi.artifactButtons.Values.ToList())
                if (Usable(one.button)) b.AddItem(ControlId.ForObject(one), Reader.Control(one.button, one.transform));

            if (Texts.Shown(Panel.descentHolder))
            {
                Plain(b, Panel.descentToggle.toggle);
                if (Texts.Shown(Panel.descendModeHeader))
                    b.AddItem(ControlId.ForObject(Panel.descendModeHeader), new Item(() => Texts.Of(Panel.descendModeHeader))
                        .Then(() => Texts.Of(Panel.descendModeDescriptionText))
                        .Details(() => Texts.TooltipsUnder(Panel.mutationStageGizmo)));
                Plain(b, Panel.descentButtonNext, "wizard.descent-next");
                Plain(b, Panel.descentButtonPrevious, "wizard.descent-previous");
            }
            Plain(b, Panel.modeButton.button);
            if (Texts.Shown(Panel.selectedGameModeGizmo))
                b.AddItem(ControlId.ForObject(Panel.selectedGameModeGizmo), new Item(() => Texts.Of(Panel.selectedGameModeText))
                    .With(() => Texts.Shown(Panel.noDescentProgressAlert) ? string.Join(" ", Texts.Under(Panel.noDescentProgressAlert.transform).Select(t => t.text)) : null)
                    .Details(() => Texts.TooltipsUnder(Panel.selectedGameModeGizmo)));

            b.BeginStop("details").PushContext(S("region.details"));
            RunPanels.Level(b, Panel.levelGizmo);
            foreach (var gizmo in Panel.loadoutBox.cardGizmos)
                if (Texts.Shown(gizmo)) b.AddItem(ControlId.ForObject(gizmo), Reader.Of(Cards.Of(gizmo)));
            b.PopContext();
            b.BeginStop("back");
            Plain(b, Ui.backButton);
        }

        /// <summary>The spells beside the list belong to the loadout under the mouse, or to the chosen one.</summary>
        private string LoadoutSpells() => string.Join(", ", Panel.loadoutBox.cardGizmos.Where(g => Texts.Shown(g)).Select(Cards.SpellTitle));

        private static bool Usable(Selectable control) => control != null && control.isActiveAndEnabled;

        private static void Plain(GraphBuilder b, Selectable control, string name = null)
        {
            if (!Usable(control)) return;
            var owner = Reader.Owners(new List<Selectable> { control }, control.transform.parent)[control];
            b.AddItem(ControlId.ForObject(control), Reader.Control(control, owner, name == null ? null : () => S(name)));
        }

        /// <summary>Resting on a loadout shows its spells, which costs nothing and is undone by leaving.</summary>
        public override void Moved(GraphNode from, GraphNode to)
        {
            if (from?.Id.Reference is WizardDetailsLoadoutButton left && left != null) left.button.Hovered?.Invoke(false);
            if (to?.Id.Reference is WizardDetailsLoadoutButton on && on != null && on.button.interactable) on.button.Hovered?.Invoke(true);
        }

        public override bool Back() => !_handler.IsInMainPhase() && Act.Click(Ui.backButton);
    }
}
