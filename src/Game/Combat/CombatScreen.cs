using System;
using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using UnityEngine;
using Wiz;
using Wiz.Combat;
using Wiz.Rituals;
using Wiz.UI;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>The board of a fight: dice, spells, enemies, you, potions and rituals, then the buttons and the rest.</summary>
    internal sealed class CombatScreen : Screen
    {
        public readonly CombatHandler Combat;
        private readonly TurnWatch _turns;
        private Dice _lastDie;

        public CombatScreen(CombatHandler combat)
        {
            Combat = combat;
            _turns = new TurnWatch(combat);
        }

        public override object Key => Combat;
        public override string Name => "Combat";
        private CombatPanel Panel => Combat.combatUi.Panel;
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        public Dice FocusedDie => Host.Screen == this ? Host.Node?.Id.Reference as Dice : null;
        public Spell FocusedSpell => Host.Screen == this ? Host.Node?.Id.Reference as Spell : null;
        public Enemy FocusedEnemy => Host.Screen == this ? Host.Node?.Id.Reference as Enemy : null;

        public override void Build(GraphBuilder b)
        {
            _turns.Look();

            Group(b, "dice", "region.dice", Fighters.Dice(Combat), die => CombatNodes.Die(die).Press(() => Pick(die)));
            Group(b, "spells", "region.spells", Combat.entities.spells.Where(s => s.Gizmo != null && s.Gizmo.gameObject.activeInHierarchy),
                spell => CombatNodes.Spell(spell).Press(() => PlaceOrTake(spell)));
            Group(b, "enemies", "region.enemies", Fighters.Enemies(Combat), enemy => CombatNodes.For(Combat, enemy));
            Group(b, "you", "region.you", new[] { Combat.entities.wizard }, wizard => CombatNodes.For(Combat, wizard));

            b.BeginStop("items").PushContext(S("region.items"));
            foreach (var one in Combat.entities.rituals.Where(r => r.Gizmo != null && r.Gizmo.gameObject.activeInHierarchy))
            {
                var ritual = one;
                var card = Cards.Of(ritual.Gizmo);
                b.AddItem(ControlId.ForObject(ritual), new Item(() => card.Name ?? Fighters.NameOf(ritual))
                    .Live(() => ritual.BaseCooldown > 0 ? S("item.charges", S("sign.of", ritual.Stacks, ritual.BaseCooldown)) : null)
                    .Live(() => ritual.IsPlayable ? null : S("control.unavailable"))
                    .Then(card.Text).Details(card.Details)
                    .Press(() => Act.Click(ritual.Gizmo.castButtonBox.useButton)));
            }
            RunPanels.Potions(b, Combat.session);
            b.PopContext();

            b.BeginStop("fight").PushContext(S("region.status"));
            Side("buttons", () => BuildButtons(b));
            b.PopContext();

            Side("run panels", () => RunPanels.Build(b, Combat.session, true));
        }

        private readonly HashSet<string> _failed = new HashSet<string>();

        /// <summary>A side part that fails is left out, and the fight can still be played.</summary>
        private void Side(string what, Action build)
        {
            try { build(); }
            catch (Exception e)
            {
                if (_failed.Add(what)) Plugin.Log.LogError("[fight] " + what + " left out: " + e);
            }
        }

        private static void Group<T>(GraphBuilder b, string stop, string title, IEnumerable<T> things, Func<T, Item> line) where T : Entity
        {
            var ids = new List<ControlId>();
            b.BeginStop(stop).PushContext(S(title));
            foreach (var thing in things)
            {
                var id = ControlId.ForObject(thing);
                ids.Add(id);
                b.AddItem(id, line(thing));
            }
            b.PopContext();
            CombatNodes.Sideways(b, ids);
        }

        private void BuildButtons(GraphBuilder b)
        {
            var end = Panel.endTurnButton;
            if (end != null && end.button != null && end.button.isActiveAndEnabled)
                b.AddItem(EndTurnId, new Item(() => Texts.Under(end.button).Select(t => t.text).FirstOrDefault(t => !t.Trim().All(char.IsDigit)) ?? S("turn.end"))
                    .With(() => Texts.Of(end.turnNumber) is string turn ? S("turn.start", turn) : null)
                    .Live(() => Combat.AllowInput ? null : S("control.unavailable"))
                    .Details(() => Texts.Tooltips(end.turnNumberTooltip))
                    .Press(EndTurn));

            var reset = Panel.resetTurnButton;
            if (reset != null && reset.isActiveAndEnabled)
                b.AddItem(ControlId.ForObject(reset), new Item(() => Texts.Of(reset.text) ?? Texts.Tooltips(Panel.resetTurnTooltip).FirstOrDefault()?.Title)
                    .Live(() => reset.interactable ? null : S("control.unavailable"))
                    .Details(() => Texts.Tooltips(Panel.resetTurnTooltip))
                    .Press(() => Act.Click(reset)));

            var pouch = Panel.dicePouch;
            if (Texts.Shown(pouch))
                b.AddItem(ControlId.ForObject(pouch), new Item(() => Texts.TooltipsUnder(pouch).FirstOrDefault()?.Title ?? S("panel.dice-pouch"))
                    .With(() => string.Join(", ", Texts.Under(pouch).Select(t => t.text)))
                    .Then(() => Texts.TooltipsUnder(pouch).FirstOrDefault()?.Body)
                    .Details(() => Texts.TooltipsUnder(pouch)));

            foreach (var one in RollTriggers(Combat))
            {
                var trigger = one;
                b.AddItem(ControlId.ForObject(trigger), new Item(() => S("die", trigger.Stacks))
                    .With(() => trigger.entry.nameLoc.Get())
                    .Then(() => Texts.Tooltips(trigger.Tooltips).FirstOrDefault()?.Body)
                    .Details(() => Texts.Tooltips(trigger.Tooltips)));
            }

            foreach (var one in Panel.mutatorIntentPanel.GetComponentsInChildren<MutatorIntentGizmo>(false))
            {
                var intent = one;
                var card = Cards.Of(intent.miniMutatorGizmo);
                b.AddItem(ControlId.ForObject(intent), new Item(() => card.Name)
                    .With(() => string.Join(", ", Texts.Under(intent.intentGizmo).Select(t => t.text)))
                    .Then(card.Text).Details(card.Details));
            }
        }

        /// <summary>A die face with an effect waiting on it, drawn as a die with a picture beside it.</summary>
        public static IEnumerable<StatusEffect> RollTriggers(CombatHandler combat) =>
            combat.entities.AliveUnits.SelectMany(u => u.statusEffects)
                .Where(s => s.entry.gizmoType == StatusEffectEntry.GizmoType.RollTrigger && Texts.Shown(combat.combatUi.GetRollTriggerStatus(s))).ToList();

        private static readonly ControlId EndTurnId = ControlId.Structural("end turn");

        // ---- what the keys do ----

        private void Pick(Dice die)
        {
            Hand.PickOrPutDown(die);
            if (Hand.Held != die) return;
            _lastDie = die;
            // On to the spells, to the one last looked at there or the first.
            var spells = Combat.entities.spells;
            var target = _lastSpell != null && spells.Contains(_lastSpell) ? _lastSpell : spells.FirstOrDefault();
            if (target != null) Host.FocusSoon(ControlId.ForObject(target));
        }

        private Spell _lastSpell;

        private void PlaceOrTake(Spell spell)
        {
            var held = Hand.Held;
            if (held == null)
            {
                if (!Hand.TakeBack(spell)) Speech.Notice(Combat.AllowSoftInput ? "die.none-back" : "busy");
                return;
            }
            if (!Hand.Place(held, spell)) return;
            var next = Fighters.Dice(Combat).FirstOrDefault(d => d != held);
            if (next != null) Host.FocusSoon(ControlId.ForObject(next));
        }

        /// <summary>The number keys: the held die, or else the focused one, straight into that spell.</summary>
        public void PlaceIn(int number)
        {
            var die = Hand.Held ?? FocusedDie;
            var spell = Combat.entities.spells.ElementAtOrDefault(number - 1);
            if (die == null) Speech.Notice("die.none");
            else if (spell == null) Speech.Notice("die.no-spell", number);
            else Hand.Place(die, spell);
        }

        public void EndTurn()
        {
            if (!Combat.AllowInput) Speech.Notice("turn.not-now");
            else Act.Click(Panel.endTurnButton.button);
        }

        public override bool Back()
        {
            if (!Hand.PutDown()) return RunPanels.BringBackWindow();
            if (FocusedSpell != null && _lastDie != null) Host.FocusSoon(ControlId.ForObject(_lastDie));
            return true;
        }

        // ---- the game's previews ----

        /// <summary>Asks for the drawing the mouse would get by resting on the same thing.</summary>
        public override void Moved(GraphNode from, GraphNode to)
        {
            switch (from?.Id.Reference)
            {
                case Spell spell: Previews.OnSpell(spell, null, false); break;
                case Ritual ritual when ritual.Gizmo != null: Combat.previews.HoverRitual(ritual, false); break;
            }
            if (from != null && from.Id.Equals(EndTurnId)) Combat.previews.HoverEndTurn(false);

            if (to?.Id.Reference is Spell on) _lastSpell = on;
            ShowPreview(to);
        }

        private void ShowPreview(GraphNode node)
        {
            if (node == null || Combat.IsAnimatingOrArrowTargeting) return;
            if (node.Id.Reference is Spell spell && Hand.Held != null) Previews.OnSpell(spell, Hand.Held, true);
            else if (node.Id.Reference is Ritual ritual && ritual.IsPlayable && Combat.AllowInput) Combat.previews.HoverRitual(ritual, true);
            else if (node.Id.Equals(EndTurnId) && Combat.AllowInput) Combat.previews.HoverEndTurn(true);
        }

        public override void Landed(GraphNode node)
        {
            if (node.Id.Reference is Spell && Hand.Held != null) Previews.SayIfDrawn();
        }

        public void SayPreview()
        {
            ShowPreview(Host.Node);
            Previews.Say();
        }

    }
}
