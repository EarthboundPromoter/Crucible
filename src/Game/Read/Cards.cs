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
    /// <summary>One of the game's item cards, read from what is drawn on it, in the order it is said.</summary>
    internal sealed class Card
    {
        private static readonly string[] Nothing = new string[0];

        public Component Gizmo;
        public Func<string> Title;
        public Func<IEnumerable<string>> Facts = () => Nothing;     // its number, level or price
        public Func<string> Text = () => null;                      // what it does
        public Func<IEnumerable<string>> Needs = () => Nothing;     // the dice it takes, then its charges
        public Func<IEnumerable<Passage>> Details = () => new Passage[0];
        public string Name => Title();
        public IEnumerable<string> Short => new[] { Title() }.Concat(Facts()).Where(s => !string.IsNullOrEmpty(s));
    }

    internal static class Cards
    {
        private static readonly Member<SpellGizmo, TMP_Text> SpellName = new Member<SpellGizmo, TMP_Text>("nameLabel");
        private static readonly Member<SpellGizmo, TMP_Text> SpellType = new Member<SpellGizmo, TMP_Text>("cardTypeLabel");
        private static readonly Member<SpellGizmo, SpellLevelBox> SpellLevel = new Member<SpellGizmo, SpellLevelBox>("levelBox");
        private static readonly Member<SpellGizmo, TooltipSupplier> SpellRarity = new Member<SpellGizmo, TooltipSupplier>("rarityTooltip");
        private static readonly Member<SpellLevelBox, GameObject[]> LevelGems = new Member<SpellLevelBox, GameObject[]>("levelGems");
        private static readonly Member<DiceSlotsBox, GameObject> EqualsSign = new Member<DiceSlotsBox, GameObject>("equalsSign");
        private static readonly Member<DiceSlotGizmo, TMP_Text> SlotLabel = new Member<DiceSlotGizmo, TMP_Text>("valueRestrictionLabel");
        private static readonly Member<ArtifactGizmo, TMP_Text> ArtifactStacks = new Member<ArtifactGizmo, TMP_Text>("stacksLabel");
        private static readonly Member<MiniMutatorGizmo, TMP_Text> MutatorStacks = new Member<MiniMutatorGizmo, TMP_Text>("stacksLabel");
        private static readonly Member<MiniMutatorGizmo, TooltipSupplier> MutatorTooltip = new Member<MiniMutatorGizmo, TooltipSupplier>("tooltipSupplier");
        private static readonly Member<PotionGizmo, TMP_Text> PotionUses = new Member<PotionGizmo, TMP_Text>("usesLabel");
        private static readonly Member<RitualGizmo, TMP_Text> RitualName = new Member<RitualGizmo, TMP_Text>("nameLabel");
        private static readonly Member<RuneGizmo, DiceSlotsBox> RuneSlots = new Member<RuneGizmo, DiceSlotsBox>("diceSlotsBox");
        private static readonly Member<UsesBarGizmo, bool> Unrestorable = new Member<UsesBarGizmo, bool>("_previousUnrestorable");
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
                    return Tipped(potion, potion.tooltipSupplier, () => Texts.Of(PotionUses.Of(potion)) is string uses ? uses == "1" ? S("item.use") : S("item.uses", uses) : null);
                case RitualGizmo ritual: return Ritual(ritual);
                case RuneGizmo rune: return Rune(rune);
                case MutatorGizmo mutator:
                    return new Card
                    {
                        Gizmo = mutator,
                        Title = () => Texts.Of(mutator.titleText),
                        Facts = () => new[] { Texts.Of(mutator.valueText) is string value ? S("item.value", value) : null },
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
            var text = EffectDescriptions.GetDescription(owner, DescArgs.AllowSkipNames);
            var after = owner is SpellData spell ? new[] { Slots(spell.SlotSetup), Uses(spell) } : new string[0];
            return new Passage(entry.NameLoc.Get(), Composer.Join("\n", new[] { text }.Concat(after)));
        }

        /// <summary>Only a picture on the screen, so its name and text are those of its tooltip.</summary>
        private static Card Tipped(Component gizmo, TooltipSupplier supplier, Func<string> extra)
        {
            // Read whether or not the tooltip is switched off for the moment: the game does that while a potion's menu is open.
            List<Passage> All() => supplier == null ? new List<Passage>() : Texts.Tooltips(supplier.GetTooltips()).ToList();
            return new Card
            {
                Gizmo = gizmo,
                Title = () => All().FirstOrDefault()?.Title,
                Facts = () => new[] { extra() },
                Text = () => All().FirstOrDefault()?.Body,
                Details = () => All().Skip(1),
            };
        }

        private static Card Spell(SpellGizmo spell) => new Card
        {
            Gizmo = spell,
            Title = () => SpellTitle(spell),
            Text = () => Texts.Of(spell.descriptionLabel),
            Needs = () => new[] { Slots(spell.slotsBox), Uses(spell) },
            Details = () => SpellDetails(spell),
        };

        public static string Numbered(int number, string name) => S("spell.numbered", number, Speech.Clean(name));

        /// <summary>A spell that isn't drawn now, from what a card of it would be given.</summary>
        public static Item Undrawn(SpellData spell, int number) => new Item(() => Numbered(number, spell.Entry.NameLoc.Get()))
            .Text(() => EffectDescriptions.GetDescription(spell, DescArgs.AllowSkipNames))
            .With(() => Slots(spell.SlotSetup)).With(() => Uses(spell)).Sentences();

        public static string SpellTitle(SpellGizmo spell) => Texts.Of(SpellName.Of(spell));

        /// <summary>"2 of 3 charges". The bar isn't drawn for a spell without a limit.</summary>
        public static string Uses(SpellGizmo spell)
        {
            var bar = spell.usesBarGizmo;
            if (bar == null || !bar.isActiveAndEnabled) return null;
            var uses = Texts.Of(bar.usesText)?.Split('/');
            return uses == null ? null : uses.Length == 2 ? Charges(uses[0], uses[1], Unrestorable.Of(bar)) : uses[0];
        }

        public static string Uses(SpellData spell) => spell.HasUnlimitedUses || spell.DefaultUses < 1 ? null
            : Charges(spell.DefaultUses.ToString(), spell.DefaultUses.ToString(), spell.IsUnrestorable);

        private static string Charges(string left, string most, bool unrestorable)
        {
            var text = S(most == "1" ? "item.charge" : "item.charges", S("sign.of", left, most));
            return unrestorable ? text + ", " + S("item.unrestorable") : text;
        }

        private static IEnumerable<Passage> SpellDetails(SpellGizmo spell)
        {
            // What the terms in its text mean, then how its parts work, then what kind of spell it is.
            foreach (var passage in Texts.Tooltips(spell.effectTooltip)) yield return passage;
            // The game shows the rarity as the colour of the name, and as the title of a tooltip that says no more than that it is the rarity.
            var tips = SpellRarity.Of(spell)?.GetTooltips();
            var rarity = tips == null ? null : Texts.Tooltips(tips).FirstOrDefault()?.Title;
            var facts = new List<string> { Texts.Of(SpellType.Of(spell)), rarity };
            var gems = LevelGems.Of(SpellLevel.Of(spell));
            if (gems != null)
            {
                int lit = gems.Count(g => Texts.Shown(g));
                if (lit > 0) facts.Add(S("item.level", lit));
            }
            facts.AddRange(Bonuses(spell));
            foreach (var passage in Texts.TooltipsUnder(spell))
                if (rarity == null || passage.Title != rarity) yield return passage;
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

        // ---- the dice a spell takes ----

        private static string Tell(IEnumerable<Slot> slots, bool equal, int total)
        {
            var words = AbstractDataTable<LocTable>.I.uiCommon;
            return new SlotWording(Plugin.Strings, words.even.Get().ToLower(), words.odd.Get().ToLower()).Tell(slots, equal, total, Settings.CountdownMax);
        }

        private static Slot Empty(SlotEntry slot) => new Slot
        {
            IsCountdown = slot.isCountdown, Left = slot.fixedValue, Full = slot.fixedValue, Min = slot.minValue, Max = slot.maxValue,
            Parity = slot.evenOddRestriction == EvenOddRestriction.EvenOnly ? Parity.Even : slot.evenOddRestriction == EvenOddRestriction.OddOnly ? Parity.Odd : Parity.Any,
        };

        /// <summary>The sockets drawn on a card.</summary>
        public static string Slots(DiceSlotsBox box)
        {
            if (box == null || !box.isActiveAndEnabled) return null;
            return Tell(box.slotGizmos.Where(g => Texts.Shown(g) && g.slotEntry != null).Select(Drawn), Texts.Shown(EqualsSign.Of(box)), 0);
        }

        private static Slot Drawn(DiceSlotGizmo gizmo)
        {
            var slot = Empty(gizmo.slotEntry);
            // The label is the number left to fill, drawn between stars.
            if (slot.IsCountdown && int.TryParse(Speech.Clean((Texts.Of(SlotLabel.Of(gizmo)) ?? "").Replace("*", "")), out int left)) slot.Left = left;
            return slot;
        }

        /// <summary>For slots that are described and not drawn.</summary>
        public static string Slots(DiceSlotSetup setup) => setup == null ? null : Tell(setup.slots.Select(Empty), setup.allSlotsMustBeEqual, setup.mustEqualValue);

        /// <summary>What a spell in a fight has and still needs. Null when there is nothing left to fill, as while it is cast.</summary>
        public static string Sockets(Spell spell) => Sockets(spell, null, null);

        /// <summary>What a spell still needs once this die is in it. Null when the die completes it. The game counts the die in only after
        /// its flight, so this is the game's own forecast of the drop.</summary>
        public static string LeftAfter(Spell spell, Dice dice, SlotDropResult drop) => drop.isChargedOnDrop ? null : Sockets(spell, dice, drop.droppedSlot);

        private static string Sockets(Spell spell, Dice coming, DiceSlot into)
        {
            var drawn = spell.GetDiceSlots().Where(s => s.slotGizmo != null && Texts.Shown(s.slotGizmo)).ToList();
            var slots = drawn.Select(s =>
            {
                var slot = Empty(s.slotEntry);
                var die = s == into ? coming : s.InsertedDice;
                if (slot.IsCountdown)
                {
                    slot.Left = s.countdownLeft - (s == into ? coming.BoostedResult : 0);
                    slot.Full = s.countdownMaxOnReset;
                }
                else if (die != null && !die.isDestroyed)
                {
                    slot.Holds = Fighters.DieText(die);
                    slot.Value = die.lastResult;
                }
                return slot;
            });
            // A broken spell takes one die to mend it, whatever it needs otherwise.
            var setup = drawn.Exists(s => s.isBroken) ? null : spell.SlotSetup;
            return Tell(slots, setup != null && setup.allSlotsMustBeEqual, setup == null ? 0 : setup.mustEqualValue);
        }

        private static Card Ritual(RitualGizmo ritual) => new Card
        {
            Gizmo = ritual,
            Title = () => Texts.Of(RitualName.Of(ritual)) ?? Texts.Tooltips(ritual.tooltipSupplier).FirstOrDefault()?.Title,
            Text = () => Texts.Of(ritual.descriptionLabel),
            Details = () => Texts.TooltipsUnder(ritual),
        };

        private static Card Upgrade(UpgradeBox box) => new Card
        {
            Gizmo = box,
            Title = () => S("item.upgrade", Speech.Clean(Texts.Of(BoxHeader.Of(box)))).Trim(),
            Facts = () =>
            {
                int shards = BoxShards.Of(box)?.Count(s => Texts.Shown(s)) ?? 0;
                return new[]
                {
                    Texts.Shown(BoxTaken.Of(box)) ? S("item.upgraded") : Texts.Shown(BoxOff.Of(box)) ? S("control.unavailable")
                        : shards == 1 ? S("item.shard") : shards > 1 ? S("item.shards", shards) : null,
                };
            },
            Text = () => Texts.Of(box.upgradeText),
            Needs = () => new[] { Slots(BoxSlots.Of(box)) },
            Details = () => Texts.TooltipsUnder(box),
        };

        private static Card Rune(RuneGizmo rune) => new Card
        {
            Gizmo = rune,
            Title = () => Texts.Of(rune.nameLabel),
            Text = () => Texts.Of(rune.descriptionLabel),
            Needs = () => new[] { Slots(RuneSlots.Of(rune)) },
            Details = () => Texts.TooltipsUnder(rune),
        };
    }
}
