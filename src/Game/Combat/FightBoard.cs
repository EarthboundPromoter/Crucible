using System;
using System.Collections.Generic;
using System.Linq;
using Wiz;
using Wiz.Combat;
using Wiz.UI;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>The whole of a fight as rows, one under another: your run, you and the enemies, dice, spells, rituals, potions, the turn's
    /// buttons. It is the same while a target is chosen; only what a press does is another matter.</summary>
    internal sealed class FightBoard
    {
        public static readonly ControlId EndTurnId = ControlId.Structural("end turn");

        private readonly CombatHandler _combat;
        private readonly Func<Entity, string> _mark;
        private readonly Func<Entity, Action> _press;

        /// <param name="mark">What is said of a thing while something is being placed.</param>
        /// <param name="press">What Enter does on it. Null: nothing.</param>
        public FightBoard(CombatHandler combat, Func<Entity, string> mark, Func<Entity, Action> press)
        {
            _combat = combat;
            _mark = mark;
            _press = press;
        }

        private CombatPanel Panel => _combat.combatUi.Panel;
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        /// <param name="others">What can be chosen now and may have no place in any row.</param>
        public void Build(GraphBuilder b, IEnumerable<Entity> others = null)
        {
            b.JoinStops("run", "units", "dice", "spells", "rituals", "potions", "turn");
            Side("your run", () => RunPanels.Build(b, _combat.session, true));

            var units = new List<Entity> { _combat.entities.wizard };
            units.AddRange(Fighters.Enemies(_combat));
            var dice = Fighters.Dice(_combat);
            var spells = _combat.entities.spells.Where(s => s.Gizmo != null && s.Gizmo.gameObject.activeInHierarchy).ToList();
            var rituals = _combat.entities.rituals.Where(r => r.Gizmo != null && r.Gizmo.gameObject.activeInHierarchy).ToList();
            var placed = new HashSet<Entity>(units.Concat(dice).Concat(spells).Concat(rituals));
            if (others != null) units.AddRange(others.Where(placed.Add));

            Row(b, "units", null, units.Select(Node).Concat(Intents()));
            Row(b, "dice", "region.dice", dice.Select(Node).Concat(Pouch()));
            Row(b, "spells", "region.spells", spells.Select(Node));
            Row(b, "rituals", "region.rituals", rituals.Select(Node));
            Side("potions", () => Row(b, "potions", "region.potions", RunPanels.Potions(_combat.session)));
            Row(b, "turn", null, Buttons());
            if (dice.Count > 0) b.SetStart(ControlId.ForObject(dice[0]));
            else if (spells.Count > 0) b.SetStart(ControlId.ForObject(spells[0]));
        }

        private KeyValuePair<ControlId, Item> Node(Entity entity)
        {
            var item = CombatNodes.For(_combat, entity, () => _mark(entity));
            var press = _press(entity);
            return new KeyValuePair<ControlId, Item>(ControlId.ForObject(entity), press == null ? item : item.Press(press));
        }

        private static KeyValuePair<ControlId, Item> Node(object thing, Item item) => new KeyValuePair<ControlId, Item>(ControlId.ForObject(thing), item.Unplaced());

        /// <summary>One row and one stop for Tab. With nothing in it there is no row.</summary>
        public static void Row(GraphBuilder b, string stop, string title, IEnumerable<KeyValuePair<ControlId, Item>> things)
        {
            var seen = new HashSet<ControlId>();
            var all = things.Where(one => seen.Add(one.Key)).ToList();
            if (all.Count == 0) return;
            b.BeginStop(stop);
            if (title != null) b.PushContext(S(title));
            b.StartRow();
            foreach (var one in all) b.AddItem(one.Key, one.Value);
            b.EndRow();
            if (title != null) b.PopContext();
        }

        private static readonly HashSet<string> Failed = new HashSet<string>();

        /// <summary>A side part that fails is left out, and the fight can still be played.</summary>
        private static void Side(string what, Action build)
        {
            try { build(); }
            catch (Exception e)
            {
                if (Failed.Add(what)) Plugin.Log.LogError("[fight] " + what + " left out: " + e);
            }
        }

        private static List<KeyValuePair<ControlId, Item>> Side(string what, Func<IEnumerable<KeyValuePair<ControlId, Item>>> read)
        {
            var list = new List<KeyValuePair<ControlId, Item>>();
            Side(what, () => list.AddRange(read()));
            return list;
        }

        private List<KeyValuePair<ControlId, Item>> Intents() => Side("mutator intents", () =>
            Panel.mutatorIntentPanel.GetComponentsInChildren<MutatorIntentGizmo>(false).Select(intent =>
            {
                var card = Cards.Of(intent.miniMutatorGizmo);
                return Node(intent, new Item(() => card.Name).With(() => string.Join(", ", Texts.Under(intent.intentGizmo).Select(t => t.text)))
                    .Then(card.Text).Details(card.Details));
            }).ToList());

        private List<KeyValuePair<ControlId, Item>> Pouch() => Side("dice pouch", () =>
        {
            var list = new List<KeyValuePair<ControlId, Item>>();
            var pouch = Panel.dicePouch;
            if (Texts.Shown(pouch))
                list.Add(Node(pouch, new Item(() => Texts.TooltipsUnder(pouch).FirstOrDefault()?.Title ?? S("panel.dice-pouch"))
                    .With(() => string.Join(", ", Texts.Under(pouch).Select(t => t.text)))
                    .Then(() => Texts.TooltipsUnder(pouch).FirstOrDefault()?.Body)
                    .Details(() => Texts.TooltipsUnder(pouch))));
            foreach (var one in RollTriggers(_combat))
            {
                var trigger = one;
                list.Add(Node(trigger, new Item(() => S("die", trigger.Stacks))
                    .With(() => trigger.entry.nameLoc.Get())
                    .Then(() => Texts.Tooltips(trigger.Tooltips).FirstOrDefault()?.Body)
                    .Details(() => Texts.Tooltips(trigger.Tooltips))));
            }
            return list;
        });

        private List<KeyValuePair<ControlId, Item>> Buttons() => Side("buttons", () =>
        {
            var list = new List<KeyValuePair<ControlId, Item>>();
            var end = Panel.endTurnButton;
            if (end != null && end.button != null && end.button.isActiveAndEnabled)
                list.Add(new KeyValuePair<ControlId, Item>(EndTurnId, new Item(() => Texts.Under(end.button).Select(t => t.text).FirstOrDefault(t => !t.Trim().All(char.IsDigit)) ?? S("turn.end"))
                    .With(() => Texts.Of(end.turnNumber) is string turn ? S("turn.start", turn) : null)
                    .Live(() => _combat.AllowInput ? null : S("control.unavailable"))
                    .Details(() => Texts.Tooltips(end.turnNumberTooltip))
                    .Press(EndTurn).Unplaced()));
            var reset = Panel.resetTurnButton;
            if (reset != null && reset.isActiveAndEnabled)
                list.Add(Node(reset, new Item(() => Texts.Of(reset.text) ?? Texts.Tooltips(Panel.resetTurnTooltip).FirstOrDefault()?.Title)
                    .Live(() => reset.interactable ? null : S("control.unavailable"))
                    .Details(() => Texts.Tooltips(Panel.resetTurnTooltip))
                    .Press(ResetTurn)));
            return list;
        });

        /// <summary>A die face with an effect waiting on it, drawn as a die with a picture beside it.</summary>
        public static IEnumerable<StatusEffect> RollTriggers(CombatHandler combat) =>
            combat.entities.AliveUnits.SelectMany(u => u.statusEffects)
                .Where(s => s.entry.gizmoType == StatusEffectEntry.GizmoType.RollTrigger && Texts.Shown(combat.combatUi.GetRollTriggerStatus(s))).ToList();

        public void EndTurn()
        {
            if (!_combat.AllowInput) Speech.Notice("turn.not-now");
            else Act.Click(Panel.endTurnButton.button);
        }

        public void ResetTurn()
        {
            if (!Act.Click(Panel.resetTurnButton) && (Panel.resetTurnButton == null || !Panel.resetTurnButton.isActiveAndEnabled)) Speech.Notice("control.unavailable");
        }
    }
}
