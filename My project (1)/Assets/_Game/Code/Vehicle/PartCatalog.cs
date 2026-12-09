using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Все детали игры. Единственный список, по номеру из него.</summary>
    [CreateAssetMenu(menuName = "Game/Part Catalog")]
    public class PartCatalog : ScriptableObject
    {
        public PartDefinition[] parts;

        public PartDefinition Find(byte id)
        {
            if (id == 0 || parts == null) return null;
            foreach (var part in parts)
                if (part != null && part.id == id)
                    return part;
            return null;
        }

        public Loadout Factory()
        {
            var loadout = new Loadout();
            if (parts == null) return loadout;
            foreach (var part in parts)
                if (part != null && part.factory)
                    loadout.Set(part.slot, part.id);
            return loadout;
        }
    }
}
