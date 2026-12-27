using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using AccessMod.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace AccessMod
{
    /// <summary>Everything the mod can do on request. Keys are bindings to commands, and each command says when it applies.</summary>
    internal static class Commands
    {
        internal sealed class Command
        {
            public string Id;
            public List<Binding> Bindings;
            public Func<bool> Applies;      // null: always
            public Action Run;
            public string HelpKey;
            public object[] HelpArgs = new object[0];
            public bool Walks;              // only moves our focus, so the next press can follow in the same frame
        }

        /// <summary>A command is about to run. The dev bridge records them.</summary>
        public static event Action<string> Ran;

        /// <summary>The frame in which the player last used a command. What happens at once after it answers a key press.</summary>
        public static int LastFrame { get; private set; } = -100;

        public static bool JustUsed => Time.frameCount - LastFrame <= 2;

        private static readonly List<Command> All = new List<Command>();
        private static readonly KeyQueue<Key> Presses = new KeyQueue<Key>(new Dictionary<Key, string>
        {
            [Key.LeftCtrl] = "Ctrl", [Key.RightCtrl] = "Ctrl", [Key.LeftShift] = "Shift", [Key.RightShift] = "Shift",
            [Key.LeftAlt] = "Alt", [Key.RightAlt] = "Alt",
        });
        private static readonly HashSet<string> None = new HashSet<string>();
        private static readonly HashSet<string> Stuck = new HashSet<string>();
        private static readonly HashSet<string> Doubted = new HashSet<string>();

        public static Command Register(string id, string defaultBindings, Action run, Func<bool> applies = null)
        {
            var bindings = Settings.Bindings(id, defaultBindings);
            bindings.RemoveAll(binding =>
            {
                if (TryKey(binding.Trigger, out _)) return false;
                Plugin.Log.LogError("[controls] " + id + ": no key is called " + binding.Trigger + ". That binding is ignored.");
                return true;
            });
            var command = new Command { Id = id, Bindings = bindings, Run = run, Applies = applies, HelpKey = "command." + id };
            All.Add(command);
            return command;
        }

        /// <summary>By name only. Enum.TryParse also takes numbers, and reads "2" as Enter.</summary>
        public static bool TryKey(string name, out Key key) =>
            Enum.TryParse(name, true, out key) && key != Key.None && !char.IsDigit(name[0]);

        public static IEnumerable<Command> Live() => All.Where(c => c.Bindings.Count > 0 && (c.Applies == null || c.Applies()));

        /// <summary>Runs a command by name, for the dev bridge.</summary>
        public static bool Run(string id)
        {
            var command = All.Find(c => c.Id == id);
            if (command == null) return false;
            Do(command);
            return true;
        }

        private static void Do(Command command)
        {
            LastFrame = Time.frameCount;
            Ran?.Invoke(command.Id);
            command.Run();
        }

        /// <summary>A text field has the keyboard, so every key belongs to it.</summary>
        public static bool Typing
        {
            get
            {
                var selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
                if (selected == null) return false;
                var field = selected.GetComponent<TMP_InputField>();
                if (field != null) return field.isFocused;
                var old = selected.GetComponent<UnityEngine.UI.InputField>();
                return old != null && old.isFocused;
            }
        }

        /// <summary>A key went down, whatever it means. The dev bridge records them.</summary>
        public static event Action<Key> Pressed;

        /// <summary>Hears every report of the keyboard, however many fall into one frame. What goes to a text field is not for us, and it still
        /// has the keyboard when the key that ends the typing comes in.</summary>
        public static void Listen() => InputSystem.onEvent += (report, device) =>
        {
            if (!(device is Keyboard keys) || !report.IsA<StateEvent>() && !report.IsA<DeltaStateEvent>()) return;
            try
            {
                var told = new List<KeyValuePair<Key, bool>>();
                foreach (var key in keys.allKeys)
                    if (key != null && key.ReadValueFromEvent(report, out float value)) told.Add(new KeyValuePair<Key, bool>(key.keyCode, value > 0.5f));
                bool typing = Typing;
                foreach (var key in Presses.Report(told))
                    if (!typing) Pressed?.Invoke(key);
                if (typing || !Application.isFocused) Presses.Clear();
            }
            catch (Exception e) { Plugin.Log.LogError("[controls] " + e); }
        };

        /// <summary>Answers what came in. The reports arrive at the start of the frame, and the commands run in it.</summary>
        public static void Read()
        {
            if (Presses.Count == 0) return;
            var keys = Keyboard.current;
            if (keys == null)
            {
                Presses.Clear();
                return;
            }
            Presses.Forget(key => !keys[key].isPressed);
            // Steps follow each other at once. Anything else may change the screen, so what was pressed after it waits for the next frame.
            while (Presses.Count > 0)
            {
                if (InDoubt(Presses.Next.Held, keys)) return;
                if (!Answer(Presses.Take())) return;
            }
        }

        /// <summary>True when the next press may follow in this frame.</summary>
        private static bool Answer(KeyPress<Key> press)
        {
            press.Held.ExceptWith(Stuck);
            foreach (var command in All.ToList())
            {
                var hit = command.Bindings.Find(binding =>
                {
                    if (!TryKey(binding.Trigger, out var key) || key != press.Key) return false;
                    bool plain = Binding.IgnoresShift(binding.Trigger, press.Held, All.SelectMany(c => c.Bindings));
                    return binding.Fires(true, plain ? None : press.Held);
                });
                if (hit == null || command.Applies != null && !command.Applies()) continue;
                // One command failing leaves the others, and the frame, alone.
                try { Do(command); }
                catch (Exception e) { Plugin.Log.LogError("[command " + command.Id + "] " + e); }
                return command.Walks;
            }
            return true;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        private const int Shift = 0x10, Ctrl = 0x11, Alt = 0x12;

        private static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

        /// <summary>Unity can miss a release and go on reporting a modifier as held, which turns Tab into Shift+Tab and stops plain keys. When
        /// Windows says it is up, the press waits one frame: an ordinary release has reached Unity by then, and one still missing never will.</summary>
        private static bool InDoubt(HashSet<string> held, Keyboard keys)
        {
            bool wait = false;
            void Check(string name, int virtualKey, bool pressed)
            {
                if (!pressed || IsDown(virtualKey))
                {
                    Stuck.Remove(name);
                    Doubted.Remove(name);
                }
                else if (held.Contains(name) && !Stuck.Contains(name))
                {
                    if (Doubted.Add(name)) wait = true;
                    else
                    {
                        Stuck.Add(name);
                        Doubted.Remove(name);
                        Plugin.Log.LogInfo("[controls] " + name + " is up, but Unity reports it held");
                    }
                }
            }
            Check("Ctrl", Ctrl, keys.ctrlKey.isPressed);
            Check("Shift", Shift, keys.shiftKey.isPressed);
            Check("Alt", Alt, keys.altKey.isPressed);
            return wait;
        }
    }
}
