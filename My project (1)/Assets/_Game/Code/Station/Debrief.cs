using UnityEngine;

namespace Game.Station
{
    public enum MarkKind : byte { Stop, Puncture, Front, Cache, Prize }

    /// <summary>Разбор поездки: путь, отметки на нём и пояснения. Очков и оценок нет.</summary>
    public class Debrief
    {
        public Vector2[] path;
        public Vector2[] marks;
        public byte[] kinds;
        /// <summary>Строки пояснений; первые идут в порядке отметок.</summary>
        public string notes;
    }
}
