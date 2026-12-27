using System.Linq;
using TMPro;
using AccessMod.Core;
using Wiz;
using Wiz.UI;
using Wiz.UI.Pause;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>The bar along the top that stays through a run: health, gold, shards, potions, artifacts and mutators.</summary>
    internal static class RunPanels
    {
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        /// <summary>How far a wizard has come, and what the next level brings.</summary>
        public static void Level(GraphBuilder b, WizardLevelGizmo gizmo, TMP_Text name = null)
        {
            string Reached() => S("wizard.level", Texts.Of(gizmo.levelText));
            b.AddItem(ControlId.ForObject(gizmo), (name == null ? new Item(Reached) : new Item(() => Texts.Of(name)).With(Reached)).With(() => Texts.Of(gizmo.xpText)));
            var unlock = gizmo.unlockEntryGizmo;
            if (Texts.Shown(unlock))
                b.AddItem(ControlId.ForObject(unlock), new Item(() => S("wizard.next-unlock")).With(() => Texts.TooltipsUnder(unlock).FirstOrDefault()?.Title)
                    .Then(() => Texts.TooltipsUnder(unlock).FirstOrDefault()?.Body).Details(() => Texts.TooltipsUnder(unlock).Skip(1)));
        }

        private static readonly Member<RunInfoMenu, TMP_Text> InfoWizard = new Member<RunInfoMenu, TMP_Text>("wizardName");
        private static readonly Member<RunInfoMenu, WizardLevelGizmo> InfoLevel = new Member<RunInfoMenu, WizardLevelGizmo>("levelGizmo");
        private static readonly Member<RunInfoMenu, TMP_Text> InfoMode = new Member<RunInfoMenu, TMP_Text>("modeText");
        private static readonly Member<RunInfoMenu, MutationStageGizmo> InfoDescent = new Member<RunInfoMenu, MutationStageGizmo>("mutationGizmo");
        private static readonly Member<RunInfoMenu, GameModeGizmo> InfoModeIcon = new Member<RunInfoMenu, GameModeGizmo>("gameModeGizmo");
        private static readonly Member<RunInfoMenu, TMP_Text> InfoTime = new Member<RunInfoMenu, TMP_Text>("timeText");

        /// <summary>The run as the pause menu sums it up.</summary>
        public static void Info(GraphBuilder b, RunInfoMenu menu)
        {
            Level(b, InfoLevel.Of(menu), InfoWizard.Of(menu));
            var icon = InfoModeIcon.Of(menu);
            Titled(b, menu, InfoMode.Of(menu), item => item.Details(() => Texts.Shown(icon) ? Texts.TooltipsUnder(icon) : new Passage[0]));
            var descent = InfoDescent.Of(menu);
            if (Texts.Shown(descent))
                b.AddItem(ControlId.ForObject(descent), new Item(() => Texts.TooltipsUnder(descent).FirstOrDefault()?.Title)
                    .Then(() => Texts.TooltipsUnder(descent).FirstOrDefault()?.Body).Details(() => Texts.TooltipsUnder(descent).Skip(1)));
            Titled(b, menu, InfoTime.Of(menu), item => item);
        }

        /// <summary>A value with the title the game sets just before it.</summary>
        private static void Titled(GraphBuilder b, RunInfoMenu menu, TMP_Text value, System.Func<Item, Item> more)
        {
            if (!Texts.Shown(value)) return;
            b.AddItem(ControlId.ForObject(value), more(new Item(() => Texts.Under(menu).TakeWhile(t => t != value).LastOrDefault()?.text).With(() => Texts.Of(value))));
        }

        public static void Potions(GraphBuilder b, GameSession session)
        {
            var panel = session.sessionUi?.potionPanel;
            if (!Texts.Shown(panel)) return;
            foreach (var one in panel.gizmos.OrderBy(p => p.Key.slotIndex))
            {
                var gizmo = one.Value;
                if (!Texts.Shown(gizmo)) continue;
                var card = Cards.Of(gizmo);
                b.AddItem(ControlId.ForObject(gizmo), new Item(() => string.Join(", ", card.Short().Where(s => !string.IsNullOrEmpty(s))))
                    .Then(card.Text).Details(card.Details).Press(() => Act.Click(gizmo.button)));
            }
        }

        public static void Build(GraphBuilder b, GameSession session, bool inFight)
        {
            var ui = session.sessionUi;
            if (ui == null) return;
            b.BeginStop("panel").PushContext(S("region.panel"));

            var back = HiddenWindow()?.hideButton;
            if (back != null) b.AddItem(ControlId.ForObject(back), Reader.Control(back, back.transform));

            if (!inFight && Texts.Shown(ui.wizardPanel))
                b.AddItem(ControlId.ForObject(ui.wizardPanel), new Item(() => Texts.Of(ui.wizardPanel.wizardName))
                    .Live(() => S("fighter.health", Fighters.ShownHealth(ui.wizardPanel.healthBar), Fighters.ShownMaxHealth(ui.wizardPanel.healthBar))));

            var resources = ui.resourcePanel;
            if (Texts.Shown(resources))
            {
                Amount(b, "gold", resources.goldLabel, resources.goldTooltip, "panel.gold");
                Amount(b, "crystals", resources.crystalsLabel, resources.crystalsTooltip, "panel.crystals");
            }

            var book = ui.spellBookButtonPanel;
            if (Texts.Shown(book) && Texts.Shown(book.spellBookButton))
                b.AddItem(ControlId.ForObject(book), new Item(() => S("book.name"))
                    .Live(() => Texts.Shown(book.shardsBox) ? session.state.Shards + " " + S("panel.shards") : null)
                    .Press(() => Act.Click(book.spellBookButton)));

            if (!inFight) Potions(b, session);

            if (Texts.Shown(ui.artifactsPanel))
                foreach (var one in ui.artifactsPanel.gizmos.Values.Where(g => Texts.Shown(g)).ToList()) Add(b, Cards.Of(one));

            if (Texts.Shown(ui.mutatorPanel))
            {
                foreach (var one in ui.mutatorPanel.mutatorGizmos.Values.Where(g => Texts.Shown(g)).ToList()) Add(b, Cards.Of(one));
                Tipped(b, ui.mutatorPanel.mutationStageGizmo);
                Tipped(b, ui.mutatorPanel.gameModeGizmo);
            }
            b.PopContext();
        }

        /// <summary>A window the player has slid out of the way to look at the map. Nothing else can be done until it is back, and only its
        /// own button, which stays on the screen, brings it.</summary>
        private static HideablePopup HiddenWindow() =>
            Menus.I.GetTopPopup() is HideablePopup popup && popup.isHidden && popup.hideButton != null && popup.hideButton.isActiveAndEnabled ? popup : null;

        /// <summary>The back key while such a window is away.</summary>
        public static bool BringBackWindow()
        {
            var popup = HiddenWindow();
            return popup != null && Act.Click(popup.hideButton);
        }

        private static void Amount(GraphBuilder b, string id, TMPro.TMP_Text label, TooltipSupplier tooltip, string name)
        {
            if (!Texts.Shown(label)) return;
            b.AddItem(ControlId.Structural(id), new Item(() => S(name)).Live(() => Texts.Of(label)).Details(() => Texts.Tooltips(tooltip)));
        }

        private static void Add(GraphBuilder b, Card card) => b.AddItem(ControlId.ForObject(card.Gizmo), Reader.Of(card));

        /// <summary>A picture whose tooltip is all it says.</summary>
        private static void Tipped(GraphBuilder b, UnityEngine.Component gizmo)
        {
            if (!Texts.Shown(gizmo)) return;
            b.AddItem(ControlId.ForObject(gizmo), new Item(() => Texts.TooltipsUnder(gizmo).Select(t => string.IsNullOrEmpty(t.Title) ? t.Body : t.Title).FirstOrDefault())
                .Then(() => Texts.TooltipsUnder(gizmo).Where(t => !string.IsNullOrEmpty(t.Title)).Select(t => t.Body).FirstOrDefault())
                .Details(() => Texts.TooltipsUnder(gizmo)));
        }
    }
}
