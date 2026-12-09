using System.Collections.Generic;
using UnityEngine;

namespace Game.Items
{
    /// <summary>Реестр точек «в руках» для каждого игрока.</summary>
    public static class ItemHolders
    {
        static readonly Dictionary<ulong, Transform> hands = new();

        public static void Set(ulong player, Transform hand) => hands[player] = hand;
        public static void Remove(ulong player) => hands.Remove(player);
        public static Transform Hand(ulong player) => hands.TryGetValue(player, out var hand) ? hand : null;
    }
}
