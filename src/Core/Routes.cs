using System;
using System.Collections.Generic;
using System.Linq;

namespace AccessMod.Core
{
    /// <summary>One stop on a map whose rows are walked in order.</summary>
    public sealed class Spot
    {
        public object Id;
        public string Kind;             // null: not worth counting
        public int Row;
        public bool Seen;
        public List<Spot> Next = new List<Spot>();
    }

    public enum Reach { Yes, No, Unknown }

    public struct KindRange
    {
        public string Kind;
        public int Min, Max;
    }

    /// <summary>What can be told about the ways ahead from what the map shows. Some spots are drawn far inside the fog, but the lines to them
    /// aren't, so nothing here looks past the first row that is not wholly in view.</summary>
    public sealed class Routes
    {
        private readonly Dictionary<int, bool> _inView;
        private readonly int _last;

        public Routes(IEnumerable<Spot> all)
        {
            _inView = all.GroupBy(s => s.Row).ToDictionary(g => g.Key, g => g.All(s => s.Seen));
            _last = _inView.Count == 0 ? 0 : _inView.Keys.Max();
        }

        /// <summary>The last row of the unbroken view upwards from this one.</summary>
        public int Edge(int row)
        {
            while (row < _last && (!_inView.TryGetValue(row + 1, out bool seen) || seen)) row++;
            return row;
        }

        public bool FogAhead(Spot from) => Edge(from.Row) < _last;

        public Reach Between(Spot from, Spot to)
        {
            if (from == to) return Reach.Yes;
            if (to.Row <= from.Row) return Reach.No;
            if (to.Row > Edge(from.Row)) return Reach.Unknown;
            var open = new Stack<Spot>();
            var met = new HashSet<Spot> { from };
            open.Push(from);
            while (open.Count > 0)
                foreach (var next in open.Pop().Next)
                {
                    if (next == to) return Reach.Yes;
                    if (next.Row < to.Row && met.Add(next)) open.Push(next);
                }
            return Reach.No;
        }

        /// <summary>For each kind, the fewest and the most that one way can hold, as far as the view goes. The spot itself counts if asked.</summary>
        public List<KindRange> Count(Spot from, bool withItself)
        {
            int edge = Edge(from.Row);
            var kinds = new HashSet<string>();
            var known = new Dictionary<Spot, Dictionary<string, KindRange>>();

            Dictionary<string, KindRange> After(Spot spot)
            {
                if (known.TryGetValue(spot, out var done)) return done;
                var result = new Dictionary<string, KindRange>();
                var ways = spot.Row >= edge ? new List<Dictionary<string, KindRange>>() : spot.Next.Select(n => With(n, After(n))).ToList();
                foreach (var kind in ways.SelectMany(w => w.Keys).Distinct())
                {
                    var ranges = ways.Select(w => w.TryGetValue(kind, out var r) ? r : default(KindRange)).ToList();
                    result[kind] = new KindRange { Kind = kind, Min = ranges.Min(r => r.Min), Max = ranges.Max(r => r.Max) };
                }
                return known[spot] = result;
            }

            Dictionary<string, KindRange> With(Spot spot, Dictionary<string, KindRange> after)
            {
                if (spot.Kind == null) return after;
                var sum = new Dictionary<string, KindRange>(after);
                sum.TryGetValue(spot.Kind, out var range);
                sum[spot.Kind] = new KindRange { Kind = spot.Kind, Min = range.Min + 1, Max = range.Max + 1 };
                return sum;
            }

            var total = After(from);
            return (withItself ? With(from, total) : total).Values.ToList();
        }
    }
}
