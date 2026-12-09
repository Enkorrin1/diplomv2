using System.Collections.Generic;
using Game.Items;
using NUnit.Framework;

namespace Game.Tests
{
    public class ItemRulesTests
    {
        const int Columns = 4, Rows = 2;

        static ItemRecord Item(ulong id, int kind, bool large, int width = 1, int depth = 1, int stack = 1, ItemSlot? slot = null) =>
            new() { id = id, kind = kind, large = large, width = width, depth = depth, stack = stack, slot = slot ?? ItemSlot.World };

        static void Apply(List<ItemRecord> all, int index, ItemSlot slot)
        {
            var item = all[index];
            item.slot = slot;
            all[index] = item;
        }

        [Test]
        public void SameItem_CannotBeTakenTwice()
        {
            var all = new List<ItemRecord> { Item(1, 1, true) };
            Assert.IsTrue(ItemRules.TryTake(all, all[0], 0, out var slot));
            Apply(all, 0, slot);
            Assert.IsFalse(ItemRules.TryTake(all, all[0], 1, out _));
        }

        [Test]
        public void OnlyOneLargeItemInHands()
        {
            var all = new List<ItemRecord> { Item(1, 1, true, slot: ItemSlot.Hands(0)), Item(2, 1, true) };
            Assert.IsFalse(ItemRules.TryTake(all, all[1], 0, out _));
            Assert.IsTrue(ItemRules.TryTake(all, all[1], 1, out _));
        }

        [Test]
        public void SmallItems_FillFourPockets()
        {
            var all = new List<ItemRecord>();
            for (ulong i = 0; i < 5; i++) all.Add(Item(i + 1, 2, false));

            for (int i = 0; i < ItemRules.Pockets; i++)
            {
                Assert.IsTrue(ItemRules.TryTake(all, all[i], 0, out var slot));
                Assert.AreEqual(i, slot.index);
                Apply(all, i, slot);
            }
            Assert.IsFalse(ItemRules.TryTake(all, all[4], 0, out _));
        }

        [Test]
        public void Stow_RequiresOwnership()
        {
            var all = new List<ItemRecord> { Item(1, 1, true, slot: ItemSlot.Hands(0)) };
            Assert.IsFalse(ItemRules.TryStow(all, all[0], 1, Columns, Rows, out _));
            Assert.IsTrue(ItemRules.TryStow(all, all[0], 0, Columns, Rows, out var slot));
            Assert.AreEqual(ItemPlace.Trunk, slot.place);
        }

        [Test]
        public void LargeFootprints_DoNotOverlap_AndTrunkIsLimited()
        {
            var all = new List<ItemRecord>
            {
                Item(1, 3, true, 2, 2, slot: ItemSlot.Trunk(0)),
                Item(2, 3, true, 2, 2, slot: ItemSlot.Hands(0)),
                Item(3, 1, true, 1, 2, slot: ItemSlot.Hands(1))
            };
            Assert.IsTrue(ItemRules.TryStow(all, all[1], 0, Columns, Rows, out var second));
            Assert.AreEqual(2, second.index);
            Apply(all, 1, second);
            Assert.IsFalse(ItemRules.TryStow(all, all[2], 1, Columns, Rows, out _));
        }

        [Test]
        public void SameKind_StacksUpToLimit()
        {
            var all = new List<ItemRecord>
            {
                Item(1, 4, false, stack: 2, slot: ItemSlot.Trunk(5)),
                Item(2, 4, false, stack: 2, slot: ItemSlot.Pocket(0, 0)),
                Item(3, 4, false, stack: 2, slot: ItemSlot.Pocket(0, 1))
            };
            Assert.IsTrue(ItemRules.TryStow(all, all[1], 0, Columns, Rows, out var stacked));
            Assert.AreEqual(5, stacked.index);
            Apply(all, 1, stacked);
            Assert.IsTrue(ItemRules.TryStow(all, all[2], 0, Columns, Rows, out var next));
            Assert.AreNotEqual(5, next.index);
        }
    }
}
