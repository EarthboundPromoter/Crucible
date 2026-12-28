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
    /// <summary>The spell book. A spell is picked up with one press and put down with another, and each spell's upgrades lie to its right
    /// for as long as there are shards to spend. The game shows them only while the mouse drags a shard, which no key can hold.</summary>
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
            b.BeginStop("spells").PushContext(S("region.spells"));
            foreach (var slot in _book.SpellsPanel.activeSpellSlots) SpellRow(b, slot);
            b.PopContext();
            b.BeginStop("inventory").PushContext(S("region.inventory"));
            foreach (var slot in _book.SpellsPanel.inventorySpellSlots) SpellRow(b, slot);
            b.PopContext();
            if (_book.RitualsPanel.gizmos.Count > 0)
            {
                b.BeginStop("rituals").PushContext(S("region.rituals"));
                foreach (var one in _book.RitualsPanel.slots)
                {
                    var slot = one;
                    b.AddItem(ControlId.ForObject(slot), Slot(slot, slot.slotIndex, () => slot.HeldGizmo == null ? null : Cards.Of(slot.HeldGizmo.RitualGizmo)));
                }
                b.PopContext();
            }

            b.BeginStop("actions").PushContext(S("book.name"), positions: false);
            b.AddItem(ControlId.Structural("shards"), new Item(() => S("panel.shards")).Live(() => Session.state.Shards.ToString())
                .Then(() => Texts.TooltipsUnder(_book.ShardsPanel).FirstOrDefault()?.Body)
                .Details(() => Texts.TooltipsUnder(_book.ShardsPanel)));
            var sell = _book.sellButton;
            if (sell != null && sell.isActiveAndEnabled)
                b.AddItem(ControlId.ForObject(sell), Reader.Control(sell, sell.transform).Live(() => S(Selling ? "control.on" : "control.off")).Press(Sell));
            if (_book.closeButton != null && _book.closeButton.isActiveAndEnabled)
                b.AddItem(ControlId.ForObject(_book.closeButton), new Item(() => S("control.close")).Press(() => Act.Click(_book.closeButton)));
            b.PopContext();
            RunPanels.Over(b);
        }

        private void SpellRow(GraphBuilder b, SpellSlotGizmo slot)
        {
            var id = ControlId.ForObject(slot);
            if (slot.isLocked)
            {
                bool next = slot.state.slotIndex == Session.state.Wizard.spellBookSlots && Session.state.Shards > 0 && !Locked;
                b.AddItem(id, new Item(() => S("book.slot", slot.state.slotIndex + 1)).Unplaced().With(() => S("book.locked"))
                    .With(() => next ? Cost(Eco.GetUpgradeSpellbookSlotsCost(Session, Session.state.Wizard.spellBookSlots)) : null)
                    .Press(() => { if (next) Buy(slot.upgradeBox, id, "book.unlocked"); else Speech.Notice("book.locked"); }));
                return;
            }

            var line = Slot(slot, slot.state.slotIndex, () => slot.HeldGizmo == null ? null : Cards.Of(slot.HeldGizmo.SpellGizmo));
            var held = slot.HeldGizmo;
            var spell = held == null ? null : held.Data;
            if (spell != null && Session.state.Shards > 0 && !Locked && !Selling)
                line.With(() => S(!spell.Entry.HasUpgrades ? "book.no-upgrades" : spell.IsFullyUpgraded ? "book.full" : "book.upgrades"));
            if (spell == null || Session.state.Shards == 0 || Locked || Selling || !spell.Entry.HasUpgrades || spell.IsFullyUpgraded)
            {
                b.AddItem(id, line);
                return;
            }
            b.StartRow();
            b.AddItem(id, line);
            for (int i = 0; i < spell.Entry.Augments.Count && i < held.augmentUpgradingGizmo.upgradeBoxes.Count; i++)
            {
                var augment = spell.Entry.Augments[i];
                var box = held.augmentUpgradingGizmo.upgradeBoxes[i];
                if (spell.GetAugmentLevel(augment) >= augment.MaxLevel) continue;
                b.AddItem(ControlId.ForObject(box), Upgrade(spell, augment, box, id));
            }
            b.EndRow();
        }

        private Item Slot(BookSlotGizmo slot, int index, Func<Card> card) => new Item(() => Cards.Numbered(index + 1, card()?.Name ?? S("book.empty")))
            .With(() => Selling && slot.Held != null ? Sale(slot.Held) : null)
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
            .Sentences()
            .Press(() => Buy(box, row, "book.upgraded"));

        /// <summary>The spell as it would be, which the game shows on the card while a shard is held over the box.</summary>
        private static string Upgraded(SpellData spell, Augment augment)
        {
            var copy = new SpellData(spell);
            copy.SetAugmentLevel(augment, spell.GetAugmentLevel(augment) + 1);
            return EffectDescriptions.GetDescription(copy, DescArgs.AllowSkipNames);
        }

        private static string Cost(int shards) => shards == 1 ? S("item.shard") : S("item.shards", shards);

        private static string Sale(BookGizmo held) =>
            held is BookSpellGizmo spell ? Texts.Of(spell.sellText) : held is BookRitualGizmo ritual ? Texts.Of(ritual.sellText) : null;

        private static bool Busy()
        {
            if (Session.sessionInput.AllowSoftInput()) return false;
            Speech.Notice("busy");
            return true;
        }

        private void Buy(UpgradeBox box, ControlId row, string done)
        {
            if (Busy()) return;
            if (!box.button.interactable)
            {
                Speech.Notice("book.no-shards");
                return;
            }
            Plugin.Log.LogInfo("[act] upgrade " + Speech.Clean(box.upgradeText.text));
            box.clicked?.Invoke();
            _bought = true;
            Speech.Notice(done);
            Host.ReadSoon(row);
        }

        private void Sell()
        {
            if (Locked)
            {
                Speech.Notice("book.now-in-fight");
                return;
            }
            _carried = null;
            Act.Click(_book.sellButton);
            if (Selling) Speech.Notice("book.disenchant-on");
        }

        private void Press(BookSlotGizmo slot)
        {
            if (Locked)
            {
                Speech.Notice("book.now-in-fight");
                return;
            }
            if (Busy()) return;
            if (Selling)
            {
                if (slot.Held == null) return;
                Plugin.Log.LogInfo("[act] disenchant " + NameOf(slot.Held));
                ShopHelper.DisenchantBookGizmo(slot.Held, Session);
                return;
            }
            if (_carried == null)
            {
                if (slot.Held == null)
                {
                    Speech.Notice("nothing.here");
                    return;
                }
                if (!Drag(slot.Held).CanBeDragged)
                {
                    Speech.Notice("book.cannot-move");
                    return;
                }
                _carried = slot.Held;
                Speech.Notice("book.carrying", NameOf(_carried));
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
