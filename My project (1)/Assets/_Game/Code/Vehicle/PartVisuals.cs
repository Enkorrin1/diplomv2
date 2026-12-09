using System;
using UnityEngine;

namespace Game.Vehicle
{
    /// <summary>Внешние детали видны на кузове: включает то, что установлено.</summary>
    [RequireComponent(typeof(CarSystems))]
    public class PartVisuals : MonoBehaviour
    {
        [Serializable]
        public struct Visual
        {
            public PartDefinition part;
            public GameObject model;
        }

        [SerializeField] Visual[] visuals;

        CarSystems systems;

        public void Configure(Visual[] newVisuals) => visuals = newVisuals;

        void Awake() => systems = GetComponent<CarSystems>();

        void Update()
        {
            if (!systems.IsSpawned) return;
            foreach (var visual in visuals)
                visual.model.SetActive(systems.Installed(visual.part.slot) == visual.part);
        }
    }
}
