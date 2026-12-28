using System.Collections.Generic;
using System.Linq;
using Wiz;
using Wiz.Combat;

namespace AccessMod
{
    /// <summary>The die the player has picked up. It is only our note of which one: the game hears of it when it is dropped into a
    /// spell, through the same call that ends a mouse drag.</summary>
    internal static class Hand
    {
        private static Dice _held;

        public static Dice Held
        {
            get
            {
                if (_held == null) return null;
                bool there = !_held.isDestroyed && _held.gizmo != null && _held.slot == null && _held.Combat == GameSessionManager.Session?.Combat
                    && _held.Combat.entities.dices.Contains(_held);
                if (!there) _held = null;
                return _held;
            }
        }

        public static void PickOrPutDown(Dice dice)
        {
            if (Held == dice)
            {
                PutDown();
                return;
            }
            if (!CanTake(dice)) return;
            _held = dice;
            Speech.Notice("die.picked", Fighters.DieText(dice));
        }

        public static bool PutDown()
        {
            if (Held == null) return false;
            _held = null;
            Speech.Notice("die.dropped");
            return true;
        }

        private static bool CanTake(Dice dice)
        {
            if (dice.gizmo != null && dice.gizmo.draggable.CanBeDragged) return true;
            Speech.Notice(dice.IsLockedByEnchant ? "die.locked" : dice.Combat.AllowSoftInput ? "die.stuck" : "busy");
            return false;
        }

        /// <summary>What the game marks on a spell while a die is dragged: whether it would take it.</summary>
        public static bool Fits(Spell spell, Dice dice) => SlotDropResult.Create(spell, dice).isValid;

        /// <summary>True when the die is on its way into the spell.</summary>
        public static bool Place(Dice dice, Spell spell)
        {
            if (!CanTake(dice)) return false;
            var expected = SlotDropResult.Create(spell, dice);
            Plugin.Log.LogInfo("[act] die " + dice.lastResult + " into " + Speech.Clean(Fighters.NameOf(spell)) + ", expected to be " + (expected.isValid ? "taken" : "refused"));
            var left = expected.isValid ? Cards.LeftAfter(spell, dice, expected) : null;
            dice.gizmo.draggable.TryDropInto(spell.Gizmo.dropTarget);
            if (!expected.isValid)
            {
                // Some refusals pop up a reason, which is said as the game shows it. The others only send the die back.
                if (!expected.HasError) Speech.Notice("die.refused");
                return false;
            }
            if (_held == dice) _held = null;
            // Only what is new. A die that completes the spell is answered by the spell itself.
            if (left != null)
            {
                bool there = Host.Node?.Id.Reference == spell;
                Host.Reply(there ? left : Plugin.Strings.Get("die.left", Speech.Clean(Fighters.NameOf(spell)), left));
            }
            return true;
        }

        /// <summary>Takes the last removable die out of a spell, as dragging it off and letting go would.</summary>
        public static bool TakeBack(Spell spell)
        {
            var dice = spell.PlacedDice.LastOrDefault(d => d.IsGrabable());
            if (dice == null) return false;
            Plugin.Log.LogInfo("[act] die " + dice.lastResult + " out of " + Speech.Clean(Fighters.NameOf(spell)));
            var text = Fighters.DieText(dice);
            dice.gizmo.draggable.dragStarted?.Invoke();
            dice.gizmo.draggable.dragReleased?.Invoke();
            dice.gizmo.draggable.TryDropInto(null);
            dice.gizmo.draggable.dragEnded?.Invoke();
            Speech.Notice("die.returned", text);
            return true;
        }
    }
}
