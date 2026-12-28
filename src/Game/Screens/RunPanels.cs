using System.Collections.Generic;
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

        private static readonly Member<PotionPanel, List<PotionSlotGizmo>> PotionSlots = new Member<PotionPanel, List<PotionSlotGizmo>>("_slots");

        /// <summary>Every potion slot, the empty ones too.</summary>
        public static List<KeyValuePair<ControlId, Item>> Potions(GameSession session)
        {
            var list = new List<KeyValuePair<ControlId, Item>>();
            var panel = session.sessionUi?.potionPanel;
            if (!Texts.Shown(panel)) return list;
            var slots = PotionSlots.Of(panel);
            for (int i = 0; i < slots.Count; i++)
            {
                if (!Texts.Shown(slots[i])) continue;
                var gizmo = panel.gizmos.FirstOrDefault(p => p.Key.slotIndex == i).Value;
                var item = Texts.Shown(gizmo) ? Reader.Of(Cards.Of(gizmo)).Press(() => Act.Click(gizmo.button)) : new Item(() => S("potion.empty"));
                list.Add(new KeyValuePair<ControlId, Item>(ControlId.ForObject(slots[i]), item));
            }
            return list;
        }

        /// <summary>What stays on the screen through a run. A sighted player can look at it, and mostly use it, from everywhere.</summary>
        /// <param name="inFight">Health and potions have places of their own on the board.</param>
        public static void Build(GraphBuilder b, GameSession session, bool inFight)
        {
            var ui = session.sessionUi;
            if (ui == null) return;
            var row = new List<KeyValuePair<ControlId, Item>>();
            void Put(ControlId id, Item item) => row.Add(new KeyValuePair<ControlId, Item>(id, item.Unplaced()));

            var back = HiddenWindow()?.hideButton;
            if (back != null) Put(ControlId.ForObject(back), Reader.Control(back, back.transform));

            if (!inFight && Texts.Shown(ui.wizardPanel))
                Put(ControlId.ForObject(ui.wizardPanel), new Item(() => Texts.Of(ui.wizardPanel.wizardName))
                    .Live(() => S("fighter.health", Fighters.ShownHealth(ui.wizardPanel.healthBar), Fighters.ShownMaxHealth(ui.wizardPanel.healthBar))));

            var book = ui.spellBookButtonPanel;
            if (Texts.Shown(book) && Texts.Shown(book.spellBookButton))
                Put(ControlId.ForObject(book), new Item(() => S("book.name"))
                    .Live(() => Texts.Shown(book.shardsBox) ? session.state.Shards + " " + S(session.state.Shards == 1 ? "panel.shard" : "panel.shards") : null)
                    .Press(() => Act.Click(book.spellBookButton)));

            var resources = ui.resourcePanel;
            if (Texts.Shown(resources))
            {
                if (Texts.Shown(resources.goldLabel)) Put(ControlId.Structural("gold"), Amount(resources.goldLabel, resources.goldTooltip, "panel.gold"));
                if (Texts.Shown(resources.crystalsLabel)) Put(ControlId.Structural("crystals"), Amount(resources.crystalsLabel, resources.crystalsTooltip, "panel.crystals"));
            }

            if (!inFight) row.AddRange(Potions(session).Select(p => new KeyValuePair<ControlId, Item>(p.Key, p.Value.Unplaced())));

            if (Texts.Shown(ui.artifactsPanel))
                foreach (var one in ui.artifactsPanel.gizmos.Values.Where(g => Texts.Shown(g))) Put(ControlId.ForObject(one), Reader.Of(Cards.Of(one)));

            if (Texts.Shown(ui.mutatorPanel))
            {
                foreach (var one in ui.mutatorPanel.mutatorGizmos.Values.Where(g => Texts.Shown(g))) Put(ControlId.ForObject(one), Reader.Of(Cards.Of(one)));
                foreach (var one in new UnityEngine.Component[] { ui.mutatorPanel.mutationStageGizmo, ui.mutatorPanel.gameModeGizmo })
                    if (Texts.Shown(one)) Put(ControlId.ForObject(one), Tipped(one));
            }
            FightBoard.Row(b, "run", "region.panel", row);
        }

        /// <summary>Beside a window that covers what is under it, but not the bar along the top. It is a group of its own, and the window is where
        /// the player starts.</summary>
        public static void Over(GraphBuilder b)
        {
            var session = GameSessionManager.Session;
            if (session?.sessionUi == null || !Scenes.IsOpen(Scenes.Combat) && !Scenes.IsOpen(Scenes.World)) return;
            // The pause menu, and what is opened from it, covers the bar as well.
            if (Menus.I.openPopups.Any(p => p is PausePopup)) return;
            try { Build(b, session, false); }
            catch (System.Exception e) { Plugin.Log.LogError("[run] left out: " + e); }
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

        private static Item Amount(TMP_Text label, TooltipSupplier tooltip, string name) =>
            new Item(() => S(name)).Live(() => Texts.Of(label)).Details(() => Texts.Tooltips(tooltip));

        /// <summary>A picture whose tooltip is all it says.</summary>
        public static Item Tipped(UnityEngine.Component gizmo) =>
            new Item(() => Texts.TooltipsUnder(gizmo).Select(t => string.IsNullOrEmpty(t.Title) ? t.Body : t.Title).FirstOrDefault())
                .Then(() => Texts.TooltipsUnder(gizmo).Where(t => !string.IsNullOrEmpty(t.Title)).Select(t => t.Body).FirstOrDefault())
                .Details(() => Texts.TooltipsUnder(gizmo));
    }
}
