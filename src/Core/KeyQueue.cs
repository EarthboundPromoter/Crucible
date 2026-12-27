using System.Collections.Generic;

namespace AccessMod.Core
{
    public struct KeyPress<TKey>
    {
        public TKey Key;
        public HashSet<string> Held;    // the modifiers down at the moment of the press
    }

    /// <summary>Key presses in the order they came, each with the modifiers of its own moment. A slow frame can hold a whole Shift+Tab or two
    /// presses of one key, and a look at what is down when the frame starts would miss them.</summary>
    public sealed class KeyQueue<TKey>
    {
        private readonly HashSet<TKey> _down = new HashSet<TKey>();
        private readonly Queue<KeyPress<TKey>> _presses = new Queue<KeyPress<TKey>>();
        private readonly Dictionary<TKey, string> _modifiers;

        public KeyQueue(Dictionary<TKey, string> modifiers) { _modifiers = modifiers; }

        public int Count => _presses.Count;
        public KeyPress<TKey> Next => _presses.Peek();
        public KeyPress<TKey> Take() => _presses.Dequeue();
        public void Clear() => _presses.Clear();

        /// <summary>One report from the keyboard: the keys it speaks of, and whether each is down. Gives those that went down.</summary>
        public List<TKey> Report(IEnumerable<KeyValuePair<TKey, bool>> keys)
        {
            var pressed = new List<TKey>();
            var all = new List<TKey>();
            foreach (var key in keys)
            {
                if (!key.Value) _down.Remove(key.Key);
                else if (_down.Add(key.Key))
                {
                    all.Add(key.Key);
                    if (!_modifiers.ContainsKey(key.Key)) pressed.Add(key.Key);
                }
            }
            var held = new HashSet<string>();
            foreach (var modifier in _modifiers)
                if (_down.Contains(modifier.Key)) held.Add(modifier.Value);
            foreach (var key in pressed) _presses.Enqueue(new KeyPress<TKey> { Key = key, Held = new HashSet<string>(held) });
            return all;
        }

        /// <summary>A key let go without a report, as when the window loses the keyboard, must not count as down for ever.</summary>
        public void Forget(System.Predicate<TKey> isUp) => _down.RemoveWhere(isUp);
    }
}
