using Game.Journey;
using Game.Vehicle;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class StormRulesTests
    {
        StormConfig storm;
        CarSystemsConfig car;

        // Прямо на 100 м вперёд, потом на 100 м вправо.
        static readonly Vector3[] Route = { Vector3.zero, new(0f, 0f, 100f), new(100f, 0f, 100f) };

        [SetUp]
        public void SetUp()
        {
            storm = ScriptableObject.CreateInstance<StormConfig>();
            car = ScriptableObject.CreateInstance<CarSystemsConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(storm);
            Object.DestroyImmediate(car);
        }

        [Test]
        public void Progress_FollowsTheTurn()
        {
            Assert.AreEqual(200f, RouteMath.Length(Route), 0.01f);
            Assert.AreEqual(40f, RouteMath.Progress(Route, new Vector3(3f, 0f, 40f), 30f, 50f), 0.01f);
            Assert.AreEqual(130f, RouteMath.Progress(Route, new Vector3(30f, 0f, 97f), 110f, 50f), 0.01f);
            Assert.AreEqual(-20f, RouteMath.Progress(Route, new Vector3(0f, 0f, -20f), 0f, 50f), 0.01f);
        }

        [Test]
        public void Progress_CannotJumpAcrossTheWindow()
        {
            float result = RouteMath.Progress(Route, new Vector3(90f, 0f, 100f), 10f, 40f);
            Assert.LessOrEqual(result, 50f);
        }

        [Test]
        public void PointAt_ContinuesBeyondBothEnds()
        {
            Assert.AreEqual(new Vector3(0f, 0f, -30f), RouteMath.PointAt(Route, -30f, out _));
            Assert.AreEqual(new Vector3(50f, 0f, 100f), RouteMath.PointAt(Route, 150f, out Vector3 direction));
            Assert.AreEqual(Vector3.right, direction);
            Assert.AreEqual(new Vector3(120f, 0f, 100f), RouteMath.PointAt(Route, 220f, out _));
        }

        [Test]
        public void Stages_AreAnnouncedByDistance()
        {
            Assert.AreEqual(Alarm.Far, StormRules.Stage(900f, storm));
            Assert.AreEqual(Alarm.Heard, StormRules.Stage(700f, storm));
            Assert.AreEqual(Alarm.Close, StormRules.Stage(300f, storm));
            Assert.AreEqual(Alarm.Near, StormRules.Stage(100f, storm));
            Assert.AreEqual(Alarm.Inside, StormRules.Stage(-1f, storm));
        }

        [Test]
        public void Strength_GrowsWithDepth_AndCabinProtects()
        {
            Assert.AreEqual(0f, StormRules.Strength(1f, storm));
            Assert.AreEqual(storm.edgeStrength, StormRules.Strength(0f, storm), 0.001f);
            Assert.AreEqual(1f, StormRules.Strength(-500f, storm), 0.001f);
            Assert.Less(StormRules.HealthLoss(true, 1f, storm), StormRules.HealthLoss(false, 1f, storm));
        }

        [Test]
        public void WornOutCar_IsImmobileFirst_ThenDestroyed()
        {
            var state = CarRules.Initial(car);
            state.engineOn = true;
            CarRules.Wear(ref state, 1.2f);
            Assert.AreEqual(0f, state.frame);
            Assert.AreEqual(0f, CarRules.Power(state, car));
            Assert.IsFalse(CarRules.IsDestroyed(state, car));

            CarRules.Wear(ref state, 0.5f);
            Assert.IsTrue(CarRules.IsDestroyed(state, car));
        }

        [Test]
        public void RepairKit_PutsImmobileCarBackOnTheRoad()
        {
            var state = CarRules.Initial(car);
            CarRules.Wear(ref state, 1.3f);
            CarRules.RepairFrame(ref state, car);
            Assert.AreEqual(car.immobileRepair, state.frame, 0.001f);
            Assert.AreEqual(0f, state.wreck);
        }
    }
}
