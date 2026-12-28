using System;
using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using Wiz;
using Wiz.Combat;
using Wiz.CombatEffects;
using Wiz.Utility;

namespace AccessMod
{
    /// <summary>The lines for the things in a fight, used on the board and again when they are choices for a target.</summary>
    internal static class CombatNodes
    {
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        /// <param name="mark">Whether it can take what is being placed: the held die, or the spell looking for a target.</param>
        public static Item For(CombatHandler combat, Entity entity, Func<string> mark)
        {
            switch (entity)
            {
                case Enemy enemy: return Unit(enemy, () => Fighters.Intent(enemy), () => Fighters.IntentDetails(enemy), mark)
                    .Live(() => combat.controls.stickyTarget == enemy ? S("fighter.sticky") : null);
                case Unit unit: return Unit(unit, () => new List<string>(), () => new Passage[0], mark);
                case Spell spell: return Spell(spell, mark);
                case Dice dice: return Die(dice, mark);
                case Ritual ritual when ritual.Gizmo != null: return Ritual(ritual, mark);
                default: return new Item(() => Fighters.NameOf(entity)).Live(mark).Unplaced();
            }
        }

        private static string Health(Unit unit)
        {
            Fighters.Read(unit, out int health, out int max);
            return S("fighter.health", health, max);
        }

        private static Item Unit(Unit unit, Func<List<string>> intent, Func<IEnumerable<Passage>> about, Func<string> mark) => new Item(() => Fighters.Name(unit))
            .Live(mark)
            .Live(() => Health(unit))
            .With(() => string.Join(", ", intent()))
            .Live(() => string.Join(", ", Fighters.Statuses(unit)))
            .Details(() => about().Concat(Fighters.StatusDetails(unit)))
            .Lines(() => UnitLines(unit, intent(), about()))
            .Unplaced();

        /// <summary>The name, the health, each thing it will do, and each status with what it means.</summary>
        private static List<string> UnitLines(Unit unit, List<string> intent, IEnumerable<Passage> about)
        {
            var lines = new List<string> { Fighters.Name(unit), Health(unit) };
            lines.AddRange(intent.Select(Speech.Clean));
            var heard = new List<string>(intent);
            var more = about.ToList();
            foreach (var status in Fighters.ShownStatuses(unit))
            {
                var told = Texts.Tooltips(status.Tooltips).ToList();
                var body = told.FirstOrDefault()?.Body;
                lines.Add(Composer.Join(". ", new[] { Speech.Clean(Fighters.StatusText(status)), Speech.Clean(body) }));
                if (body != null) heard.Add(body);
                more.AddRange(told.Skip(1));
            }
            lines.AddRange(Item.Extra(more, heard));
            return lines.Where(line => line.Length > 0).ToList();
        }

        private static Item Die(Dice dice, Func<string> mark) => new Item(() => Fighters.Die(dice).Value.ToString())
            .With(() => Fighters.Die(dice).Enchant)
            .Live(mark)
            .Live(() => Hand.Held == dice ? S("die.held") : null)
            .With(() => dice.IsLockedByEnchant ? S("die.locked") : null)
            // The first of its tooltips is about what has been done to the die. A plain one has none.
            .Then(() => Texts.Tooltips(dice.Tooltips).FirstOrDefault()?.Body)
            .Details(() => Texts.Tooltips(dice.Tooltips));

        public static Item Spell(Spell spell, Func<string> mark = null) => new Item(() => Cards.Numbered(spell.Combat.entities.spells.IndexOf(spell) + 1, Cards.SpellTitle(spell.Gizmo) ?? Fighters.NameOf(spell)))
            .With(() => Buff(spell))
            .Live(mark ?? (() => null))
            .Text(() => Texts.Of(spell.Gizmo.descriptionLabel) ?? EffectDescriptions.GetDescription(spell.Data, DescArgs.AllowSkipNames))
            .With(() => Cards.Sockets(spell))
            // Every spell gets its charges back as a turn ends, which is no news.
            .LiveWhile(() => spell.Combat.activeState is PlayerActionState, () => Cards.Uses(spell.Gizmo))
            .Details(() => Cards.Of(spell.Gizmo).Details())
            .Sentences().Unplaced();

        /// <summary>What it would do now, or that it would do nothing, and its Energy. What more Energy would bring is in its lines.</summary>
        private static Item Ritual(Ritual ritual, Func<string> mark)
        {
            var card = Cards.Of(ritual.Gizmo);
            return new Item(() => RitualName(ritual))
                .Live(mark)
                .Live(() => ritual.IsPlayable ? null : S("item.inactive"))
                .Text(() => ritual.IsPlayable ? RitualText.Now(card.Text()) : null)
                .Live(() => Energy(ritual))
                .Details(card.Details)
                .Lines(() => RitualLines(ritual, card))
                .Sentences().Unplaced();
        }

        private static string RitualName(Ritual ritual) => Cards.Of(ritual.Gizmo).Name ?? Fighters.NameOf(ritual);

        private static string Energy(Ritual ritual) => ritual.BaseCooldown > 0 ? S("item.energy", S("sign.of", ritual.Stacks, ritual.BaseCooldown)) : null;

        private static List<string> RitualLines(Ritual ritual, Card card)
        {
            var lines = new List<string> { RitualName(ritual), ritual.IsPlayable ? null : S("item.inactive"), Energy(ritual) };
            var text = card.Text();
            // Each line of the effect asks for so much Energy. The game keeps the most and the least beside what it writes.
            var asked = EffectHelper.GetAllLogic<HasStackAmount>(ritual).Select(x => new { From = x.minAmount.GetInt(ritual.Data), To = x.maxAmount.GetInt(ritual.Data) }).ToList();
            bool Holds(int from, int energy) => asked.Exists(x => x.From == from) ? asked.Exists(x => x.From == from && energy >= from && (x.To == -1 || energy <= x.To)) : energy >= from;
            for (int energy = 1; energy <= ritual.BaseCooldown; energy++)
            {
                var does = Speech.Clean(RitualText.At(text, energy, ritual.BaseCooldown, Holds));
                if (does.Length > 0) lines.Add(Composer.Join(". ", new[] { S("item.energy", energy), does }));
            }
            lines.AddRange(Item.Extra(card.Details(), new[] { text }));
            return lines.Where(line => !string.IsNullOrEmpty(line)).Select(Speech.Clean).ToList();
        }

        /// <summary>"Countdown, 1 Energy. minus 2 Countdown", or "Countdown, inactive".</summary>
        public static string RitualBrief(Ritual ritual) => ritual.IsPlayable
            ? Composer.Join(". ", new[] { S("status.now", Speech.Clean(RitualName(ritual)), S("item.energy", ritual.Stacks)), Speech.Clean(RitualText.Now(Cards.Of(ritual.Gizmo).Text())) })
            : S("status.now", Speech.Clean(RitualName(ritual)), S("item.inactive"));

        /// <summary>The banner across a spell that something has been done to.</summary>
        public static string Buff(Spell spell)
        {
            var overlay = spell.currentBuff == null ? null : spell.currentBuff.overlay;
            return overlay == null || overlay.header == null ? null : Texts.Of(overlay.header.titleText);
        }
    }
}
