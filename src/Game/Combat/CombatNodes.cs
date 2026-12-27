using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using Wiz;
using Wiz.Combat;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>The lines for the things in a fight, used on the board and again when they are choices for a target.</summary>
    internal static class CombatNodes
    {
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        public static Item For(CombatHandler combat, Entity entity)
        {
            switch (entity)
            {
                case Enemy enemy: return Enemy(combat, enemy);
                case Unit unit: return Person(unit);
                case Spell spell: return Spell(spell);
                case Dice dice: return Die(dice);
                default:
                {
                    var card = Card(entity);
                    var item = new Item(() => card != null ? card.Name : Fighters.NameOf(entity));
                    if (card != null) item.Then(card.Text).Details(card.Details);
                    return item;
                }
            }
        }

        private static Card Card(Entity entity)
        {
            switch (entity)
            {
                case Potion potion when potion.Gizmo != null: return Cards.Of(potion.Gizmo);
                case Artifact artifact when artifact.Gizmo != null: return Cards.Of(artifact.Gizmo);
                case Ritual ritual when ritual.Gizmo != null: return Cards.Of(ritual.Gizmo);
                default: return null;
            }
        }

        private static string Health(Unit unit)
        {
            Fighters.Read(unit, out int health, out int max);
            return S("fighter.health", health, max);
        }

        private static Item Person(Unit unit) => new Item(() => Fighters.Name(unit))
            .Live(() => Health(unit))
            .Live(() => string.Join(", ", Fighters.Statuses(unit)))
            .Details(() => Fighters.StatusDetails(unit));

        private static Item Enemy(CombatHandler combat, Enemy enemy) => new Item(() => Fighters.Name(enemy))
            .Live(() => Health(enemy))
            .With(() => string.Join(", ", Fighters.Intent(enemy)))
            .Live(() => string.Join(", ", Fighters.Statuses(enemy)))
            .Live(() => combat.controls.stickyTarget == enemy ? S("fighter.sticky") : null)
            .Details(() => Fighters.IntentDetails(enemy).Concat(Fighters.StatusDetails(enemy)));

        public static Item Die(Dice dice) => new Item(() => S("die", Fighters.DieText(dice)))
            .Live(() => Hand.Held == dice ? S("die.held") : null)
            .With(() => dice.IsLockedByEnchant ? S("die.locked") : null)
            // The first of its tooltips is about what has been done to the die. A plain one has none.
            .Then(() => Texts.Tooltips(dice.Tooltips).FirstOrDefault()?.Body)
            .Details(() => Texts.Tooltips(dice.Tooltips));

        public static Item Spell(Spell spell) => new Item(() => Cards.SpellTitle(spell.Gizmo) ?? Fighters.NameOf(spell))
            .With(() => Buff(spell))
            .With(() => Fit(spell))
            .With(() => Cards.Sockets(spell))
            // Every spell gets its uses back as a turn ends, which is no news.
            .LiveWhile(() => spell.Combat.activeState is PlayerActionState, () => Cards.Uses(spell.Gizmo))
            .Live(() => spell.IsPlayable ? null : S("spell.unplayable"))
            .With(() => string.Join(", ", Cards.Bonuses(spell.Gizmo)))
            .Then(() => Texts.Of(spell.Gizmo.descriptionLabel))
            .Details(() => Cards.Of(spell.Gizmo).Details());

        /// <summary>While a die is held the game marks the spells that would take it.</summary>
        private static string Fit(Spell spell) => Hand.Held == null ? null : S(Hand.Fits(spell, Hand.Held) ? "die.fits" : "die.wont-fit");

        /// <summary>The banner across a spell that something has been done to.</summary>
        public static string Buff(Spell spell)
        {
            var overlay = spell.currentBuff == null ? null : spell.currentBuff.overlay;
            return overlay == null || overlay.header == null ? null : Texts.Of(overlay.header.titleText);
        }

        /// <summary>These groups are drawn side by side, so left and right walk them as well as up and down.</summary>
        public static void Sideways(GraphBuilder b, List<ControlId> ids)
        {
            for (int i = 1; i < ids.Count; i++)
            {
                b.Connect(ids[i - 1], GraphDir.Right, ids[i]);
                b.Connect(ids[i], GraphDir.Left, ids[i - 1]);
            }
        }
    }
}
