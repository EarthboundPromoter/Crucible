using System;
using System.Collections.Generic;

namespace AccessMod.Core
{
    /// <summary>Every word the mod adds to speech, by key. The game's own text never passes through here.
    /// An override file ("key = value" lines, # for comments) rewords or translates any entry.
    /// After Sleeptalker's Lex.</summary>
    public sealed class Strings
    {
        private static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            { "mod.greeting", "{0} {1}" },
            { "mod.greeting-broken", "{0} {1}. Parts of the mod did not load." },
            { "sign.plus", "plus" },
            { "sign.minus", "minus" },
            { "sign.times", "times" },
            { "sign.of", "{0} of {1}" },
            { "style.met", "active" },
            { "style.unmet", "not active" },
            { "position", "{0} of {1}" },
            { "details.none", "nothing more" },
            { "message.none", "no messages" },
            { "nothing.here", "nothing to do here" },
            { "back.none", "nothing to cancel" },
            { "busy", "not now" },

            { "control.on", "on" },
            { "control.off", "off" },
            { "control.locked", "locked" },
            { "control.unavailable", "unavailable" },
            { "control.selected", "selected" },
            { "control.completed", "completed" },
            { "control.unlabeled", "button without a name" },
            { "control.close", "close" },
            { "control.hide", "hide this window" },
            { "control.codex", "codex" },
            { "control.edit", "text field" },
            { "control.typing", "type, then Enter" },

            { "wizard.level", "level {0}" },
            { "wizard.next-unlock", "next unlock" },
            { "wizard.descent-next", "harder" },
            { "wizard.descent-previous", "easier" },

            { "item.uses", "{0} uses" },
            { "item.use", "1 use" },
            { "item.slots", "needs {0}" },
            { "item.slots-equal", "all dice equal" },
            { "item.slot-total", "a total of {0}" },
            { "item.slot-left", "{0} of {1} left" },
            { "slot.any", "any die" },
            { "slot.min", "{0} or more" },
            { "slot.max", "{0} or less" },
            { "slot.range", "{0} to {1}" },
            { "item.holds", "holds {0}" },
            { "item.upgrade", "upgrade {0}" },
            { "item.upgraded", "taken" },
            { "item.charges", "charge {0}" },
            { "item.shards", "costs {0} shards" },
            { "item.shard", "costs 1 shard" },
            { "item.level", "level {0}" },
            { "item.value", "value {0}" },

            { "region.dice", "Dice" },
            { "region.spells", "Spells" },
            { "region.enemies", "Enemies" },
            { "region.you", "You" },
            { "region.items", "Potions and rituals" },
            { "region.status", "Fight" },
            { "region.panel", "Your run" },
            { "region.map", "Map" },
            { "region.shop", "Shop" },
            { "region.inventory", "Inventory" },
            { "region.rituals", "Rituals" },
            { "region.details", "Details" },

            { "die", "die {0}" },
            { "icon.optiontooltip", "" },    // the small mark that says a setting has a tooltip
            { "icon.dicex", "die X" },
            { "control.profiles", "Profiles" },
            { "control.whats-new", "What's new" },
            { "die.enchanted", "{0} {1}" },
            { "die.picked", "holding {0}. Choose a spell." },
            { "die.held", "held" },
            { "die.dropped", "die put down" },
            { "die.locked", "locked" },
            { "die.fits", "takes this die" },
            { "die.wont-fit", "doesn't take this die" },
            { "die.returned", "{0} taken back" },
            { "die.none", "no die is held. Pick one first." },
            { "die.none-back", "no die is held, and none here can be taken back" },
            { "die.placed", "{0} in {1}" },
            { "die.placed-left", "{0} in {1}, {2}" },
            { "die.still-needs", "still needs {0}" },
            { "die.refused", "that die can't go there" },
            { "die.stuck", "that die can't be moved now" },
            { "die.no-spell", "no spell {0}" },

            { "fighter.you", "You" },
            { "fighter.numbered", "{0} {1}" },
            { "fighter.health", "{0} of {1} health" },
            { "fighter.arrived", "{0} appears, {1} of {2} health" },
            { "fighter.brief", "{0} {1} health" },
            { "fighter.acts", "{0} acts" },
            { "fighter.none", "no enemy is focused" },
            { "fighter.sticky", "marked as the default target" },
            { "fighter.sticky-off", "mark removed" },

            { "turn.start", "Turn {0}" },
            { "turn.dice", "Dice {0}" },
            { "turn.end", "end turn" },
            { "turn.not-now", "the turn can't be ended now" },
            { "dice.none", "no dice left" },
            { "dice.new", "New dice {0}" },
            { "intent.line", "{0}: {1}" },
            { "intent.changed", "{0} now: {1}" },
            { "health.takes", "{0} takes {1}, {2} left" },
            { "health.takes-you", "You take {1}, {2} left" },
            { "health.heals", "{0} heals {1}, {2} now" },
            { "health.heals-you", "You heal {1}, {2} now" },
            { "pop.over", "{0}: {1}" },
            { "pop.health", "{0} health" },
            { "pop.gold", "{0} gold" },
            { "status.now", "{0}: {1}" },
            { "status.gone", "{0}: {1} gone" },
            { "died.one", "{0} dies" },
            { "died.you", "You die" },
            { "fight.won", "Victory" },
            { "fight.lost", "Defeat" },
            { "fight.starts", "Fight: {0}" },
            { "intent.none", "no enemy shows what it will do" },
            { "preview.none", "nothing is previewed here" },
            { "preview.line", "Preview: {0}" },
            { "preview.one", "{0}: {1}" },
            { "preview.health", "{0} health" },
            { "preview.uses", "{0}: {1} uses left" },
            { "preview.use", "{0}: 1 use left" },
            { "target.choose", "Choose a target" },
            { "target.choose-many", "Choose {0} targets" },
            { "target.picked", "chosen" },
            { "target.left", "{0} more to choose" },
            { "target.no-cancel", "this can't be cancelled" },
            { "target.cancelled", "cancelled" },

            { "map.hidden", "hidden" },
            { "map.reachable", "can go here" },
            { "map.here", "you are here" },
            { "map.done", "done" },
            { "map.act", "Act {0}" },
            { "map.leads-to", "leads to {0}" },
            { "map.numbered", "{0} {1}" },
            { "map.out-of-reach", "out of reach" },
            { "map.in-fog", "in the fog" },
            { "map.count", "{0} {1}" },
            { "map.range", "{0} {1} to {2}" },
            { "map.then-fog", "then fog" },
            { "map.nothing-ahead", "nothing ahead" },
            { "map.row-ahead", "1 row ahead" },
            { "map.rows-ahead", "{0} rows ahead" },
            { "map.no-more", "no more that way" },
            { "map.points-reachable", "what you can reach" },
            { "map.points-all", "everything in view" },
            { "map.marked", "marked" },
            { "map.unmarked", "mark removed" },
            { "map.cannot-mark", "only a tile ahead of you can be marked" },
            { "map.toward", "on the way to {0}" },
            { "map.away", "not on the way to {0}" },

            { "book.name", "spell book" },
            { "book.slot", "slot {0}" },
            { "book.empty", "empty" },
            { "book.locked", "locked" },
            { "book.carrying", "carrying {0}. Choose a slot." },
            { "book.put-down", "{0} put down" },
            { "book.cannot-move", "that can't be moved now" },
            { "book.placed", "{0} moved" },
            { "book.refused", "it can't go there" },
            { "book.disenchant-on", "Disenchant is on. Enter on a spell turns it into shards." },
            { "book.disenchant-off", "Disenchant is off" },
            { "book.no-shards", "not enough shards" },
            { "book.upgraded", "Upgraded" },
            { "book.unlocked", "Slot unlocked" },
            { "book.only-shown", "this only shows the upgrade. Buy it in the spell book." },
            { "book.upgrades", "upgrades to the right" },
            { "book.no-upgrades", "can't be upgraded" },
            { "book.full", "fully upgraded" },
            { "book.now-in-fight", "nothing can be changed during a fight" },

            { "panel.dice-pouch", "dice pouch" },
            { "panel.gold", "gold" },
            { "panel.crystals", "crystals" },
            { "panel.shards", "shards" },

            { "spell.unplayable", "can't be played now" },
            { "inspect.none", "this has no card to open" },
            { "help.closed", "closed" },
            { "help.intro", "Keys" },
            { "help.key", "{0}: {1}" },
            { "dev.flagged", "Flagged." },
            { "dev.flag-failed", "Flagged, but the picture failed." },

            { "command.Up", "up" },
            { "command.Down", "down" },
            { "command.Left", "left" },
            { "command.Right", "right" },
            { "command.First", "first" },
            { "command.Last", "last" },
            { "command.NextGroup", "next group" },
            { "command.PreviousGroup", "previous group" },
            { "command.Activate", "press, pick up a die, place it, take one back from a spell, or confirm a target" },
            { "command.Back", "put a die down, cancel, or close" },
            { "command.Details", "what the terms on the focused thing mean. Again to close the list." },
            { "command.Where", "say again what is focused" },
            { "command.Inspect", "open the game's full card for the focused spell" },
            { "command.EndTurn", "end the turn" },
            { "command.Intents", "what every enemy will do" },
            { "command.Health", "your health and statuses" },
            { "command.Dice", "your dice" },
            { "command.Preview", "what the game shows would happen" },
            { "command.MarkTarget", "mark or unmark the focused enemy as the default target" },
            { "command.SpellBook", "open or close the spell book" },
            { "command.RouteSummary", "the fewest and most of each kind of tile on any way from here" },
            { "command.NextPoint", "next tile that isn't a plain battle or event" },
            { "command.PreviousPoint", "previous tile that isn't a plain battle or event" },
            { "command.PointsMode", "step through what you can reach, or everything in view" },
            { "command.MarkTile", "mark or unmark the focused tile" },
            { "command.OlderMessage", "older message" },
            { "command.NewerMessage", "newer message" },
            { "command.Help", "this list" },
            { "command.Flag", "flag this moment for the developer" },
            { "command.Spell", "place the held or focused die in spell {0}" },
        };

        private readonly Dictionary<string, string> _overrides = new Dictionary<string, string>();
        private readonly Action<string> _error;

        public Strings(Action<string> error) { _error = error; }

        public int LoadOverrides(IEnumerable<string> lines)
        {
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { _error("strings: line without a key: " + line); continue; }
                var key = line.Substring(0, eq).Trim();
                if (!Defaults.ContainsKey(key)) { _error("strings: unknown key " + key); continue; }
                _overrides[key] = line.Substring(eq + 1).Trim();
            }
            return _overrides.Count;
        }

        public bool Has(string key) => Defaults.ContainsKey(key);

        /// <summary>For a word that may not be there.</summary>
        public string TryGet(string key) => Defaults.ContainsKey(key) ? Get(key) : null;

        /// <summary>A missing key is logged and speaks as itself: audible, never silent.</summary>
        public string Get(string key, params object[] args)
        {
            if (!Defaults.TryGetValue(key, out var text))
            {
                _error("strings: missing key " + key);
                return key;
            }
            if (_overrides.TryGetValue(key, out var replaced))
            {
                try { return string.Format(replaced, args); }
                catch (FormatException) { _error("strings: bad placeholder in the override for " + key); }
            }
            return string.Format(text, args);
        }
    }
}
