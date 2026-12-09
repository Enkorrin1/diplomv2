using System;
using Unity.Netcode;
using UnityEngine;

namespace Game.Vehicle
{
    public enum PartSlot : byte { Engine, Radiator, Wheels, Underbody, Bumper }

    /// <summary>Что сейчас стоит на машине: номера деталей по местам, 0 — пусто.</summary>
    public struct Loadout : INetworkSerializeByMemcpy, IEquatable<Loadout>
    {
        public const int Slots = 5;

        public byte engine, radiator, wheels, underbody, bumper;

        public byte Get(PartSlot slot) => slot switch
        {
            PartSlot.Engine => engine,
            PartSlot.Radiator => radiator,
            PartSlot.Wheels => wheels,
            PartSlot.Underbody => underbody,
            _ => bumper
        };

        public void Set(PartSlot slot, byte id)
        {
            switch (slot)
            {
                case PartSlot.Engine: engine = id; break;
                case PartSlot.Radiator: radiator = id; break;
                case PartSlot.Wheels: wheels = id; break;
                case PartSlot.Underbody: underbody = id; break;
                default: bumper = id; break;
            }
        }

        public bool Equals(Loadout o) => engine == o.engine && radiator == o.radiator && wheels == o.wheels
                                         && underbody == o.underbody && bumper == o.bumper;

        public override bool Equals(object obj) => obj is Loadout other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(engine, radiator, wheels, underbody, bumper);
    }

    /// <summary>Суммарное влияние всех установленных деталей.</summary>
    public struct CarTuning
    {
        public float power, fuel, heat, cooling, mass, roadGrip, dirtGrip, tyreWear, rockProtection, frontDamage;

        public static CarTuning Stock => new()
        {
            power = 1f, fuel = 1f, heat = 1f, cooling = 1f, roadGrip = 1f, dirtGrip = 1f, tyreWear = 1f, frontDamage = 1f
        };

        public void Add(PartDefinition part)
        {
            power *= part.power;
            fuel *= part.fuel;
            heat *= part.heat;
            cooling *= part.cooling;
            mass += part.mass;
            roadGrip *= part.roadGrip;
            dirtGrip *= part.dirtGrip;
            tyreWear *= part.tyreWear;
            rockProtection = Mathf.Max(rockProtection, part.rockProtection);
            frontDamage *= part.frontDamage;
        }

        public static CarTuning From(PartCatalog catalog, in Loadout loadout)
        {
            var tuning = Stock;
            if (catalog == null) return tuning;
            for (int i = 0; i < Loadout.Slots; i++)
            {
                var part = catalog.Find(loadout.Get((PartSlot)i));
                if (part != null) tuning.Add(part);
            }
            return tuning;
        }
    }
}
