using System;
using System.Collections.Generic;

namespace AccessMod.Core
{
    /// <summary>One way to trigger a command: "key:Q" or "key:Ctrl+Q". The last name is the trigger, the ones before it
    /// are modifiers.</summary>
    public sealed class Binding
    {
        public readonly string Trigger;
        public readonly HashSet<string> Modifiers;

        private Binding(string trigger, HashSet<string> modifiers)
        {
            Trigger = trigger;
            Modifiers = modifiers;
        }

        public static Binding Parse(string text)
        {
            const string device = "key:";
            if (!text.StartsWith(device, StringComparison.Ordinal))
                throw new FormatException("a binding starts with key:, not \"" + text + "\"");
            var names = text.Substring(device.Length).Split('+');
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = names[i].Trim();
                if (names[i].Length == 0) throw new FormatException("empty name in \"" + text + "\"");
            }
            var modifiers = new HashSet<string>();
            for (int i = 0; i < names.Length - 1; i++)
            {
                if (names[i] != "Ctrl" && names[i] != "Shift" && names[i] != "Alt")
                    throw new FormatException(names[i] + " is not a modifier");
                modifiers.Add(names[i]);
            }
            return new Binding(names[names.Length - 1], modifiers);
        }

        /// <summary>The held modifiers must match exactly, so Ctrl+Q never also fires Q.</summary>
        public bool Fires(bool triggerPressed, HashSet<string> heldModifiers) =>
            triggerPressed && Modifiers.SetEquals(heldModifiers);

        /// <summary>Shift alone counts only for a key that has a Shift binding. Any other key works as if it were up.</summary>
        public static bool IgnoresShift(string trigger, HashSet<string> held, IEnumerable<Binding> all)
        {
            if (held.Count != 1 || !held.Contains("Shift")) return false;
            foreach (var binding in all)
                if (binding.Modifiers.Contains("Shift")
                    && string.Equals(binding.Trigger, trigger, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        public override string ToString()
        {
            var parts = new List<string>();
            foreach (var name in new[] { "Ctrl", "Shift", "Alt" }) if (Modifiers.Contains(name)) parts.Add(name);
            parts.Add(System.Text.RegularExpressions.Regex.Replace(Trigger, "(?<=[a-z])(?=[A-Z0-9])", " "));
            return string.Join(" ", parts);
        }
    }
}
