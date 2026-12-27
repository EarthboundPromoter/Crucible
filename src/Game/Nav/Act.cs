using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AccessMod
{
    /// <summary>What a mouse does to a control, sent straight to it. The control's own checks run as they would for a click.</summary>
    internal static class Act
    {
        private static PointerEventData Pointer(GameObject target, PointerEventData.InputButton button)
        {
            var camera = Wiz.UI.Menus.I == null ? null : Wiz.UI.Menus.I.Camera;
            var position = camera == null ? Vector2.zero : (Vector2)RectTransformUtility.WorldToScreenPoint(camera, target.transform.position);
            return new PointerEventData(EventSystem.current)
            {
                button = button,
                position = position,
                pressPosition = position,
                clickCount = 1,
                eligibleForClick = true,
                pointerEnter = target,
                pointerPress = target,
                rawPointerPress = target,
                pointerId = -1,
            };
        }

        /// <summary>A left click. A control that can't be used now says so and is not clicked.</summary>
        public static bool Click(Selectable control)
        {
            if (control == null || !control.isActiveAndEnabled) return false;
            if (!control.IsInteractable())
            {
                Speech.Notice("control.unavailable");
                return false;
            }
            Click(control.gameObject);
            return true;
        }

        public static void Click(GameObject target)
        {
            Plugin.Log.LogInfo("[act] click " + Paths.Of(target.transform));
            var data = Pointer(target, PointerEventData.InputButton.Left);
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
            // The press alone can close or replace what was pressed.
            if (target == null) return;
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
            if (target == null) return;
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        }

        public static void RightPress(GameObject target)
        {
            Plugin.Log.LogInfo("[act] right press " + Paths.Of(target.transform));
            var data = Pointer(target, PointerEventData.InputButton.Right);
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
            if (target != null) ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
        }
    }

    internal static class Paths
    {
        /// <summary>Where something is in the scene, for the log.</summary>
        public static string Of(Transform t)
        {
            var text = t.name;
            for (int i = 0; i < 4 && t.parent != null; i++)
            {
                t = t.parent;
                text = t.name + "/" + text;
            }
            return text;
        }
    }
}
