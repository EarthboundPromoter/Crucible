using System;
using System.Linq;
using AccessMod.Core;
using HarmonyLib;
using UnityEngine;
using Wiz;
using Wiz.Cam;
using Wiz.Combat;
using Wiz.UI;

namespace AccessMod
{
    /// <summary>The keys that work from anywhere on the board, and the game's own keys that would clash with ours.</summary>
    internal static class CombatKeys
    {
        private static CombatHandler Combat => Host.Screen is CombatScreen || Targeting.IsUp(GameSessionManager.Session?.Combat) ? GameSessionManager.Session?.Combat : null;
        private static CombatScreen Board => Host.Screen as CombatScreen;
        private static bool InFight() => Combat != null;
        private static bool OnBoard() => Board != null;

        public static void Register()
        {
            Commands.Register("EndTurn", "key:E", () => Board.Board.EndTurn(), OnBoard);
            Commands.Register("ResetTurn", "key:Z", () => Board.Board.ResetTurn(), OnBoard);
            Commands.Register("Intents", "key:I", Intents, InFight);
            Commands.Register("Health", "key:H", () => Health(false), InRun);
            Commands.Register("HealthOnly", "key:Ctrl+H", () => Health(true), InRun);
            Commands.Register("Block", "key:Ctrl+B", () => Host.Reply(Fighters.Block(Fight.entities.wizard)), Fighting);
            Commands.Register("Rituals", "key:Ctrl+R", Rituals, Fighting);
            Commands.Register("Gold", "key:Ctrl+G", () => Host.Reply(Plugin.Strings.Get("panel.gold-now", GameSessionManager.Session.state.Gold)), InRun);
            Commands.Register("Dice", "key:V", Dice, InFight);
            Commands.Register("Preview", "key:P", Preview, () => InFight() || Host.Screen is PotionMenuScreen);
            Commands.Register("MarkTarget", "key:M", Mark, OnBoard);
            Commands.Register("SpellBook", "key:B", Book, () => GameSessionManager.Session?.sessionInput != null);
            Commands.Register("Inspect", "key:Shift+K", Inspect, () => Host.Active);
            for (int i = 1; i <= 9; i++)
            {
                int number = i;
                var command = Commands.Register("Spell" + number, "key:Digit" + number + ", key:Numpad" + number, () => Board.PlaceIn(number), OnBoard);
                command.HelpKey = "command.Spell";
                command.HelpArgs = new object[] { number };
                var read = Commands.Register("ReadSpell" + number, "key:Ctrl+Digit" + number + ", key:Ctrl+Numpad" + number, () => ReadSpell(number), InRun);
                read.HelpKey = "command.ReadSpell";
                read.HelpArgs = new object[] { number };
            }
        }

        private static void Intents()
        {
            var reply = new Reply { EmptyKey = "intent.none" };
            reply.Lines.AddRange(TurnWatch.Intents(Combat));
            Speech.Raise(() => reply);
        }

        private static bool InRun() => GameSessionManager.Session?.state != null;

        /// <summary>The fight going on, whatever window is over it.</summary>
        private static CombatHandler Fight => Scenes.IsOpen(Scenes.Combat) ? GameSessionManager.Session?.Combat : null;
        private static bool Fighting() => Fight?.entities?.wizard != null;

        private static void Rituals()
        {
            var rituals = Fight.entities.rituals.Where(r => r.Gizmo != null).ToList();
            if (rituals.Count == 0) Speech.Notice("ritual.none");
            else Host.Reply(Composer.Join(". ", rituals.Select(CombatNodes.RitualBrief)));
        }

        /// <summary>The spell's line as it is on landing there. Outside a fight there is no board, so it is read
        /// from the spell book's own data, under the number it has there.</summary>
        private static void ReadSpell(int number)
        {
            Item line = null;
            if (Fighting())
            {
                var spell = Fight.entities.spells.ElementAtOrDefault(number - 1);
                if (spell?.Gizmo != null) line = CombatNodes.Spell(spell);
            }
            else
            {
                var spell = GameSessionManager.Session.state.ActiveSpells.FirstOrDefault(s => s.slotIndex == number - 1);
                if (spell != null) line = Cards.Undrawn(spell, number);
            }
            if (line == null) Speech.Notice("spell.none", number);
            else Host.Reply(Host.Whole(line));
        }

        private static void Health(bool only)
        {
            var session = GameSessionManager.Session;
            var reply = new Reply();
            if (session.Combat?.entities?.wizard != null) reply.Lines.Add(Fighters.State(session.Combat.entities.wizard));
            else
            {
                var bar = session.sessionUi?.wizardPanel == null ? null : session.sessionUi.wizardPanel.healthBar;
                if (bar != null)
                    reply.Lines.Add(new FighterState { Who = new Fighter { IsYou = true }, Health = Fighters.ShownHealth(bar), MaxHealth = Fighters.ShownMaxHealth(bar) });
            }
            if (only && reply.Lines.Count > 0)
            {
                var state = (FighterState)reply.Lines[0];
                Host.Reply(Plugin.Strings.Get("fighter.health", state.Health, state.MaxHealth));
                return;
            }
            Speech.Raise(() => reply);
        }

        private static void Dice()
        {
            var left = new DiceLeft { Dice = Fighters.Dice(Combat).Select(Fighters.Die).ToList() };
            var reply = new Reply();
            reply.Lines.Add(left);
            Speech.Raise(() => reply);
        }

        private static void Preview()
        {
            if (Board != null) Board.SayPreview();
            else Previews.Say();
        }

        /// <summary>The game's own Ctrl+click on an enemy: spells that need one target go there without asking.</summary>
        private static void Mark()
        {
            var enemy = Board.FocusedEnemy;
            var controls = Board.Combat.controls;
            if (enemy == null)
            {
                Speech.Notice("fighter.none");
                return;
            }
            bool on = controls.stickyTarget != enemy;
            if (on) controls.SetStickyTarget(enemy);
            else controls.ClearStickyTarget();
            // The mark is a part of the enemy's line, which says itself when it appears. It says nothing when it goes.
            if (!on) Speech.Notice("fighter.sticky-off");
        }

        private static void Book()
        {
            bool open = Menus.I.IsTopPopup<SpellBookPopup>();
            GameSessionManager.Session.sessionInput.ToggleSpellBook();
            if (Menus.I.IsTopPopup<SpellBookPopup>() == open) Speech.Notice("busy");
        }

        private static void Inspect()
        {
            var on = Host.Node?.Id.Reference;
            var thing = on is Spell spell ? spell.Gizmo : on as Component;
            var clicker = thing == null ? null : thing.GetComponentInChildren<SpellInfoClicker>(false) ?? thing.GetComponentInParent<SpellInfoClicker>();
            if (clicker == null)
            {
                Speech.Notice("inspect.none");
                return;
            }
            int before = Menus.I.openPopups.Count;
            Act.RightPress(clicker.gameObject);
            if (Menus.I.openPopups.Count == before) Speech.Notice("busy");
        }

        // ---- keys the game reads for itself ----

        private static readonly KeyCode[] EndTurnKeys = { KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space };

        /// <summary>The game ends the turn on Enter, which here picks things up and puts them down, and on Space, which is too easily pressed. Our
        /// own key ends it, and the button.</summary>
        [HarmonyPatch(typeof(KeyboardCombatControls), "HandleKeyInput")]
        private static class GameKeys
        {
            private static bool Prefix()
            {
                try
                {
                    // Even when we have no focus: a press meant for us must never end the turn.
                    if (EndTurnKeys.Any(Input.GetKeyDown)) return false;
                    if (!Host.Active) return true;
                    bool digit = Enumerable.Range(1, 9).Any(n => Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n));
                    // With Ctrl it only reads a spell, whatever the mouse is on.
                    if (digit && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) return false;
                    // With no die of ours, the number belongs to the one under the mouse, unless we have just used it.
                    return !digit || Commands.LastFrame != Time.frameCount && Hand.Held == null && Board?.FocusedDie == null;
                }
                catch (Exception e) { Plugin.Log.LogError("[game keys] " + e); return true; }
            }
        }

        /// <summary>The arrow keys also push the map's camera. They walk our map now, and the camera follows that. W, A, S and D still push it.</summary>
        [HarmonyPatch(typeof(CameraMover), nameof(CameraMover.ApplyMoveAndAnimate))]
        private static class GameCamera
        {
            private static bool Prefix()
            {
                try
                {
                    return !Host.Active || !(Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow));
                }
                catch (Exception e) { Plugin.Log.LogError("[game camera] " + e); return true; }
            }
        }
    }
}
