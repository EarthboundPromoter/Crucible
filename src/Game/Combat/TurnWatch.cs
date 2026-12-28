using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using Wiz;
using Wiz.Combat;
using Wiz.UI;

namespace AccessMod
{
    /// <summary>Says how the board stands when the game hands it to the player, and after that only what is new. It is asked whenever the
    /// board's controls are rebuilt, so nothing is said under a popup, and it keeps still while the game is playing something out.</summary>
    internal sealed class TurnWatch
    {
        private readonly CombatHandler _combat;
        private readonly Dictionary<object, string> _intents = new Dictionary<object, string>();
        private readonly Dictionary<Spell, string> _buffs = new Dictionary<Spell, string>();
        private readonly HashSet<Enemy> _met = new HashSet<Enemy>();
        private int _round = -1;
        private bool _stale;    // the game refreshed the board since the last look

        /// <summary>The player has been handed the board at least once.</summary>
        public bool Begun => _round >= 0;

        public TurnWatch(CombatHandler combat)
        {
            _combat = combat;
            combat.Refreshed += () =>
            {
                _stale = true;
                Hits.Settle();
            };
        }

        /// <summary>An error here must not take the board's controls with it. The round counts as seen, so the same error is not met every frame.</summary>
        public void Look()
        {
            try { LookNow(); }
            catch (System.Exception e)
            {
                _round = _combat.RoundNumber;
                Plugin.Log.LogError("[fight] the board could not be described: " + e);
            }
        }

        private void LookNow()
        {
            if (!_combat.AllowInput) return;
            bool turn = _combat.RoundNumber != _round;
            if (!turn && !_stale) return;
            _stale = false;
            Hits.Settle();
            Hits.TurnBegun();

            if (_round < 0)
            {
                var start = new FightStarted();
                foreach (var enemy in Fighters.Enemies(_combat)) start.Fighters.Add(Fighters.State(enemy));
                Speech.Raise(() => start);
                Plugin.Log.LogInfo("[fight] first look, round " + _combat.RoundNumber + ", " + start.Fighters.Count + " enemies, "
                    + _combat.entities.spells.Count + " spells, " + Fighters.Dice(_combat).Count + " dice");
            }
            foreach (var enemy in Fighters.Enemies(_combat))
                if (_met.Add(enemy) && _round >= 0)
                {
                    var state = Fighters.State(enemy);
                    Speech.Raise(() => new FighterArrived { Who = state.Who, Health = state.Health, MaxHealth = state.MaxHealth });
                }

            var rolled = Hits.TakeDice();
            if (turn)
            {
                _round = _combat.RoundNumber;
                _intents.Clear();
                var started = new TurnStarted { Round = _round, Dice = Fighters.Dice(_combat).Select(Fighters.Die).ToList() };
                Speech.Raise(() => started);
            }
            else
            {
                var fresh = Fighters.Dice(_combat).Where(rolled.Contains).Select(Fighters.Die).ToList();
                if (fresh.Count > 0) Speech.Raise(() => new DiceShown { Dice = fresh });
            }
            foreach (var line in Intents())
            {
                var text = string.Join(", ", line.Effects);
                if (_intents.TryGetValue(line.Who.Id, out var before) && before == text) continue;
                _intents[line.Who.Id] = text;
                line.Changed = !turn;
                if (!turn || Settings.IntentsAtTurnStart) Speech.Raise(() => line);
            }
            foreach (var spell in _combat.entities.spells)
            {
                var buff = spell.Gizmo == null ? null : CombatNodes.Buff(spell);
                _buffs.TryGetValue(spell, out var before);
                if (buff == before) continue;
                _buffs[spell] = buff;
                var who = Fighters.Of(spell);
                Speech.Raise(() => new StatusShown { Who = who, Status = buff ?? before, Gone = buff == null });
            }
        }

        /// <summary>Every line over the board that tells what is coming.</summary>
        public List<IntentShown> Intents() => Intents(_combat);

        public static List<IntentShown> Intents(CombatHandler combat)
        {
            var lines = Fighters.Enemies(combat).Select(e => new IntentShown { Who = Fighters.Of(e), Effects = Fighters.Intent(e) }).ToList();
            foreach (var gizmo in combat.combatUi.Panel.mutatorIntentPanel.GetComponentsInChildren<MutatorIntentGizmo>(false))
                lines.Add(new IntentShown
                {
                    Who = new Fighter { Id = gizmo, Name = Cards.Of(gizmo.miniMutatorGizmo).Name },
                    Effects = Texts.Under(gizmo.intentGizmo).Select(t => t.text).ToList(),
                });
            foreach (var trigger in FightBoard.RollTriggers(combat))
                lines.Add(new IntentShown
                {
                    Who = new Fighter { Id = trigger, Name = Plugin.Strings.Get("die", trigger.Stacks) },
                    Effects = new List<string> { trigger.entry.nameLoc.Get() },
                });
            return lines.Where(l => l.Effects.Count > 0).ToList();
        }

    }
}
