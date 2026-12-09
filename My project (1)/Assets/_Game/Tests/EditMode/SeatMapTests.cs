using Game.Net;
using NUnit.Framework;

namespace Game.Tests
{
    public class SeatMapTests
    {
        [Test]
        public void FirstDrives_SecondNavigates_ThirdGetsNothing()
        {
            var seats = SeatMap.Vacant.Join(0).Join(1).Join(2);
            Assert.AreEqual(Seat.Driver, seats.SeatOf(0));
            Assert.AreEqual(Seat.Navigator, seats.SeatOf(1));
            Assert.AreEqual(Seat.None, seats.SeatOf(2));
        }

        [Test]
        public void JoiningTwice_DoesNotTakeSecondSeat()
        {
            var seats = SeatMap.Vacant.Join(0).Join(0);
            Assert.AreEqual(SeatMap.Empty, seats.navigator);
        }

        [Test]
        public void Leaving_FreesSeat()
        {
            var seats = SeatMap.Vacant.Join(0).Join(1).Leave(0);
            Assert.AreEqual(SeatMap.Empty, seats.driver);
            Assert.AreEqual(Seat.Navigator, seats.SeatOf(1));
        }

        [Test]
        public void Swap_ExchangesSeats_AndSoloCanMoveOver()
        {
            var crew = SeatMap.Vacant.Join(0).Join(1).Swap(1);
            Assert.AreEqual(Seat.Driver, crew.SeatOf(1));
            Assert.AreEqual(Seat.Navigator, crew.SeatOf(0));

            Assert.AreEqual(Seat.Navigator, SeatMap.Vacant.Join(0).Swap(0).SeatOf(0));
        }

        [Test]
        public void Enter_OnlyFreeSeat()
        {
            var seats = SeatMap.Vacant.Join(0).Join(1).Leave(1);
            Assert.AreEqual(Seat.None, seats.Enter(1, Seat.Driver).SeatOf(1));
            Assert.AreEqual(Seat.Navigator, seats.Enter(1, Seat.Navigator).SeatOf(1));
        }

        [Test]
        public void StrangerCannotSwap()
        {
            var seats = SeatMap.Vacant.Join(0).Swap(7);
            Assert.AreEqual(Seat.Driver, seats.SeatOf(0));
        }
    }
}
