using System.Collections.Generic;
using UnityEngine;

namespace Game.Items
{
    /// <summary>Кто и с чем в руках обращается к приспособлению.</summary>
    public readonly struct UseContext
    {
        public readonly ulong player;
        public readonly WorldItem active;

        public UseContext(ulong player, WorldItem active)
        {
            this.player = player;
            this.active = active;
        }
    }

    /// <summary>
    /// Неподвижное приспособление мира: смотришь — видишь подсказку, держишь E — действует.
    /// Подсказку читают все, действие выполняет только хост.
    /// </summary>
    public abstract class Fixture : MonoBehaviour
    {
        static readonly List<Fixture> all = new();

        [Tooltip("Постоянный номер в сцене: по нему игрок называет приспособление хосту.")]
        [SerializeField] int id;

        public int Id => id;

        public void Assign(int newId) => id = newId;

        /// <summary>Приспособление, к которому обращаются деталью, глядя на машину.</summary>
        public static Fixture ForParts { get; protected set; }

        public static Fixture Find(int id)
        {
            foreach (var fixture in all)
                if (fixture.id == id)
                    return fixture;
            return null;
        }

        protected virtual void OnEnable() => all.Add(this);

        protected virtual void OnDisable() => all.Remove(this);

        /// <param name="holdTime">Сколько держать клавишу; 0 — только прочитать.</param>
        public abstract string Describe(in UseContext context, out float holdTime);

        /// <summary>Только хост, после удержания.</summary>
        public virtual void Use(in UseContext context)
        {
        }

        /// <summary>Точка, до которой считается расстояние.</summary>
        public virtual Vector3 Spot => transform.position;
    }
}
