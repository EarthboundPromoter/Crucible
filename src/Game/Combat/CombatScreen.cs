using System;
using System.Collections.Generic;
using System.Linq;
using Wiz;
using Wiz.Combat;
using Wiz.Rituals;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>A fight while the player can act or look.</summary>
    internal sealed class CombatScreen : Screen
    {
        public readonly CombatHandler Combat;
        public readonly FightBoard Board;
        private readonly TurnWatch _turns;
        private Dice _lastDie;
        private bool _begun;

        public CombatScreen(CombatHandler combat)
        {
            Combat = combat;
            _turns = new TurnWatch(combat);
            Board = new FightBoard(combat, Fit, Press);
        }

        public override object Key => Combat;
        public override string Name => "Combat";

        /// <summary>The board is up before the first dice are, and is read once the game hands it over.</summary>
        public override bool Ready => _turns.Begun || Combat.AllowInput;

        public Dice FocusedDie => Host.Screen == this ? Host.Node?.Id.Reference as Dice : null;
        public Spell FocusedSpell => Host.Screen == this ? Host.Node?.Id.Reference as Spell : null;
        public Enemy FocusedEnemy => Host.Screen == this ? Host.Node?.Id.Reference as Enemy : null;

        public override void Build(GraphBuilder b)
        {
            _turns.Look();

            Board.Build(b);
            // The way in is by the dice.
            if (_begun || !_turns.Begun) return;
            _begun = true;
            var first = Fighters.Dice(Combat).FirstOrDefault();
            if (first == null) Signals.Changed("fight begun");
            else Host.FocusSoon(ControlId.ForObject(first));
        }

        /// <summary>While a die is held the game marks the spells that would take it.</summary>
        private static string Fit(Entity entity) =>
            entity is Spell spell && Hand.Held != null ? Plugin.Strings.Get(Hand.Fits(spell, Hand.Held) ? "die.valid" : "die.invalid") : null;

        private Action Press(Entity entity)
        {
            switch (entity)
            {
                case Dice die: return () => Pick(die);
                case Spell spell: return () => PlaceOrTake(spell);
                case Ritual ritual: return () => Act.Click(ritual.Gizmo.castButtonBox.useButton);
                default: return null;
            }
        }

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
            if (from != null && from.Id.Equals(FightBoard.EndTurnId)) Combat.previews.HoverEndTurn(false);

            if (to?.Id.Reference is Spell on) _lastSpell = on;
            ShowPreview(to);
        }

        private void ShowPreview(GraphNode node)
        {
            if (node == null || Combat.IsAnimatingOrArrowTargeting) return;
            if (node.Id.Reference is Spell spell && Hand.Held != null) Previews.OnSpell(spell, Hand.Held, true);
            else if (node.Id.Reference is Ritual ritual && ritual.IsPlayable && Combat.AllowInput) Combat.previews.HoverRitual(ritual, true);
            else if (node.Id.Equals(FightBoard.EndTurnId) && Combat.AllowInput) Combat.previews.HoverEndTurn(true);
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
