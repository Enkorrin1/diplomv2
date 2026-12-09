namespace Game.Net
{
    public enum Seat { None, Driver, Navigator }

    /// <summary>Кто где сидит. Два места, без повторов; меняет только хост.</summary>
    public struct SeatMap
    {
        public const ulong Empty = ulong.MaxValue;

        public ulong driver;
        public ulong navigator;

        public static SeatMap Vacant => new() { driver = Empty, navigator = Empty };

        public Seat SeatOf(ulong client)
        {
            if (client == Empty) return Seat.None;
            if (driver == client) return Seat.Driver;
            return navigator == client ? Seat.Navigator : Seat.None;
        }

        /// <summary>Сажает участника на свободное место, сначала за руль.</summary>
        public SeatMap Join(ulong client)
        {
            var result = this;
            if (SeatOf(client) != Seat.None) return result;
            if (result.driver == Empty) result.driver = client;
            else if (result.navigator == Empty) result.navigator = client;
            return result;
        }

        /// <summary>Посадка на конкретное место, только если оно свободно, а сам участник пеший.</summary>
        public SeatMap Enter(ulong client, Seat seat)
        {
            var result = this;
            if (SeatOf(client) != Seat.None) return result;
            if (seat == Seat.Driver && result.driver == Empty) result.driver = client;
            if (seat == Seat.Navigator && result.navigator == Empty) result.navigator = client;
            return result;
        }

        public SeatMap Leave(ulong client)
        {
            var result = this;
            if (result.driver == client) result.driver = Empty;
            if (result.navigator == client) result.navigator = Empty;
            return result;
        }

        /// <summary>Пересадка: участник меняется местами с соседом или занимает пустое.</summary>
        public SeatMap Swap(ulong client)
        {
            if (SeatOf(client) == Seat.None) return this;
            return new SeatMap { driver = navigator, navigator = driver };
        }
    }
}
