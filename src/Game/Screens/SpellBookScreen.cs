using System;
using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using Wiz;
using Wiz.Rituals;
using Wiz.UI;
using Wiz.UI.Draggables;
using Wiz.Utility;
using Wiz.WorldMap.Utils;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>The spell book: the equipped spells in a row, the inventory in a row under it, then rituals and the rest. Enter on a spell
    /// opens a menu of what can be done with it. The game shows upgrades only while the mouse drags a shard, which no key can hold.</summary>
    internal sealed class SpellBookScreen : Screen
    {
        private readonly SpellBookPopup _book;
        private BookGizmo _carried;

        public SpellBookScreen(SpellBookPopup book) { _book = book; }

        public override object Key => _book;
        public override string Name => "SpellBook";

        /// <summary>A bought upgrade is on the card only when its animation is over, and the game takes no input before that.</summary>
        public override bool Ready => Session?.sessionInput == null || !_bought || !(_bought = !Session.sessionInput.AllowSoftInput());
        private bool _bought;
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);
        private static GameSession Session => GameSessionManager.Session;
        private static bool Locked => Session.Combat != null;
        private bool Selling => _book.Controls != null && _book.Controls.IsSelling;

        public override IEnumerable<string> Heading() { yield return S("book.name"); }

        public override void Build(GraphBuilder b)
        {
            if (Session == null || _book.SubPanels == null) return;
            RunPanels.Over(b);
            b.JoinStops("run", "spells", "inventory", "rituals", "actions");
            Row(b, "spells", "region.equipped", _book.SpellsPanel.activeSpellSlots, SpellSlot);
            Row(b, "inventory", "region.inventory", _book.SpellsPanel.inventorySpellSlots, SpellSlot);
            if (_book.RitualsPanel.gizmos.Count > 0) Row(b, "rituals", "region.rituals", _book.RitualsPanel.slots, RitualSlot);
            if (_book.SpellsPanel.activeSpellSlots.Count > 0) b.SetStart(ControlId.ForObject(_book.SpellsPanel.activeSpellSlots[0]));

            b.BeginStop("actions").PushContext(S("book.name"), positions: false).StartRow();
            b.AddItem(ControlId.Structural("shards"), new Item(() => S("panel.shards")).Live(() => Session.state.Shards.ToString())
                .Then(() => Texts.TooltipsUnder(_book.ShardsPanel).FirstOrDefault()?.Body)
                .Details(() => Texts.TooltipsUnder(_book.ShardsPanel)).Unplaced());
            if (_book.closeButton != null && _book.closeButton.isActiveAndEnabled)
                b.AddItem(ControlId.ForObject(_book.closeButton), new Item(() => S("control.close")).Unplaced().Press(() => Act.Click(_book.closeButton)));
            b.EndRow();
            b.PopContext();
        }

        private static void Row<T>(GraphBuilder b, string stop, string title, List<T> slots, Func<T, Item> item) where T : BookSlotGizmo
        {
            if (slots.Count == 0) return;
            b.BeginStop(stop).PushContext(S(title), positions: false).StartRow();
            foreach (var slot in slots) b.AddItem(ControlId.ForObject(slot), item(slot));
            b.EndRow();
            b.PopContext();
        }

        private Item RitualSlot(RitualSlotGizmo slot) => Slot(slot, slot.slotIndex, () => slot.HeldGizmo == null ? null : Cards.Of(slot.HeldGizmo.RitualGizmo));

        private Item SpellSlot(SpellSlotGizmo slot)
        {
            if (slot.isLocked)
            {
                bool next = slot.state.slotIndex == Session.state.Wizard.spellBookSlots && Session.state.Shards > 0 && !Locked;
                return new Item(() => S("book.slot", slot.state.slotIndex + 1)).Unplaced().With(() => S("book.locked"))
                    .With(() => next ? Cost(Eco.GetUpgradeSpellbookSlotsCost(Session, Session.state.Wizard.spellBookSlots)) : null)
                    .Press(() =>
                    {
                        // With a spell in hand Enter means to put it down, not to buy the slot.
                        if (next && _carried == null) Buy(slot.upgradeBox, ControlId.ForObject(slot), "book.unlocked");
                        else Speech.Notice("book.locked");
                    });
            }
            var line = Slot(slot, slot.state.slotIndex, () => slot.HeldGizmo == null ? null : Cards.Of(slot.HeldGizmo.SpellGizmo));
            var spell = slot.HeldGizmo == null ? null : slot.HeldGizmo.Data;
            if (spell != null && Session.state.Shards > 0 && !Locked) line.With(() => S(Upgrades(spell)));
            return line;
        }

        private static string Upgrades(SpellData spell) =>
            !spell.Entry.HasUpgrades ? "book.no-upgrades" : spell.IsFullyUpgraded ? "book.full" : "book.upgrades";

        private Item Slot(BookSlotGizmo slot, int index, Func<Card> card) => new Item(() => Cards.Numbered(index + 1, card()?.Name ?? S("book.empty")))
            .Live(() => _carried != null && slot.Held == _carried ? S("die.held") : null)
            .Text(() => card()?.Text())
            .With(() => card() is Card c ? Composer.Join(". ", c.Needs().Select(Speech.Clean)) : null)
            .Sentences().Unplaced()
            .Details(() => card()?.Details() ?? new List<Passage>())
            .Press(() => Press(slot));

        /// <summary>The boxes are switched off outside the game's shard dragging, so their words are read without asking if they are drawn.</summary>
        private Item Upgrade(SpellData spell, Augment augment, UpgradeBox box, ControlId row) => new Item(() => S("item.upgrade", "").Trim())
            .With(() => box.upgradeText.text)
            .With(() => augment.stages[0].overrideSlots ? Cards.Slots(augment.stages[0].diceSlots) : null)
            .With(() => augment.MaxLevel > 1 ? S("sign.of", spell.GetAugmentLevel(augment) + 1, augment.MaxLevel) : null)
            .With(() => Cost(augment.shardCost))
            .Text(() => Upgraded(spell, augment))
            .With(() => box.button.interactable ? null : S("book.no-shards"))
            .Sentences().Unplaced()
            .Press(() =>
            {
                if (!Buy(box, row, "book.upgraded")) return;
                SpellMenu.Close();
                Host.ReadUnder();
            });

        /// <summary>The spell as it would be, which the game shows on the card while a shard is held over the box.</summary>
        private static string Upgraded(SpellData spell, Augment augment)
        {
            var copy = new SpellData(spell);
            copy.SetAugmentLevel(augment, spell.GetAugmentLevel(augment) + 1);
            return EffectDescriptions.GetDescription(copy, DescArgs.AllowSkipNames);
        }

        private static string Cost(int shards) => shards == 1 ? S("item.shard") : S("item.shards", shards);

        /// <summary>What disenchanting it gives, as the game writes it on the card while its own disenchanting is on.</summary>
        private static string Sale(BookGizmo held)
        {
            if (held is BookRitualGizmo ritual) return Texts.Brackets("+" + Eco.GetRitualSellValue(ritual.Data) + "[gold]");
            var spell = ((BookSpellGizmo)held).Data;
            int shards = Eco.GetDisassembleShardValue(spell);
            return Texts.Brackets("+" + Eco.GetSpellSellValue(spell) + "[gold]" + (shards > 0 ? " +" + shards + "[shard]" : ""));
        }

        private static bool Busy()
        {
            if (Session.sessionInput.AllowSoftInput()) return false;
            Speech.Notice("busy");
            return true;
        }

        private bool Buy(UpgradeBox box, ControlId row, string done)
        {
            if (Busy()) return false;
            if (!box.button.interactable)
            {
                Speech.Notice("book.no-shards");
                return false;
            }
            Plugin.Log.LogInfo("[act] upgrade " + Speech.Clean(box.upgradeText.text));
            box.clicked?.Invoke();
            _bought = true;
            Speech.Notice(done);
            Host.ReadSoon(row);
            return true;
        }

        // ---- the menu of a spell ----

        private void Menu(BookSlotGizmo slot)
        {
            var held = slot.Held;
            SpellMenu.Show(_book, () => held != null && slot.Held == held, b =>
            {
                b.AddItem(ControlId.Structural("move"), new Item(() => S("book.move")).Unplaced().Press(() => PickUp(held)));
                if (held is BookSpellGizmo spell) UpgradeItems(b, spell, ControlId.ForObject(slot));
                b.AddItem(ControlId.Structural("disenchant"), new Item(() => S("book.disenchant")).With(() => Sale(held)).Unplaced().Press(() => Disenchant(held)));
            });
        }

        /// <summary>Those the player has no shards for are there too, as the game's full card shows them at any time.</summary>
        private void UpgradeItems(GraphBuilder b, BookSpellGizmo held, ControlId row)
        {
            var spell = held.Data;
            if (!spell.Entry.HasUpgrades || spell.IsFullyUpgraded)
            {
                b.AddItem(ControlId.Structural("no upgrades"), new Item(() => S(Upgrades(spell))).Unplaced());
                return;
            }
            var boxes = held.augmentUpgradingGizmo.upgradeBoxes;
            for (int i = 0; i < spell.Entry.Augments.Count && i < boxes.Count; i++)
            {
                var augment = spell.Entry.Augments[i];
                if (spell.GetAugmentLevel(augment) < augment.MaxLevel) b.AddItem(ControlId.ForObject(boxes[i]), Upgrade(spell, augment, boxes[i], row));
            }
        }

        private void PickUp(BookGizmo held)
        {
            if (Busy()) return;
            if (!Drag(held).CanBeDragged)
            {
                Speech.Notice("book.cannot-move");
                return;
            }
            _carried = held;
            SpellMenu.Close();
            Speech.Notice("book.carrying", NameOf(held));
        }

        /// <summary>The game's own step for a click on a spell while its disenchanting is on. Its button for that is not in the book, as this
        /// does the same for one spell and names the price first.</summary>
        private void Disenchant(BookGizmo held)
        {
            if (Busy()) return;
            Plugin.Log.LogInfo("[act] disenchant " + NameOf(held));
            SpellMenu.Close();
            ShopHelper.DisenchantBookGizmo(held, Session);
        }

        private void Press(BookSlotGizmo slot)
        {
            if (Locked)
            {
                Speech.Notice("book.now-in-fight");
                return;
            }
            if (Busy()) return;
            if (_carried == null)
            {
                if (slot.Held == null) Speech.Notice("nothing.here");
                else Menu(slot);
                return;
            }
            if (slot.Held == _carried)
            {
                Back();
                return;
            }
            Move(slot);
        }

        private void Move(BookSlotGizmo slot)
        {
            var moving = _carried;
            var drag = Drag(moving);
            if (!drag.CanBeDragged)
            {
                Speech.Notice("book.cannot-move");
                return;
            }
            Plugin.Log.LogInfo("[act] move " + NameOf(moving));
            drag.dragStarted?.Invoke();
            drag.dragReleased?.Invoke();
            drag.TryDropInto(slot.drop);
            drag.dragEnded?.Invoke();
            if (slot.Held == moving)
            {
                _carried = null;
                Speech.Notice("book.placed", NameOf(moving));
            }
            else Speech.Notice("book.refused");
        }

        private static DraggableGizmo Drag(BookGizmo held) => held is BookRitualGizmo ritual ? ritual.draggable : ((BookSpellGizmo)held).draggable;

        private static string NameOf(BookGizmo held) => Speech.Clean(held.ItemData.ItemEntry.NameLoc.Get());

        public override bool Back()
        {
            if (_carried != null)
            {
                Speech.Notice("book.put-down", NameOf(_carried));
                _carried = null;
                return true;
            }
            if (Selling)
            {
                Act.Click(_book.sellButton);
                Speech.Notice("book.disenchant-off");
                return true;
            }
            return _book.closeButton != null && Act.Click(_book.closeButton);
        }

        public override void Left() => _carried = null;
    }
}
