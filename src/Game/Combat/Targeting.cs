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

            public override void Build(GraphBuilder b)
            {
                var choices = Targets.GetSelectableEntities().Where(e => e != null).ToList();
                var ordered = choices.OfType<Enemy>().OrderBy(e => e.positionIndex).Cast<Entity>().Concat(choices.Where(e => !(e is Enemy))).ToList();
                var ids = new List<ControlId>();
                foreach (var entity in ordered)
                {
                    var target = entity;
                    var item = CombatNodes.For(Combat, target)
                        .Live(() => Targets.GetSelectionState(target).HasFlag(SelectionState.Selected) ? Plugin.Strings.Get("target.picked") : null)
                        .Press(() => Choose(target));
                    var id = ControlId.ForObject(target);
                    ids.Add(id);
                    b.AddItem(id, item);
                }
                CombatNodes.Sideways(b, ids);
                var sticky = Combat.controls.stickyTarget;
                if (sticky != null && choices.Contains(sticky)) b.SetStart(ControlId.ForObject(sticky));
            }

            private void Choose(Entity target)
            {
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
                if (to?.Id.Reference is Entity entity) Point(entity);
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
