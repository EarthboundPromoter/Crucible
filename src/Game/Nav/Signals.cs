using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Wiz;
using Wiz.Combat;

namespace AccessMod
{
    /// <summary>Everything that tells the mod to look at the screen again. Between two of these, and with no key pressed, nothing is looked at.
    /// Polling needs a reason written beside it: simpler code, no other reasonable way, or steps saved at no cost.</summary>
    internal static class Signals
    {
        /// <summary>A popup's texts are often set in its first Update, which nothing announces, so each signal is worth this many frames.</summary>
        private const int Frames = 3;

        private static int _left = Frames;
        private static bool _texts;
        private static readonly Dictionary<string, int> Heard = new Dictionary<string, int>();

        /// <summary>The controls may be others than before.</summary>
        public static void Changed(string by)
        {
            _left = Frames;
            Heard.TryGetValue(by, out int times);
            Heard[by] = times + 1;
        }

        public static bool TakeLook()
        {
            if (_left == 0) return false;
            _left--;
            return true;
        }

        /// <summary>Some text on the screen changed. The controls are the same, so only the focused one is read again.</summary>
        public static bool TakeTexts()
        {
            bool texts = _texts;
            _texts = false;
            return texts;
        }

        /// <summary>For the log: what asked for looks since last time, and how often.</summary>
        public static string TakeCounts()
        {
            var line = string.Join(", ", Heard.OrderByDescending(h => h.Value).Select(h => h.Key + " " + h.Value));
            Heard.Clear();
            return line.Length == 0 ? "none" : line;
        }

        public static void Start()
        {
            SceneManager.sceneLoaded += (scene, mode) => Changed("scene");
            SceneManager.sceneUnloaded += scene => Changed("scene");
            GameSession.CombatChanged += () => Changed("fight");
        }

        // ---- the game's own ----

        /// <summary>The game raises this itself after popups, tabs, rewards, shops, moves on the map and scene changes, for its own controls.</summary>
        [HarmonyPatch(typeof(InputController), "Awake")]
        private static class Controls
        {
            private static void Postfix(InputController __instance) => Hook.Run("signals", () =>
            {
                __instance.ChangedControlsEvent += () => Changed("controls");
                __instance.SelectionChanged += (from, to) => Host.SelectionChanged();
            });
        }

        /// <summary>Called each time a fight has finished playing something out.</summary>
        [HarmonyPatch(typeof(CombatHandler), nameof(CombatHandler.Refresh))]
        private static class Fight
        {
            private static void Postfix(CombatHandler __instance)
            {
                if (!__instance.isCopy) Changed("fight");
            }
        }

        /// <summary>Choosing a target begins and ends with the arrow.</summary>
        [HarmonyPatch(typeof(TargetArrowController), "ToggleArrow")]
        private static class TargetArrow
        {
            private static void Postfix() => Changed("target");
        }

        // ---- Unity's own, for what the game doesn't announce ----

        [HarmonyPatch(typeof(Selectable), "OnEnable")]
        private static class ControlOn { private static void Postfix() => Changed("control on"); }

        [HarmonyPatch(typeof(Selectable), "OnDisable")]
        private static class ControlOff { private static void Postfix() => Changed("control off"); }

        /// <summary>A control became usable or unusable, itself or with the group it is in.</summary>
        [HarmonyPatch(typeof(Selectable), nameof(Selectable.interactable), MethodType.Setter)]
        private static class ControlSet { private static void Postfix() => Changed("control set"); }

        [HarmonyPatch(typeof(Selectable), "OnCanvasGroupChanged")]
        private static class GroupSet { private static void Postfix() => Changed("group set"); }

        [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.text), MethodType.Setter)]
        private static class TextSet { private static void Postfix() => _texts = true; }

        /// <summary>A text field that is left stays selected, and would open again on the next Enter.</summary>
        [HarmonyPatch(typeof(TMP_InputField), nameof(TMP_InputField.DeactivateInputField))]
        private static class FieldLeft { private static void Postfix() => Host.SelectionChanged(); }
    }
}
