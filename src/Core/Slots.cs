using System.Collections.Generic;
using System.Linq;

namespace AccessMod.Core
{
    public enum Parity { Any, Even, Odd }

    /// <summary>One place for a die in a spell, as it stands.</summary>
    public sealed class Slot
    {
        public bool IsCountdown;
        public int Left, Full;                  // of a countdown
        public int Min = -1, Max = -1;          // -1: no limit
        public Parity Parity;
        public string Holds;                    // the die in it, or null
        public int Value;                       // what that die shows
    }

    /// <summary>What a spell needs, with what it has already: "Countdown 8, max", "needs pair, any", "has 4, needs 4 exact".</summary>
    public sealed class SlotWording
    {
        private readonly Strings _strings;
        private readonly string _even, _odd;

        /// <param name="even">The game's own words for even and odd.</param>
        public SlotWording(Strings strings, string even, string odd)
        {
            _strings = strings;
            _even = even;
            _odd = odd;
        }

        private string S(string key, params object[] args) => _strings.Get(key, args);

        /// <param name="equal">All the dice must show the same.</param>
        /// <param name="total">What they must add up to, or 0.</param>
        /// <param name="alwaysMax">Say what a countdown starts from, also once it has gone down.</param>
        /// <returns>Null when nothing is left to fill.</returns>
        public string Tell(IEnumerable<Slot> slots, bool equal, int total, bool alwaysMax)
        {
            var all = slots.ToList();
            var facts = all.Where(s => s.IsCountdown && s.Left > 0).Select(s => Countdown(s, alwaysMax)).ToList();
            var dice = all.Where(s => !s.IsCountdown).ToList();
            var held = dice.Where(s => s.Holds != null).ToList();
            var open = dice.Where(s => s.Holds == null).ToList();
            if (held.Count > 0) facts.Add(S("slots.has", string.Join(", ", held.Select(s => s.Holds))));
            if (open.Count > 0) facts.Add(Needs(open, held, equal, total));
            return facts.Count == 0 ? null : string.Join(", ", facts);
        }

        private string Countdown(Slot slot, bool alwaysMax) =>
            slot.Left == slot.Full ? S("slots.full", slot.Left) : alwaysMax ? S("slots.left-of", slot.Left, slot.Full) : S("slots.left", slot.Left);

        private string Needs(List<Slot> open, List<Slot> held, bool equal, int total)
        {
            if (total > 0) return held.Count > 0 ? S("slots.total-of", total) : open.Count == 1 ? S("slots.exact", total) : S("slots.total", open.Count, total);
            if (equal && held.Count > 0) return S("slots.exact", held[0].Value);
            if (equal && open.Count > 1) return S(open.Count == 2 ? "slots.pair" : "slots.equal", Limit(open[0]), open.Count);
            if (open.Count == 1) return open[0].Min != -1 && open[0].Min == open[0].Max ? S("slots.exact", open[0].Min) : IsAny(open[0]) ? S("slots.any-die") : S("slots.needs", Limit(open[0]));
            var limits = open.Select(Limit).ToList();
            return limits.Distinct().Count() == 1
                ? S(IsAny(open[0]) ? "slots.some-any" : "slots.some-alike", open.Count, limits[0])
                : S("slots.some", open.Count, string.Join(", ", limits.Select(l => S("slots.one", l))));
        }

        private static bool IsAny(Slot slot) => slot.Parity == Parity.Any && slot.Min == -1 && slot.Max == -1;

        private string Limit(Slot slot)
        {
            if (slot.Parity == Parity.Even) return _even;
            if (slot.Parity == Parity.Odd) return _odd;
            if (IsAny(slot)) return S("slot.any");
            if (slot.Min == slot.Max) return S("slot.exact", slot.Min);
            if (slot.Max == -1) return S("slot.min", slot.Min);
            return slot.Min == -1 ? S("slot.max", slot.Max) : S("sign.range", slot.Min, slot.Max);
        }
    }
}
