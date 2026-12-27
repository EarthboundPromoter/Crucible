using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using TMPro;
using Wiz;
using Wiz.Combat;
using Wiz.Enemies;
using Wiz.UI;

namespace AccessMod
{
    /// <summary>Reads the people and dice of a fight, as they are drawn at the moment. The game settles the numbers first and
    /// plays them afterwards, so a unit's own fields can be ahead of the screen.</summary>
    internal static class Fighters
    {
        private static readonly Member<HealthBar, int> Health = new Member<HealthBar, int>("_visibleHealth");
        private static readonly Member<HealthBar, int> MaxHealth = new Member<HealthBar, int>("_visibleMaxHealth");
        private static readonly Member<StatusEffectGizmo, int> StatusCount = new Member<StatusEffectGizmo, int>("_currentCount");

        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        /// <summary>The simulated fights the game runs to work out its previews and the enemies' choices.</summary>
        public static bool IsReal(CombatHandler combat) => combat != null && !combat.isCopy;

        public static bool IsReal(Unit unit) => unit != null && !unit.IsCopy && (unit.Combat == null || !unit.Combat.isCopy);

        public static Fighter Of(Entity entity)
        {
            switch (entity)
            {
                case Enemy enemy:
                {
                    var name = enemy.unitEntry.NameLoc.Get();
                    // Counted over everyone who has been in the fight, so a number never passes to someone else.
                    var alike = enemy.Combat.entities.enemies.Where(e => e != null && e.unitEntry.NameLoc.Get() == name).ToList();
                    return new Fighter { Id = enemy, Name = name, Number = alike.Count > 1 ? alike.IndexOf(enemy) + 1 : (int?)null };
                }
                case Wizard wizard:
                    return new Fighter { Id = wizard, IsYou = true };
                case Dice dice:
                    return new Fighter { Id = dice, Name = S("die", dice.lastResult) };
                default:
                    return new Fighter { Id = entity, Name = NameOf(entity) };
            }
        }

        public static string NameOf(Entity entity)
        {
            if (entity is Spell spell && spell.Data?.Entry != null) return spell.Data.Entry.NameLoc.Get();
            return entity is EntityWithEffects thing && thing.Entry is INamedEntry named ? named.NameLoc.Get() : null;
        }

        public static string Name(Entity entity) => Speech.Name(Of(entity));

        public static FighterState State(Unit unit)
        {
            var state = new FighterState { Who = Of(unit) };
            Read(unit, out state.Health, out state.MaxHealth);
            state.Statuses.AddRange(Statuses(unit));
            return state;
        }

        public static void Read(Unit unit, out int health, out int max)
        {
            var bar = unit.gizmo == null ? null : unit.gizmo.healthBar;
            health = bar == null ? unit.health : Health.Of(bar);
            max = bar == null ? unit.maxHealth : MaxHealth.Of(bar);
        }

        public static int ShownHealth(HealthBar bar) => Health.Of(bar);
        public static int ShownMaxHealth(HealthBar bar) => MaxHealth.Of(bar);

        /// <summary>The little pictures by the health bar, each with its number if it has one.</summary>
        public static IEnumerable<string> Statuses(Unit unit)
        {
            foreach (var status in unit.statusEffects.ToList())
            {
                if (status?.gizmo == null || !status.gizmo.gameObject.activeInHierarchy || status.entry.statusPresentation == StatusEffectPresentation.Hidden) continue;
                var name = status.entry.nameLoc.Get();
                yield return status.entry.statusPresentation == StatusEffectPresentation.Number ? name + " " + StatusCount.Of(status.gizmo) : name;
            }
        }

        public static IEnumerable<Passage> StatusDetails(Unit unit)
        {
            foreach (var status in unit.statusEffects.ToList())
                if (status?.gizmo != null && status.gizmo.gameObject.activeInHierarchy)
                    foreach (var passage in Texts.Tooltips(status.Tooltips)) yield return passage;
        }

        public static List<Enemy> Enemies(CombatHandler combat) =>
            combat.entities.AliveEnemies.Where(e => e.gizmo != null && e.gizmo.gameObject.activeInHierarchy).OrderBy(e => e.positionIndex).ToList();

        // ---- what enemies show they will do ----

        /// <summary>The game's own words for the pictures over an enemy's head. Empty while none are drawn.</summary>
        public static List<string> Intent(Enemy enemy)
        {
            var info = Info(enemy);
            return info == null ? new List<string>() : info.effectInfos.Select(e => Texts.Brackets(e.tooltip)).Where(t => !string.IsNullOrEmpty(t)).ToList();
        }

        public static IEnumerable<Passage> IntentDetails(Enemy enemy)
        {
            var info = Info(enemy);
            return info?.effectTooltips == null ? new List<Passage>() : Texts.Tooltips(info.effectTooltips);
        }

        private static IntentInfo Info(Enemy enemy) =>
            enemy.gizmo == null || enemy.IsDead || enemy.CurrentIntent == null ? null : IntentHelper.CreateInfo(enemy, enemy.CurrentIntent);

        // ---- dice ----

        public static List<Dice> Dice(CombatHandler combat) =>
            combat.entities.GetUnslottedDice().Where(d => !d.isDestroyed && d.gizmo != null && d.gizmo.gameObject.activeInHierarchy && !Placed(d))
                .OrderBy(d => d.positionIndex).ToList();

        /// <summary>On its way into a slot, but not yet counted there.</summary>
        private static bool Placed(Dice dice) => dice.gizmo.GetComponentInParent<DiceSlotGizmo>() != null;

        public static DieState Die(Dice dice) =>
            new DieState { Value = dice.lastResult, Enchant = dice.enchant?.enchantEntry is INamedEntry named ? named.NameLoc.Get() : null };

        public static string DieText(Dice dice) => Speech.Die(Die(dice));
    }
}
