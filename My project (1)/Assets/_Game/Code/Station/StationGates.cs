using UnityEngine;

namespace Game.Station
{
    /// <summary>Двое ворот поднимаются и опускаются по состоянию экспедиции у каждого игрока.</summary>
    public class StationGates : MonoBehaviour
    {
        [SerializeField] Transform north;
        [SerializeField] Transform south;
        [SerializeField] float lift = 4.6f;
        [SerializeField] float speed = 2.5f;

        float northClosed, southClosed;

        public void Configure(Transform newNorth, Transform newSouth)
        {
            north = newNorth;
            south = newSouth;
        }

        void Awake()
        {
            northClosed = north.localPosition.y;
            southClosed = south.localPosition.y;
        }

        void FixedUpdate()
        {
            var station = Expedition.Current;
            if (station == null || !station.IsSpawned) return;
            Move(north, northClosed + (station.NorthOpen ? lift : 0f));
            Move(south, southClosed + (station.SouthOpen ? lift : 0f));
        }

        void Move(Transform gate, float height)
        {
            var at = gate.localPosition;
            at.y = Mathf.MoveTowards(at.y, height, speed * Time.fixedDeltaTime);
            gate.localPosition = at;
        }
    }
}
