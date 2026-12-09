using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace Game.Items
{
    public enum ItemPlace : byte { World, Hands, Pocket, Trunk }

    /// <summary>Где вещь находится прямо сейчас. Единственный источник правды.</summary>
    public struct ItemSlot : INetworkSerializeByMemcpy, IEquatable<ItemSlot>
    {
        public ItemPlace place;
        public ulong holder;
        public int index;

        public static ItemSlot World => new() { place = ItemPlace.World };
        public static ItemSlot Hands(ulong holder) => new() { place = ItemPlace.Hands, holder = holder };
        public static ItemSlot Pocket(ulong holder, int index) => new() { place = ItemPlace.Pocket, holder = holder, index = index };
        public static ItemSlot Trunk(int cell) => new() { place = ItemPlace.Trunk, index = cell };

        public bool IsHeldBy(ulong player) => (place == ItemPlace.Hands || place == ItemPlace.Pocket) && holder == player;

        public bool Equals(ItemSlot other) => place == other.place && holder == other.holder && index == other.index;
        public override bool Equals(object obj) => obj is ItemSlot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(place, holder, index);
    }

    public struct ItemRecord
    {
        public ulong id;
        public int kind;
        public bool large;
        public int width, depth, stack;
        public ItemSlot slot;
    }

    /// <summary>
    /// Правила взятия и укладки. Хост проверяет по ним каждую команду по очереди,
    /// поэтому одну вещь не могут получить двое.
    /// </summary>
    public static class ItemRules
    {
        public const int Pockets = 4;

        public static bool TryTake(IReadOnlyList<ItemRecord> all, ItemRecord item, ulong player, out ItemSlot slot)
        {
            slot = item.slot;
            if (item.slot.place != ItemPlace.World && item.slot.place != ItemPlace.Trunk) return false;

            if (item.large)
            {
                if (HandsBusy(all, player)) return false;
                slot = ItemSlot.Hands(player);
                return true;
            }

            for (int pocket = 0; pocket < Pockets; pocket++)
            {
                if (PocketBusy(all, player, pocket)) continue;
                slot = ItemSlot.Pocket(player, pocket);
                return true;
            }
            return false;
        }

        /// <summary>Укладка в багажник: сначала в начатую стопку, затем в первое свободное место.</summary>
        public static bool TryStow(IReadOnlyList<ItemRecord> all, ItemRecord item, ulong player,
            int columns, int rows, out ItemSlot slot)
        {
            slot = item.slot;
            return item.slot.IsHeldBy(player) && TryFindCell(all, item, columns, rows, out slot);
        }

        public static bool TryFindCell(IReadOnlyList<ItemRecord> all, ItemRecord item, int columns, int rows, out ItemSlot slot)
        {
            slot = item.slot;

            foreach (var other in all)
            {
                if (other.id == item.id || other.slot.place != ItemPlace.Trunk || other.kind != item.kind) continue;
                if (CountAt(all, other.slot.index) < item.stack)
                {
                    slot = ItemSlot.Trunk(other.slot.index);
                    return true;
                }
            }

            for (int row = 0; row + item.depth <= rows; row++)
            for (int column = 0; column + item.width <= columns; column++)
            {
                if (Overlaps(all, item, column, row, columns)) continue;
                slot = ItemSlot.Trunk(row * columns + column);
                return true;
            }
            return false;
        }

        public static bool HandsBusy(IReadOnlyList<ItemRecord> all, ulong player)
        {
            foreach (var item in all)
                if (item.slot.place == ItemPlace.Hands && item.slot.holder == player)
                    return true;
            return false;
        }

        static bool PocketBusy(IReadOnlyList<ItemRecord> all, ulong player, int pocket)
        {
            foreach (var item in all)
                if (item.slot.place == ItemPlace.Pocket && item.slot.holder == player && item.slot.index == pocket)
                    return true;
            return false;
        }

        static int CountAt(IReadOnlyList<ItemRecord> all, int cell)
        {
            int count = 0;
            foreach (var item in all)
                if (item.slot.place == ItemPlace.Trunk && item.slot.index == cell)
                    count++;
            return count;
        }

        static bool Overlaps(IReadOnlyList<ItemRecord> all, ItemRecord item, int column, int row, int columns)
        {
            foreach (var other in all)
            {
                if (other.id == item.id || other.slot.place != ItemPlace.Trunk) continue;
                int otherColumn = other.slot.index % columns;
                int otherRow = other.slot.index / columns;
                if (column < otherColumn + other.width && otherColumn < column + item.width &&
                    row < otherRow + other.depth && otherRow < row + item.depth)
                    return true;
            }
            return false;
        }
    }
}
