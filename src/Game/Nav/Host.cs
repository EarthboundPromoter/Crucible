using System;
using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>Holds the player's place. After a key press or a signal it asks which screen is up, rebuilds that screen's controls, and says the
    /// focused one when it is another than was last said. The game's own selection is never used.</summary>
    internal static class Host
    {
        private sealed class Place
        {
            public KeyGraph Graph;
            public Screen Screen;
        }

        private static readonly Dictionary<object, Place> Places = new Dictionary<object, Place>();
        private static Place _current;
        private static int _shownFor;               // frames this screen has been up with something in it
        private static bool _saidHeading;
        private static ControlId _said;
        private static List<GraphNode> _saidParents = new List<GraphNode>();
        private static readonly Dictionary<int, string> LiveTexts = new Dictionary<int, string>();
        private static bool _emptyLogged;
        private static string _lastBuildError, _lastReadError;

        /// <summary>A popup's texts are often set in its first Update, so the first look is taken a frame later.</summary>
        private const int Settle = 2;

        private static bool _unselect = true;

        public static Screen Screen => _current?.Screen;
        public static GraphNode Node => _current?.Graph.CurrentNode;
        public static GraphRender Render => _current?.Graph.Current;

        /// <summary>The player has a focus of ours, so the keys that drive it are ours too.</summary>
        public static bool Active => _current != null && _current.Graph.Current != null;

        public static void Register()
        {
            Commands.Register("Up", "key:UpArrow", () => Move(GraphDir.Up), HasGraph).Walks = true;
            Commands.Register("Down", "key:DownArrow", () => Move(GraphDir.Down), HasGraph).Walks = true;
            Commands.Register("Left", "key:LeftArrow", () => Sideways(-1), HasGraph).Walks = true;
            Commands.Register("Right", "key:RightArrow", () => Sideways(1), HasGraph).Walks = true;
            Commands.Register("First", "key:Home", () => Edge(false), HasGraph).Walks = true;
            Commands.Register("Last", "key:End", () => Edge(true), HasGraph).Walks = true;
            Commands.Register("PreviousLine", "key:Ctrl+UpArrow", () => Line(-1), HasGraph);
            Commands.Register("NextLine", "key:Ctrl+DownArrow", () => Line(1), HasGraph);
            Commands.Register("NextGroup", "key:Tab", () => Group(1), HasGraph).Walks = true;
            Commands.Register("PreviousGroup", "key:Shift+Tab", () => Group(-1), HasGraph).Walks = true;
            Commands.Register("Activate", "key:Enter, key:NumpadEnter", Activate, HasGraph);
            Commands.Register("Back", "key:Backspace", Back);
            Commands.Register("Details", "key:K", Details, HasGraph);
            Commands.Register("Where", "key:L", Where);
        }

        private static bool HasGraph() => Active;

        // ---- keys ----

        private static void Move(GraphDir dir)
        {
            Unselect();
            if (!_current.Graph.Move(dir).Moved) SayAgain(false);
        }

        private static void Sideways(int sign)
        {
            Unselect();
            if (_current.Graph.TryAdjust(sign, false)) return;
            Move(sign < 0 ? GraphDir.Left : GraphDir.Right);
        }

        /// <summary>Along the row when there is one, or else the column.</summary>
        private static void Edge(bool last)
        {
            Unselect();
            var node = Node;
            bool row = node != null && (node.Transitions.ContainsKey(GraphDir.Left) || node.Transitions.ContainsKey(GraphDir.Right));
            var dir = row ? last ? GraphDir.Right : GraphDir.Left : last ? GraphDir.Down : GraphDir.Up;
            if (!_current.Graph.MoveToEdge(dir).Moved) SayAgain(false);
        }

        private static void Group(int dir)
        {
            Unselect();
            if (!_current.Graph.MoveStop(dir, true).Moved) SayAgain(false);
        }

        private static int _line;
        private static ControlId _lineOf;

        /// <summary>Through the card of the focused thing, round and round. It starts at the name each time the focus comes to a thing. The
        /// lines are read anew at each press, so they are never older than the screen.</summary>
        private static void Line(int dir)
        {
            var node = Node;
            if (!node.Id.Equals(_lineOf)) _line = 0;
            _lineOf = node.Id;
            var lines = node.Vtable.Lines?.Invoke() ?? node.Vtable.Announcements.Select(part => Speech.Clean(Read(part))).Where(text => text.Length > 0).ToList();
            if (lines.Count == 0)
            {
                Speech.Notice("details.none");
                return;
            }
            _line = ((Math.Min(_line, lines.Count - 1) + dir) % lines.Count + lines.Count) % lines.Count;
            Reply(lines[_line]);
        }

        /// <summary>The answer to a key, in words that are finished.</summary>
        public static void Reply(string text)
        {
            var reply = new Reply { EmptyKey = "details.none" };
            reply.Lines.Add(new LineShown { Text = text });
            Speech.Raise(() => reply);
        }

        /// <summary>All of a control's line, for reading it without going to it.</summary>
        public static string Whole(NodeVtable control) => Composer.Join(control.Sentences ? ". " : ", ", control.Announcements.Select(part => Speech.Clean(Read(part))));

        private static void Activate()
        {
            Unselect();
            if (!_current.Graph.Activate()) Speech.Notice("nothing.here");
        }

        private static void Back()
        {
            Unselect();
            if (Screen == null || !Screen.Back()) Speech.Notice("back.none");
        }

        private static void Details()
        {
            if (DetailsList.Open != null && Screen == DetailsList.Open) DetailsList.Close();
            else if (!_current.Graph.Tooltip()) Speech.Raise(() => new Details());
        }

        private static void Where()
        {
            if (Active) SayAgain(true);
            else Speech.Notice("busy");
        }

        /// <summary>At the end of a row the control is said again, so a key press is never met with silence.</summary>
        private static void SayAgain(bool withHeading)
        {
            _said = null;
            if (!withHeading) return;
            _saidHeading = false;
            _saidParents.Clear();
        }

        /// <summary>Goes to a control on the current screen. False when it isn't there.</summary>
        public static bool Focus(ControlId id) => _current != null && _current.Graph.Focus(id);

        /// <summary>Goes there on the next look, once the control exists.</summary>
        public static void FocusSoon(ControlId id)
        {
            if (_current == null) return;
            _current.Graph.State.NextSuggestedMove = id;
            Signals.Changed("focus");
        }

        /// <summary>Goes there on the next look and reads it in full, also when the player is on it already.</summary>
        public static void ReadSoon(ControlId id)
        {
            FocusSoon(id);
            _said = null;
        }

        /// <summary>When the list of ours that is up has gone, what the player was on under it is read in full, as it has changed.</summary>
        public static void ReadUnder() => _whole = true;

        /// <summary>Goes there and reads it in full, also when the player is on it already. False when it isn't there.</summary>
        public static bool Read(ControlId id)
        {
            if (!Focus(id)) return false;
            _said = null;
            return true;
        }

        /// <summary>Unity presses the selected control on Enter and Space by itself, and every click selects what it lands on. With nothing
        /// selected, only our own press counts. A gamepad lives by the selection, so it is left alone while one is in use.</summary>
        private static void Unselect()
        {
            if (Wiz.InputController.I != null && Wiz.InputController.I.UsingGamepad) return;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null && !Commands.Typing) events.SetSelectedGameObject(null);
        }

        // ---- looking ----

        /// <summary>Something was selected, or a text field was left.</summary>
        public static void SelectionChanged() => _unselect = true;

        public static void Tick()
        {
            if (_unselect && !Commands.Typing)
            {
                _unselect = false;
                Unselect();
            }
            bool texts = Signals.TakeTexts();
            if (!Signals.TakeLook() && !Commands.JustUsed)
            {
                if (texts && Node != null && _shownFor >= Settle && Node.Id.Equals(_said)) Watch(Node);
                return;
            }
            var screen = Screens.Pick();
            if (screen == null)
            {
                if (_current != null) Leave();
                return;
            }
            if (_current == null || !Equals(_current.Screen.Key, screen.Key)) Enter(screen);
            else _current.Screen = screen;

            if (!screen.Ready) return;

            if (!_current.Graph.Rerender())
            {
                if (!_emptyLogged)
                {
                    _emptyLogged = true;
                    Plugin.Log.LogInfo("[screen] " + screen.Name + " has nothing to focus yet");
                }
                return;
            }
            if (++_shownFor < Settle) return;
            if (_shownFor == Settle)
                Plugin.Log.LogInfo("[screen] " + screen.Name + ": " + Render.Order.Count + " nodes");
            Report();
        }

        private static void Enter(Screen screen)
        {
            bool over = screen.IsOverlay;
            _backFrom = _current != null && _current.Screen.IsOverlay ? _under : null;
            if (over)
            {
                _under = _current?.Screen.Key;
                _whole = false;
            }
            if (_current != null) Leave(over);
            if (!Places.TryGetValue(screen.Key, out var place))
            {
                Prune();
                place = new Place { Screen = screen };
                var state = new GraphState();
                var made = place;
                place.Graph = new KeyGraph(() => Build(made.Screen, state), state);
                Places[screen.Key] = place;
            }
            place.Screen = screen;
            _current = place;
            _shownFor = 0;
            _saidHeading = false;
            _said = null;
            _saidParents.Clear();
            _emptyLogged = false;
            Plugin.Log.LogInfo("[screen] enter " + screen.Name);
        }

        private static object _under;       // what an overlay lies over
        private static bool _whole;         // what is under it is to be read in full
        private static object _backFrom;    // the screen an overlay has just gone from

        private static void Leave(bool covered = false)
        {
            var left = _current;
            _current = null;
            Plugin.Log.LogInfo("[screen] leave " + left.Screen.Name);
            if (left.Screen.IsOverlay) Places.Remove(left.Screen.Key);
            if (covered) return;
            var node = left.Graph.CurrentNode;
            Hook.Run("screen left", () =>
            {
                left.Screen.Moved(node, null);
                left.Screen.Left();
            });
        }

        private static void Prune()
        {
            foreach (var key in Places.Keys.ToList())
                if (key is UnityEngine.Object thing && thing == null) Places.Remove(key);
        }

        /// <summary>The game uses one popup again for the next thing to show, and can close and open it within a frame, between two of our
        /// looks. Told at the closing itself, we take what opens next for the new screen it is.</summary>
        [HarmonyLib.HarmonyPatch(typeof(Wiz.UI.Menus), nameof(Wiz.UI.Menus.ClosePopup), typeof(Wiz.UI.UiPopup))]
        private static class PopupClosed
        {
            private static void Postfix(Wiz.UI.UiPopup popup) => Hook.Run("popup closed", () =>
            {
                Signals.Changed("popup closed");
                if (_current != null && Equals(_current.Screen.Key, popup)) Leave();
                Places.Remove(popup);
            });
        }

        /// <summary>A popup that closed starts afresh when it opens again.</summary>
        public static void Forget(object key)
        {
            if (_current != null && Equals(_current.Screen.Key, key)) return;
            Places.Remove(key);
        }

        private static GraphRender Build(Screen screen, GraphState state)
        {
            try
            {
                var builder = new GraphBuilder(state.Expanded);
                screen.Build(builder);
                return builder.Build();
            }
            catch (Exception e)
            {
                var text = screen.Name + ": " + e;
                if (text != _lastBuildError) Plugin.Log.LogError("[screen] could not build " + text);
                _lastBuildError = text;
                return null;
            }
        }

        private static void Report()
        {
            var node = Node;
            if (node == null) return;
            if (node.Id.Equals(_said))
            {
                Watch(node);
                return;
            }

            var from = _said;
            _said = node.Id;
            _lineOf = null;
            LiveTexts.Clear();
            bool first = !_saidHeading;
            _saidHeading = true;
            var parents = Parents(node);
            var entered = parents.Where(p => !_saidParents.Exists(q => q.Id.Equals(p.Id))).ToList();
            _saidParents = parents;

            // The game's own answer to landing here comes first, so what it draws is there to read.
            var before = from == null ? null : Render.NodeAt(from);
            Hook.Run("moved", () => Screen.Moved(before, node));

            var landing = new FocusLanded { Waits = !Commands.JustUsed, Sentences = node.Vtable.Sentences, Index = node.PositionIndex, Count = node.PositionCount };
            if (first) Hook.Run("heading", () => landing.Headings.AddRange(Screen.Heading()));
            foreach (var parent in entered) landing.Headings.Add(parent.Vtable.Announcements[0].Text());
            for (int i = 0; i < node.Vtable.Announcements.Count; i++)
            {
                var part = node.Vtable.Announcements[i];
                var text = Read(part);
                if (part.Live) LiveTexts[i] = text;
                if (part.Kind == Item.Body && !Settings.Speaks(Category.Detail)) continue;
                (part.Kind == Item.After ? landing.After : landing.Parts).Add(text);
            }
            if (first && _backFrom != null && Equals(_backFrom, Screen.Key))
            {
                // Back from a list of ours: only what the player is on again, as all of it was heard before.
                var label = landing.Parts.FirstOrDefault(part => part.Length > 0);
                landing.Headings.Clear();
                if (_whole) Speech.RaiseLast(() => landing);
                else Speech.RaiseLast(() => new FocusLanded { Parts = { label } });
                _whole = false;
                _backFrom = null;
                return;
            }
            Speech.RaiseLast(() => landing);
            Hook.Run("landed", () => Screen.Landed(node));
        }

        private static List<GraphNode> Parents(GraphNode node)
        {
            var list = new List<GraphNode>();
            for (var p = node.Parent; p != null; p = p.Parent) list.Insert(0, p);
            return list;
        }

        /// <summary>One part failing leaves the rest of the line.</summary>
        private static string Read(NodeAnnouncement part)
        {
            try { return part.Text() ?? ""; }
            catch (Exception e)
            {
                var text = Screen?.Name + ": " + e;
                if (text != _lastReadError) Plugin.Log.LogError("[screen] a part could not be read, " + text);
                _lastReadError = text;
                return "";
            }
        }

        private static void Watch(GraphNode node)
        {
            for (int i = 0; i < node.Vtable.Announcements.Count; i++)
            {
                var part = node.Vtable.Announcements[i];
                if (!part.Live) continue;
                var text = Read(part);
                LiveTexts.TryGetValue(i, out var before);
                if (text == before) continue;
                LiveTexts[i] = text;
                bool answers = Commands.JustUsed;
                if (part.Aloud != null && !part.Aloud()) continue;
                if (text.Length > 0) Speech.RaiseLast(() => new PartChanged { Text = text, AnswersKeyPress = answers });
            }
        }

        // ---- for the bridge ----

        public static Dictionary<string, object> Describe()
        {
            var result = new Dictionary<string, object> { ["screen"] = Screen?.Name, ["nodes"] = Render?.Order.Count ?? 0 };
            if (Render == null) return result;
            result["focus"] = Node?.Id.ToString();
            result["order"] = Render.Order.Select(node => (object)new Dictionary<string, object>
            {
                ["id"] = node.Id.ToString(),
                ["focused"] = node == Node,
                ["group"] = node.StopKey?.ToString(),
                ["text"] = string.Join(" | ", node.Vtable.Announcements.Select(p => Speech.Clean(Read(p))).Where(t => t.Length > 0)),
                ["presses"] = node.Vtable.OnActivate != null,
                ["adjusts"] = node.Vtable.OnAdjust != null,
                ["details"] = node.Vtable.OnTooltip != null,
            }).ToList();
            return result;
        }
    }
}
