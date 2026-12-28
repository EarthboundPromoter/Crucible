using System;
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
                    if (health.After != health.Before) Add(messages, Category.Result, Health(health.Who, health.After - health.Before), false);
                    return true;
                case BlockShown block:
                {
                    var text = _strings.Get(block.Who.IsYou ? "block.blocks-you" : "block.blocks", Name(block.Who), block.Blocked);
                    if (block.Left > 0) text = _strings.Get("block.left", text, block.Left);
                    Add(messages, Category.Result, Join(". ", new[] { text, block.Broken ? _strings.Get("block.broken") : "" }), false);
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
                    Add(messages, Category.Status, _strings.Get("status.now", Name(status.Who), Change(status)), false);
                    return true;
                case LineShown line:
                    Add(messages, Category.Result, _markup.Clean(line.Text), false);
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

        private string Health(Fighter who, int change) => _strings.Get((change < 0 ? "health.takes" : "health.heals") + (who.IsYou ? "-you" : ""), Name(who), Math.Abs(change));

        /// <summary>"plus 4 Weak", "Weak gone", or only the name of one that has no number.</summary>
        private string Change(StatusShown status)
        {
            var name = _markup.Clean(status.Status);
            if (status.Gone) return _strings.Get("status.gone", name);
            return status.Change.HasValue && status.Change != 0 ? _strings.Get(status.Change > 0 ? "status.plus" : "status.minus", Math.Abs(status.Change.Value), name) : name;
        }

        private string Preview(PreviewShown preview)
        {
            var parts = new List<string>();
            foreach (var o in preview.Outcomes)
            {
                bool dies = !string.IsNullOrEmpty(o.DeathWord);
                int change = o.Health.HasValue ? o.Health.Value - o.Before : 0;
                var what = new List<string>();
                if (dies) what.Add(_markup.Clean(o.DeathWord));
                foreach (var status in o.Statuses)
                {
                    var text = Change(status);
                    // Where there was none before, what is gained is also what it comes to.
                    bool sum = !status.Gone && status.Change.HasValue && status.Now != status.Change;
                    what.Add(sum ? _strings.Get("status.to", text, status.Now) : text);
                }
                foreach (var effect in o.Effects)
                {
                    var text = _markup.Clean(effect.Text);
                    int space = text.IndexOf(' ');
                    bool counted = int.TryParse(space < 0 ? text : text.Substring(0, space), out int amount);
                    var name = counted && space > 0 ? text.Substring(space + 1) : text;
                    bool said = effect.Kind == EffectKind.Damage ? dies || counted && amount == -change
                        : effect.Kind == EffectKind.Heal ? counted && amount == change
                        : o.Statuses.Exists(s => _markup.Clean(s.Status) == name && (!counted || s.Change == amount));
                    if (!said) what.Add(counted && effect.Kind != EffectKind.Damage ? _strings.Get("status.plus", amount, name) : text);
                }
                if (!dies && change != 0) parts.Add(Join(", ", what.Prepend(_strings.Get("preview.after", Health(o.Who, change), o.Health))));
                else if (what.Count > 0) parts.Add(_strings.Get("status.now", Name(o.Who), Join(", ", what)));
            }
            foreach (var c in preview.Charges)
            {
                int by = Math.Abs(c.Change ?? 0);
                var text = _strings.Get(c.Change < 0 ? "status.minus" : "status.plus", by, _strings.Get(by == 1 ? "preview.charge" : "preview.charges", "").Trim());
                parts.Add(_strings.Get("status.now", _markup.Clean(c.Status), _strings.Get("status.to", text, c.Now)));
            }
            parts.Add(_markup.Clean(preview.Note));
            var all = Join(". ", parts);
            return all.Length == 0 ? "" : _strings.Get("preview.line", all);
        }
    }

    /// <summary>One hit reaches the screen as two things: a number that pops up, then the health bar moving. This makes them one line and
    /// never loses a number that no bar follows. A status does the same: its count changes, then its name pops up. A blocked hit says what was
    /// blocked, and then the Block goes down.</summary>
    public sealed class HitMerger
    {
        private readonly Func<string, string> _clean;
        private readonly Action<SpeechEvent> _emit;
        private PopShown _number;
        private BlockShown _block;
        private object _statusOf;
        private string _status;

        public HitMerger(Func<string, string> clean, Action<SpeechEvent> emit)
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

        public void Block(BlockShown block)
        {
            Flush();
            _block = block;
        }

        /// <summary>True when this is what a hit did to the Block, which is said with the hit.</summary>
        /// <param name="sayLeft">Say what is left of it too.</param>
        public bool Took(StatusShown status, bool sayLeft)
        {
            if (!status.IsBlock || _block == null || !Equals(_block.Who.Id, status.Who.Id)) return false;
            _block.Broken = status.Gone;
            if (sayLeft) _block.Left = status.Now;
            Flush();
            return true;
        }

        public void Status(StatusShown status)
        {
            Flush();
            _statusOf = status.Who.Id;
            _status = _clean(status.Status);
            _emit(status);
        }

        /// <summary>Anything else happened, so nothing more is coming for what is held.</summary>
        public void Flush()
        {
            var block = _block;
            _block = null;
            if (block != null) _emit(block);
            var number = _number;
            _number = null;
            if (number != null) _emit(number);
        }

        private static bool IsNumber(string text) => text.Length > 0 && text.All(char.IsDigit);
    }
}
