using System;
using System.Collections.Generic;
using AccessMod.Core;
using BepInEx.Configuration;

namespace AccessMod
{
    internal static class Settings
    {
        private static readonly Dictionary<Category, ConfigEntry<bool>> Spoken = new Dictionary<Category, ConfigEntry<bool>>();
        private static ConfigFile _config;
        private static ConfigEntry<bool> _intentsAtTurnStart, _previewOnFocus, _countdownMax, _blockLeft;

        public static bool IntentsAtTurnStart => _intentsAtTurnStart.Value;
        public static bool PreviewOnFocus => _previewOnFocus.Value;
        public static bool CountdownMax => _countdownMax.Value;
        public static bool BlockLeft => _blockLeft.Value;

        public static void Bind(ConfigFile config)
        {
            _config = config;
            Add(Category.Focus, "The item you land on, and changes you make to it.");
            Add(Category.Detail, "The longer text that follows an item, such as what a spell does.");
            Add(Category.Turn, "The start of your turn with its dice, and the end of a fight.");
            Add(Category.Intent, "What enemies are about to do.");
            Add(Category.Result, "Damage, healing, deaths, items going off, and other text that pops up in a fight.");
            Add(Category.Status, "Statuses gained, changed and lost.");
            Add(Category.Preview, "What the game draws to show what would happen.");
            Add(Category.Warning, "The game's own refusals.");
            Add(Category.Announcement, "Text the game shows by itself.");
            Add(Category.Dialogue, "Speech bubbles.");
            _intentsAtTurnStart = config.Bind("Combat", "IntentsAtTurnStart", true,
                "Say one line for each enemy when your turn starts. When false, only changes during the turn are said. The intents key always tells them all.");
            _previewOnFocus = config.Bind("Combat", "PreviewOnFocus", true,
                "While a die is held, say the preview the game draws for the spell you land on. When false, only the preview key says it.");
            _countdownMax = config.Bind("Combat", "AlwaysSayCountdownMax", false,
                "Say what a countdown starts from also after it has gone down: Countdown 3, 8 max. When false, only Countdown 3.");
            _blockLeft = config.Bind("Combat", "SayBlockLeft", false,
                "After each blocked hit, say how much Block is left: You block 5, 5 left. The Block key says it at any time.");
        }

        private static void Add(Category category, string description) =>
            Spoken[category] = _config.Bind("Speech", category.ToString(), true, description);

        /// <summary>Replies to the mod's own keys have no switch.</summary>
        public static bool Speaks(Category category) => !Spoken.TryGetValue(category, out var entry) || entry.Value;

        /// <summary>Bindings that shipped once and now clash with others. A config file that still holds one gets the new one.</summary>
        private static readonly Dictionary<string, string> Retired = new Dictionary<string, string>
        {
            { "First", "key:Home, key:Ctrl+UpArrow" },
            { "Last", "key:End, key:Ctrl+DownArrow" },
        };

        /// <summary>A command's bindings, separated by commas in the config file.</summary>
        public static List<Binding> Bindings(string command, string defaults)
        {
            var entry = _config.Bind("Controls", command, defaults,
                "Separate alternatives with commas. Examples: key:Tab, key:Shift+Tab, key:Ctrl+LeftArrow. Number keys are Digit1 to Digit9.");
            if (Retired.TryGetValue(command, out var old) && entry.Value == old) entry.Value = defaults;
            try { return Parse(entry.Value); }
            catch (FormatException e)
            {
                Plugin.Log.LogError("[controls] " + command + ": " + e.Message + ". Using " + defaults);
                return Parse(defaults);
            }
        }

        private static List<Binding> Parse(string text)
        {
            var list = new List<Binding>();
            foreach (var one in text.Split(','))
                if (one.Trim().Length > 0) list.Add(Binding.Parse(one.Trim()));
            return list;
        }
    }
}
