using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using HarmonyLib;
using UnityEngine;
using Wiz;
using Wiz.Combat;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>Choosing targets. The game asks its keyboard controls each frame what is pointed at and whether it was clicked. While our
    /// cursor is in use we answer those questions, and the game does the rest, refusals included. The mouse takes over again as soon as it moves.</summary>
    internal static class Targeting
    {
        private static Entity _cursor;
        private static bool _ours, _confirm, _cancel;
        private static Vector3 _mouse;
        private static TargetScreen _screen;

        /// <summary>The arrow is out and our cursor answers for the mouse.</summary>
        public static bool Active => _ours && _cursor != null && _screen != null && IsUp(_screen.Combat);

        /// <summary>What is looking for its target.</summary>
        public static Entity Caster => _screen != null && IsUp(_screen.Combat) ? _screen.Targets.item : null;

        public static bool IsUp(CombatHandler combat) =>
            combat?.controls?.targets != null && combat.targetArrow != null && combat.targetArrow.IsShowing;

        public static Screen Screen(CombatHandler combat)
        {
            if (_screen == null || _screen.Targets != combat.controls.targets) _screen = new TargetScreen(combat);
            return _screen;
        }

        private static void Point(Entity entity)
        {
            _cursor = entity;
            _ours = entity != null;
            _mouse = Input.mousePosition;
        }

        private static void Stop()
        {
            _cursor = null;
            _ours = _confirm = _cancel = false;
        }

        /// <summary>The game drew what the chosen target would suffer. It does so a frame after we point at it.</summary>
        public static void PreviewDrawn()
        {
            if (Active) Previews.SayIfDrawn();
        }

        // ---- the game's questions ----

        private static bool Answering()
        {
            if (!Active) return false;
            if ((Input.mousePosition - _mouse).sqrMagnitude > 25f || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
            {
                _ours = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(KeyboardCombatControls), nameof(KeyboardCombatControls.GetHoveredEntity))]
        private static class Hovered
        {
            private static bool Prefix(TargetHandle targetHandle, ref Entity __result)
            {
                try
                {
                    if (!Answering() || targetHandle == null || !targetHandle.HasEntity(_cursor)) return true;
                    __result = _cursor;
                    return false;
                }
                catch (System.Exception e) { Plugin.Log.LogError("[target hovered] " + e); return true; }
            }
        }

        [HarmonyPatch(typeof(KeyboardCombatControls), nameof(KeyboardCombatControls.IsClickingConfirm))]
        private static class Confirm
        {
            private static bool Prefix(ref bool __result)
            {
                if (!_confirm) return true;
                _confirm = false;
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(KeyboardCombatControls), nameof(KeyboardCombatControls.IsClickingCancel))]
        private static class Cancel
        {
            private static bool Prefix(ref bool __result)
            {
                if (!_cancel && HelpScreen.TakesEscape)
                {
                    // The right mouse button still cancels.
                    __result = Input.GetMouseButtonDown(1);
                    return false;
                }
                if (!_cancel) return true;
                _cancel = false;
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(KeyboardCombatControls), nameof(KeyboardCombatControls.GetArrowHoverPosition))]
        private static class Arrow
        {
            private static bool Prefix(ref Vector3 __result)
            {
                try
                {
                    var point = Answering() ? _cursor.UiVfxPoint : null;
                    if (point == null) return true;
                    __result = point.position;
                    return false;
                }
                catch (System.Exception e) { Plugin.Log.LogError("[target arrow] " + e); return true; }
            }
        }

        // ---- the screen ----

        private sealed class TargetScreen : Screen
        {
            public readonly CombatHandler Combat;
            public readonly TargetHandle Targets;

            public TargetScreen(CombatHandler combat)
            {
                Combat = combat;
                Targets = combat.controls.targets;
            }

            public override object Key => Targets;
            public override string Name => "Target";

            public override IEnumerable<string> Heading()
            {
                yield return Fighters.NameOf(Targets.item);
                yield return Targets.selectAmount > 1 ? Plugin.Strings.Get("target.choose-many", Targets.selectAmount) : Plugin.Strings.Get("target.choose");
            }

            private bool Valid(Entity entity) => Targets.GetSelectableEntities().Contains(entity);

            /// <summary>All of the fight can be read. Only what is a target can be chosen.</summary>
            public override void Build(GraphBuilder b)
            {
                var choices = Targets.GetSelectableEntities().Where(e => e != null).ToList();
                new FightBoard(Combat, Mark, entity => () => Choose(entity)).Build(b, choices);
                var sticky = Combat.controls.stickyTarget;
                var start = sticky != null && choices.Contains(sticky) ? sticky : choices.OfType<Enemy>().OrderBy(e => e.positionIndex).FirstOrDefault() ?? choices.FirstOrDefault();
                if (start != null) b.SetStart(ControlId.ForObject(start));
            }

            private string Mark(Entity entity) => !Valid(entity) ? Plugin.Strings.Get("die.invalid")
                : Targets.GetSelectionState(entity).HasFlag(SelectionState.Selected) ? Plugin.Strings.Get("target.picked") : null;

            private void Choose(Entity target)
            {
                if (!Valid(target))
                {
                    Speech.Notice("target.invalid");
                    return;
                }
                Plugin.Log.LogInfo("[act] target " + Speech.Clean(Fighters.Name(target)));
                Point(target);
                _confirm = true;
                int left = Targets.GetSelectsLeft();
                bool adding = !Targets.GetSelectionState(target).HasFlag(SelectionState.Selected);
                if (adding && left > 1) Speech.Notice("target.left", left - 1);
            }

            public override void Moved(GraphNode from, GraphNode to)
            {
                _confirm = false;
                Point(to?.Id.Reference is Entity entity && Valid(entity) ? entity : null);
            }

            public override bool Back()
            {
                if (!Targets.canCancel)
                {
                    Speech.Notice("target.no-cancel");
                    return true;
                }
                _cancel = true;
                Speech.Notice("target.cancelled");
                return true;
            }

            public override void Left() => Stop();
        }
    }
}
