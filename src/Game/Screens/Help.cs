using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using Wiz;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>A list of the keys that work where the player was when it was opened. It covers nothing of the game's.</summary>
    internal sealed class HelpScreen : Screen
    {
        public static bool IsOpen { get; private set; }
        public static readonly HelpScreen Instance = new HelpScreen();
        private static List<string> _lines = new List<string>();

        public static void Register() => Commands.Register("Help", "key:F1, key:Shift+H", Toggle);

        private static void Toggle()
        {
            if (!IsOpen)
                _lines = Commands.Live().Select(c => Plugin.Strings.Get("help.key",
                    string.Join(", ", c.Bindings.Select(b => b.ToString())), Plugin.Strings.Get(c.HelpKey, c.HelpArgs))).ToList();
            IsOpen = !IsOpen;
            if (!IsOpen) Speech.Notice("help.closed");
        }

        public override object Key => this;
        public override string Name => "Help";
        public override bool IsOverlay => true;
        public override IEnumerable<string> Heading() { yield return Plugin.Strings.Get("help.intro"); }

        public override void Build(GraphBuilder b)
        {
            for (int i = 0; i < _lines.Count; i++)
            {
                var line = _lines[i];
                b.AddItem(ControlId.Structural("help " + i), new Item(line));
            }
        }

        public override bool Back()
        {
            IsOpen = false;
            Signals.Changed("help");
            Speech.Notice("help.closed");
            return true;
        }

        private static int _escaped = -1;

        /// <summary>Escape is for a list of ours, or has just closed one. Whatever else of the game's hears the key this frame must leave it.</summary>
        public static bool TakesEscape => IsOpen || DetailsList.Open != null || SpellMenu.IsOpen || _escaped == Time.frameCount;

        /// <summary>The spell book closes on Escape by its own hearing, besides the two below.</summary>
        [HarmonyPatch(typeof(SpellBookControls), nameof(SpellBookControls.Update))]
        private static class BookEscape
        {
            private static bool Prefix() => !(TakesEscape && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);
        }

        /// <summary>Escape closes this list, the details or the menu of a spell. The game cannot see them, and would open its pause menu behind it. It has two ways of
        /// hearing the key and may use both in one frame.</summary>
        [HarmonyPatch(typeof(InputController))]
        private static class GameEscape
        {
            [HarmonyPrefix, HarmonyPatch(nameof(InputController.TogglePauseMenu))]
            private static bool Pause() => Allowed();

            [HarmonyPrefix, HarmonyPatch("TryGoBack")]
            private static bool Cancel() => Allowed();

            private static bool Allowed()
            {
                if (IsOpen || DetailsList.Open != null || SpellMenu.IsOpen)
                {
                    if (IsOpen) Instance.Back();
                    else if (DetailsList.Open != null) DetailsList.Close();
                    else SpellMenu.Close();
                    _escaped = Time.frameCount;
                }
                return _escaped != Time.frameCount;
            }
        }
    }
}
