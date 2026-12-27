using System.Collections.Generic;
using System.Linq;

namespace AccessMod.Core
{
    /// <summary>All combat wording.</summary>
    public sealed partial class Composer
    {
        private bool ComposeCombat(SpeechEvent e, List<Message> messages)
        {
            switch (e)
            {
                case TurnStarted turn:
                    Add(messages, Category.Turn, Join(". ", new[]
                    {
                        _strings.Get("turn.start", turn.Round),
                        turn.Dice.Count == 0 ? "" : _strings.Get("turn.dice", Dice(turn.Dice)),
                    }), false);
                    return true;
                case IntentShown intent:
                {
                    var effects = Join(", ", intent.Effects.Select(_markup.Clean));
                    if (effects.Length == 0) return true;
                    Add(messages, Category.Intent,
                        _strings.Get(intent.Changed ? "intent.changed" : "intent.line", Name(intent.Who), effects), false);
                    return true;
                }
                case HealthShown health:
                {
                    int change = health.After - health.Before;
                    if (change == 0) return true;
                    var key = (change < 0 ? "health.takes" : "health.heals") + (health.Who.IsYou ? "-you" : "");
                    Add(messages, Category.Result,
                        _strings.Get(key, Name(health.Who), change < 0 ? -change : change, health.After), false);
                    return true;
                }
                case PopShown pop:
                {
                    var text = _markup.Clean(pop.Text);
                    if (text.Length == 0) return true;
                    Add(messages, Category.Result, pop.Who == null || Name(pop.Who).Length == 0 ? text : _strings.Get("pop.over", Name(pop.Who), text), false);
                    return true;
                }
                case StatusShown status:
                    Add(messages, Category.Status, _strings.Get(status.Gone ? "status.gone" : "status.now",
                        Name(status.Who), Join(" ", new[] { _markup.Clean(status.Status), _markup.Clean(status.Stacks) })), false);
                    return true;
                case FighterDied died:
                    Add(messages, Category.Result, _strings.Get(died.Who.IsYou ? "died.you" : "died.one", Name(died.Who)), false);
                    return true;
                case FighterArrived arrived:
                    Add(messages, Category.Result, _strings.Get("fighter.arrived", Name(arrived.Who), arrived.Health, arrived.MaxHealth), false);
                    return true;
                case ItemUsed used:
                    Add(messages, Category.Result, _markup.Clean(used.Name), false);
                    return true;
                case DiceShown dice:
                    if (dice.Dice.Count > 0) Add(messages, Category.Result, _strings.Get("dice.new", Dice(dice.Dice)), false);
                    return true;
                case FightEnded ended:
                    Add(messages, Category.Turn, _strings.Get(ended.Ending == Ending.Victory ? "fight.won" : "fight.lost"), false);
                    return true;
                case FightStarted start:
                    Add(messages, Category.Turn, _strings.Get("fight.starts", Join(", ", start.Fighters.Select(f =>
                        _strings.Get("fighter.brief", Name(f.Who), f.Health)))), false);
                    return true;
                case FighterState state:
                    Add(messages, Category.Result, Name(state.Who) + ", " + Join(", ", new[]
                        { _strings.Get("fighter.health", state.Health, state.MaxHealth) }.Concat(state.Statuses.Select(_markup.Clean))), false);
                    return true;
                case FighterActs acts:
                    Add(messages, Category.Result, _strings.Get("fighter.acts", Name(acts.Who)), false);
                    return true;
                case DiceLeft left:
                    Add(messages, Category.Result, left.Dice.Count == 0 ? _strings.Get("dice.none") : _strings.Get("turn.dice", Dice(left.Dice)), false);
                    return true;
                case Reply reply:
                {
                    var text = Join(". ", reply.Lines.SelectMany(Compose).Select(m => m.Text));
                    Add(messages, Category.Review, text.Length > 0 ? text : _strings.Get(reply.EmptyKey), true);
                    return true;
                }
                case PreviewShown preview:
                    Add(messages, Category.Preview, Preview(preview), false);
                    return true;
            }
            return false;
        }

        public string Name(Fighter who)
        {
            if (who.IsYou) return _strings.Get("fighter.you");
            var name = _markup.Clean(who.Name);
            return who.Number.HasValue ? _strings.Get("fighter.numbered", name, who.Number.Value) : name;
        }

        public string Die(DieState die) =>
            string.IsNullOrEmpty(die.Enchant) ? die.Value.ToString() : _strings.Get("die.enchanted", die.Value, _markup.Clean(die.Enchant));

        private string Dice(List<DieState> dice) => Join(", ", dice.Select(Die));

        private string Preview(PreviewShown preview)
        {
            var parts = new List<string>();
            foreach (var o in preview.Outcomes)
            {
                var what = new List<string>();
                if (!string.IsNullOrEmpty(o.DeathWord)) what.Add(_markup.Clean(o.DeathWord));
                else if (o.Health.HasValue) what.Add(_strings.Get("preview.health", o.Health.Value));
                var effects = o.Texts.Select(_markup.Clean).ToList();
                foreach (var status in o.Statuses)
                {
                    string name = _markup.Clean(status.Key), stacks = _markup.Clean(status.Value);
                    // With none of it before, what is gained and what it comes to are the same thing.
                    if (!effects.Contains(stacks + " " + name)) what.Add(Join(" ", new[] { name, stacks }));
                }
                what.AddRange(effects);
                var text = Join(", ", what);
                if (text.Length > 0) parts.Add(_strings.Get("preview.one", Name(o.Who), text));
            }
            foreach (var use in preview.Uses) parts.Add(_strings.Get(use.Value == 1 ? "preview.use" : "preview.uses", _markup.Clean(use.Key), use.Value));
            parts.Add(_markup.Clean(preview.Note));
            var all = Join(". ", parts);
            return all.Length == 0 ? "" : _strings.Get("preview.line", all);
        }
    }

    /// <summary>One hit reaches the screen as two things: a number that pops up, then the health bar moving. This makes them one line and
    /// never loses a number that no bar follows. A status does the same: its count changes, then its name pops up.</summary>
    public sealed class HitMerger
    {
        private readonly System.Func<string, string> _clean;
        private readonly System.Action<SpeechEvent> _emit;
        private PopShown _number;
        private object _statusOf;
        private string _status;

        public HitMerger(System.Func<string, string> clean, System.Action<SpeechEvent> emit)
        {
            _clean = clean;
            _emit = emit;
        }

        public void Pop(PopShown pop)
        {
            Flush();
            var text = _clean(pop.Text);
            if (pop.Who != null && Equals(pop.Who.Id, _statusOf) && text == _status)
            {
                _statusOf = null;
                return;
            }
            if (pop.Who != null && IsNumber(text)) _number = pop;
            else _emit(pop);
        }

        public void Health(HealthShown health)
        {
            if (_number != null && Equals(_number.Who.Id, health.Who.Id) && health.Before != health.After) _number = null;
            Flush();
            if (health.Before != health.After) _emit(health);
        }

        public void Status(StatusShown status)
        {
            Flush();
            _statusOf = status.Who.Id;
            _status = _clean(status.Status);
            _emit(status);
        }

        /// <summary>Anything else happened, so no health bar is coming for the number held.</summary>
        public void Flush()
        {
            var number = _number;
            _number = null;
            if (number != null) _emit(number);
        }

        private static bool IsNumber(string text) => text.Length > 0 && text.All(char.IsDigit);
    }
}
