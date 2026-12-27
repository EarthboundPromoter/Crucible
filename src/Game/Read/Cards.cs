using System;
using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wiz;
using Wiz.Combat;
using Wiz.Utility;
using Wiz.Rituals;
using Wiz.Runes;
using Wiz.Tooltips;
using Wiz.UI;
using Wiz.VoidMap;

namespace AccessMod
{
    /// <summary>One of the game's item cards, read from what is drawn on it.</summary>
    internal sealed class Card
    {
        public Component Gizmo;
        public Func<IEnumerable<string>> Short;     // name first
        public Func<string> Text;                   // what it does
        public Func<IEnumerable<Passage>> Details;
        public string Name => Short().FirstOrDefault(s => !string.IsNullOrEmpty(s));
    }

    internal static class Cards
    {
        private static readonly Member<SpellGizmo, TMP_Text> SpellName = new Member<SpellGizmo, TMP_Text>("nameLabel");
        private static readonly Member<SpellGizmo, TMP_Text> SpellType = new Member<SpellGizmo, TMP_Text>("cardTypeLabel");
        private static readonly Member<SpellGizmo, SpellLevelBox> SpellLevel = new Member<SpellGizmo, SpellLevelBox>("levelBox");
        private static readonly Member<SpellLevelBox, GameObject[]> LevelGems = new Member<SpellLevelBox, GameObject[]>("levelGems");
        private static readonly Member<DiceSlotsBox, GameObject> EqualsSign = new Member<DiceSlotsBox, GameObject>("equalsSign");
        private static readonly Member<DiceSlotGizmo, TMP_Text> SlotLabel = new Member<DiceSlotGizmo, TMP_Text>("valueRestrictionLabel");
        private static readonly Member<ArtifactGizmo, TMP_Text> ArtifactStacks = new Member<ArtifactGizmo, TMP_Text>("stacksLabel");
        private static readonly Member<MiniMutatorGizmo, TMP_Text> MutatorStacks = new Member<MiniMutatorGizmo, TMP_Text>("stacksLabel");
        private static readonly Member<MiniMutatorGizmo, TooltipSupplier> MutatorTooltip = new Member<MiniMutatorGizmo, TooltipSupplier>("tooltipSupplier");
        private static readonly Member<PotionGizmo, TMP_Text> PotionUses = new Member<PotionGizmo, TMP_Text>("usesLabel");
        private static readonly Member<RitualGizmo, TMP_Text> RitualName = new Member<RitualGizmo, TMP_Text>("nameLabel");
        private static readonly Member<RuneGizmo, DiceSlotsBox> RuneSlots = new Member<RuneGizmo, DiceSlotsBox>("diceSlotsBox");
        private static readonly Member<BonusGizmo, TMP_Text> BonusNumber = new Member<BonusGizmo, TMP_Text>("number");
        private static readonly Member<BonusGizmo, Image> BonusIcon = new Member<BonusGizmo, Image>("icon");

        private static readonly Member<UpgradeBox, TMP_Text> BoxHeader = new Member<UpgradeBox, TMP_Text>("headerText");
        private static readonly Member<UpgradeBox, DiceSlotsBox> BoxSlots = new Member<UpgradeBox, DiceSlotsBox>("diceSlotsBox");
        private static readonly Member<UpgradeBox, GameObject> BoxTaken = new Member<UpgradeBox, GameObject>("upgradedOverlay");
        private static readonly Member<UpgradeBox, GameObject> BoxOff = new Member<UpgradeBox, GameObject>("disabledOverlay");
        private static readonly Member<UpgradeBox, List<UpgradeBoxShardSocket>> BoxShards = new Member<UpgradeBox, List<UpgradeBoxShardSocket>>("shardSockets");

        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        /// <summary>The cards drawn under this, outermost first. A card inside another is part of it.</summary>
        public static List<Card> Under(Component root)
        {
            var found = new List<Card>();
            foreach (var part in root.GetComponentsInChildren<MonoBehaviour>(false))
            {
                var card = Of(part);
                if (card == null || found.Exists(c => part.transform.IsChildOf(c.Gizmo.transform))) continue;
                found.Add(card);
            }
            return found;
        }

        public static Card Of(MonoBehaviour gizmo)
        {
            switch (gizmo)
            {
                case SpellGizmo spell: return Spell(spell);
                case ArtifactGizmo artifact: return Tipped(artifact, artifact.tooltipSupplier, () => Texts.Of(ArtifactStacks.Of(artifact)));
                case PotionGizmo potion:
                    return Tipped(potion, potion.tooltipSupplier, () => Texts.Of(PotionUses.Of(potion)) is string uses ? Count(uses) : null);
                case RitualGizmo ritual: return Ritual(ritual);
                case RuneGizmo rune: return Rune(rune);
                case MutatorGizmo mutator:
                    return new Card
                    {
                        Gizmo = mutator,
                        Short = () => new[]
                        {
                            Texts.Of(mutator.titleText),
                            Texts.Of(mutator.valueText) is string value ? S("item.value", value) : null,
                        },
                        Text = () => Texts.Of(mutator.descriptionText),
                        Details = () => Texts.TooltipsUnder(mutator),
                    };
                case MiniMutatorGizmo mini: return Tipped(mini, MutatorTooltip.Of(mini), () => Texts.Of(MutatorStacks.Of(mini)));
                case UpgradeBox box: return Upgrade(box);
                default: return null;
            }
        }

        /// <summary>The small card some tooltips draw in place of text. There is no gizmo to read until the mouse makes one, so it is
        /// worded from what that gizmo would be given.</summary>
        public static Passage Drawn(IEffectOwner owner)
        {
            var entry = owner is ItemData item ? (INamedEntry)item.ItemEntry : owner as INamedEntry;
            if (entry == null) return null;
            var facts = new List<string> { Speech.Clean(entry.NameLoc.Get()) };
            if (owner is SpellData spell)
            {
                facts.Add(Slots(spell.SlotSetup));
                if (!spell.HasUnlimitedUses) facts.Add(Count(spell.DefaultUses.ToString()));
            }
            return new Passage(Composer.Join(", ", facts), EffectDescriptions.GetDescription(owner, DescArgs.AllowSkipNames));
        }

        /// <summary>Only a picture on the screen, so its name and text are those of its tooltip.</summary>
        private static Card Tipped(Component gizmo, TooltipSupplier supplier, Func<string> extra)
        {
            // Read whether or not the tooltip is switched off for the moment: the game does that while a potion's menu is open.
            List<Passage> All() => supplier == null ? new List<Passage>() : Texts.Tooltips(supplier.GetTooltips()).ToList();
            return new Card
            {
                Gizmo = gizmo,
                Short = () => new[] { All().FirstOrDefault()?.Title, extra() },
                Text = () => All().FirstOrDefault()?.Body,
                Details = () => All().Skip(1),
            };
        }

        private static Card Spell(SpellGizmo spell) => new Card
        {
            Gizmo = spell,
            Short = () => new[] { SpellTitle(spell), Slots(spell.slotsBox), Uses(spell) },
            Text = () => Texts.Of(spell.descriptionLabel),
            Details = () => SpellDetails(spell),
        };

        public static string SpellTitle(SpellGizmo spell) => Texts.Of(SpellName.Of(spell));

        /// <summary>The bar isn't drawn for a spell without a limit.</summary>
        public static string Uses(SpellGizmo spell)
        {
            var bar = spell.usesBarGizmo;
            return bar == null || !bar.isActiveAndEnabled ? null : Texts.Of(bar.usesText) is string uses ? Count(uses) : null;
        }

        private static string Count(string uses) => uses == "1" ? S("item.use") : S("item.uses", uses);

        private static IEnumerable<Passage> SpellDetails(SpellGizmo spell)
        {
            // What the terms in its text mean, then how its parts work, then what kind of spell it is.
            foreach (var passage in Texts.Tooltips(spell.effectTooltip)) yield return passage;
            var facts = new List<string> { Texts.Of(SpellType.Of(spell)) };
            var gems = LevelGems.Of(SpellLevel.Of(spell));
            if (gems != null)
            {
                int lit = gems.Count(g => Texts.Shown(g));
                if (lit > 0) facts.Add(S("item.level", lit));
            }
            facts.AddRange(Bonuses(spell));
            foreach (var passage in Texts.TooltipsUnder(spell)) yield return passage;
            yield return new Passage(null, Composer.Join(". ", facts.Select(Speech.Clean)));
        }

        /// <summary>Little numbers beside a card, each with a picture of the status or buff it counts.</summary>
        public static IEnumerable<string> Bonuses(SpellGizmo spell)
        {
            if (spell.bonusGizmoBox == null) yield break;
            foreach (var bonus in spell.bonusGizmoBox.GetComponentsInChildren<BonusGizmo>(false))
            {
                var sprite = BonusIcon.Of(bonus)?.sprite;
                var name = sprite == null ? null : StatusNamed(sprite) ?? sprite.name;
                yield return Texts.Of(BonusNumber.Of(bonus)) + " " + name;
            }
        }

        private static string StatusNamed(Sprite icon)
        {
            foreach (var entry in Entries.LoadAll(alsoLoadExcluded: true))
                if (entry is StatusEffectEntry status && status.icon == icon) return status.nameLoc.Get();
            return null;
        }

        /// <summary>"needs 4 or more, any". The wording is the game's, from the slot's own tooltip.</summary>
        public static string Slots(DiceSlotsBox box)
        {
            if (box == null || !box.isActiveAndEnabled) return null;
            var slots = box.slotGizmos.Where(g => Texts.Shown(g) && g.slotEntry != null).Select(Slot).ToList();
            if (slots.Count == 0) return null;
            var text = S("item.slots", string.Join(", ", slots));
            return Texts.Shown(EqualsSign.Of(box)) ? text + ", " + S("item.slots-equal") : text;
        }

        /// <summary>For slots that are described and not drawn.</summary>
        public static string Slots(DiceSlotSetup setup)
        {
            if (setup == null || setup.Count == 0) return null;
            var text = S("item.slots", string.Join(", ", setup.slots.Select(s => s.isCountdown ? S("item.slot-total", s.fixedValue) : Short(s))));
            return setup.allSlotsMustBeEqual ? text + ", " + S("item.slots-equal") : text;
        }

        /// <summary>The sockets of a spell in a fight: what each still takes, or the die in it. Null when there is nothing left to fill, as
        /// while it is cast.</summary>
        public static string Sockets(Spell spell)
        {
            var needs = new List<string>();
            var facts = new List<string>();
            foreach (var slot in spell.GetDiceSlots().Where(s => s.slotGizmo != null && Texts.Shown(s.slotGizmo)))
            {
                if (slot.InsertedDice is Dice die && !die.isDestroyed && !slot.slotEntry.isCountdown) facts.Add(S("item.holds", Fighters.DieText(die)));
                else if (!slot.slotEntry.isCountdown) needs.Add(Short(slot.slotEntry));
                else if (slot.countdownLeft > 0 && slot.countdownLeft == slot.countdownMaxOnReset) needs.Add(S("item.slot-total", slot.countdownLeft));
                else if (slot.countdownLeft > 0) facts.Add(S("item.slot-left", slot.countdownLeft, slot.countdownMaxOnReset));
            }
            if (needs.Count > 0) facts.Add(S("item.slots", string.Join(", ", needs)));
            if (needs.Count > 0 && Texts.Shown(EqualsSign.Of(spell.Gizmo.slotsBox))) facts.Add(S("item.slots-equal"));
            return facts.Count == 0 ? null : string.Join(", ", facts);
        }

        /// <summary>What a spell still wants once this die is in it. Null when the die completes it. The game counts the die in only after
        /// its flight, so this is the game's own forecast of the drop.</summary>
        public static string LeftAfter(Spell spell, Dice dice, SlotDropResult drop)
        {
            var facts = new List<string>();
            if (drop.droppedSlot.slotEntry.isCountdown && !drop.isChargedOnDrop)
                facts.Add(S("item.slot-left", drop.droppedSlot.countdownLeft - dice.BoostedResult, drop.droppedSlot.countdownMaxOnReset));
            var rest = spell.GetDiceSlots().Where(s => s != drop.droppedSlot && !s.IsCharged())
                .Select(s => s.slotEntry.isCountdown ? S("item.slot-total", s.countdownLeft) : Short(s.slotEntry)).ToList();
            if (rest.Count > 0) facts.Add(S("die.still-needs", string.Join(", ", rest)));
            return facts.Count == 0 ? null : string.Join(", ", facts);
        }

        public static string Slot(DiceSlotGizmo slot)
        {
            if (slot.slotEntry.isCountdown)
            {
                // The label is the number left to fill, drawn between stars.
                var left = (Texts.Of(SlotLabel.Of(slot)) ?? "").Replace("*", "");
                return S("item.slot-total", Speech.Clean(left));
            }
            return Short(slot.slotEntry);
        }

        /// <summary>The slot's label is a number, a range, a word or a picture of a die, so it is worded from the same values.</summary>
        private static string Short(SlotEntry slot)
        {
            var words = AbstractDataTable<LocTable>.I.uiCommon;
            if (slot.evenOddRestriction == EvenOddRestriction.EvenOnly) return words.even.Get().ToLower();
            if (slot.evenOddRestriction == EvenOddRestriction.OddOnly) return words.odd.Get().ToLower();
            if (slot.minValue == -1 && slot.maxValue == -1) return S("slot.any");
            if (slot.minValue == slot.maxValue) return slot.minValue.ToString();
            if (slot.maxValue == -1) return S("slot.min", slot.minValue);
            if (slot.minValue == -1) return S("slot.max", slot.maxValue);
            return S("slot.range", slot.minValue, slot.maxValue);
        }

        private static Card Ritual(RitualGizmo ritual) => new Card
        {
            Gizmo = ritual,
            Short = () => new[]
            {
                Texts.Of(RitualName.Of(ritual)) ?? Texts.Tooltips(ritual.tooltipSupplier).FirstOrDefault()?.Title,
            },
            Text = () => Texts.Of(ritual.descriptionLabel),
            Details = () => Texts.TooltipsUnder(ritual),
        };

        private static Card Upgrade(UpgradeBox box) => new Card
        {
            Gizmo = box,
            Short = () =>
            {
                bool taken = Texts.Shown(BoxTaken.Of(box));
                int shards = BoxShards.Of(box)?.Count(s => Texts.Shown(s)) ?? 0;
                return new[]
                {
                    S("item.upgrade", Speech.Clean(Texts.Of(BoxHeader.Of(box)))).Trim(),
                    Texts.Of(box.upgradeText),
                    Slots(BoxSlots.Of(box)),
                    taken ? S("item.upgraded") : Texts.Shown(BoxOff.Of(box)) ? S("control.unavailable")
                        : shards == 1 ? S("item.shard") : shards > 1 ? S("item.shards", shards) : null,
                };
            },
            Text = () => null,
            Details = () => Texts.TooltipsUnder(box),
        };

        private static Card Rune(RuneGizmo rune) => new Card
        {
            Gizmo = rune,
            Short = () => new[] { Texts.Of(rune.nameLabel), Slots(RuneSlots.Of(rune)) },
            Text = () => Texts.Of(rune.descriptionLabel),
            Details = () => Texts.TooltipsUnder(rune),
        };
    }
}
