using Game.Vehicle;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class CarRulesTests
    {
        CarSystemsConfig config;

        [SetUp]
        public void SetUp() => config = ScriptableObject.CreateInstance<CarSystemsConfig>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        CarState Running()
        {
            var state = CarRules.Initial(config);
            Assert.IsTrue(CarRules.ToggleEngine(ref state, config));
            return state;
        }

        void Run(ref CarState state, float seconds, float load, float speed)
        {
            for (float t = 0f; t < seconds; t += 0.1f) CarRules.Tick(ref state, config, load, speed, 0f, 0.1f);
        }

        [Test]
        public void EmptyTank_StopsEngine_AndRemovesPower()
        {
            var state = Running();
            state.fuel = 0.1f;
            Run(ref state, 30f, 1f, 10f);
            Assert.IsFalse(state.engineOn);
            Assert.AreEqual(0f, CarRules.Power(state, config));
            Assert.IsFalse(CarRules.ToggleEngine(ref state, config));
        }

        [Test]
        public void HealthyCar_DoesNotOverheat_OnLongDrive()
        {
            var state = Running();
            Run(ref state, 600f, 1f, 20f);
            Assert.Less(state.temperature, config.warningTemperature);
        }

        [Test]
        public void NoCoolant_Overheats_AndLosesPower()
        {
            var state = Running();
            state.coolant = 0f;
            Run(ref state, 180f, 1f, 15f);
            Assert.Greater(state.temperature, config.criticalTemperature);
            Assert.AreEqual(config.criticalPower, CarRules.Power(state, config), 0.001f);
        }

        [Test]
        public void BrokenRadiator_LeaksCoolant()
        {
            var state = Running();
            state.radiator = 0.2f;
            Run(ref state, 60f, 0.5f, 15f);
            Assert.Less(state.coolant, config.coolantCapacity);
        }

        [Test]
        public void SoftTouch_DoesNoDamage_HardFrontHit_DamagesRadiator()
        {
            var state = CarRules.Initial(config);
            CarRules.ApplyImpact(ref state, config, 4f, true);
            Assert.AreEqual(1f, state.frame);

            CarRules.ApplyImpact(ref state, config, 15f, true);
            Assert.AreEqual(0.75f, state.frame, 0.001f);
            Assert.AreEqual(0.5f, state.radiator, 0.001f);

            CarRules.ApplyImpact(ref state, config, 15f, false);
            Assert.AreEqual(0.5f, state.radiator, 0.001f);
        }

        [Test]
        public void MissingWheel_CannotDrive()
        {
            var state = Running();
            state.SetMissing(2, true);
            Assert.AreEqual(0f, CarRules.Power(state, config));
            state.SetMissing(2, false);
            Assert.AreEqual(1f, CarRules.Power(state, config));
        }

        [Test]
        public void WornTyre_BecomesFlat()
        {
            var state = CarRules.Initial(config);
            CarRules.WearTyre(ref state, 1, 2f);
            Assert.IsTrue(state.IsFlat(1));
            Assert.IsFalse(state.IsFlat(0));
        }

        [Test]
        public void Work_NeedsWrench_AndTheRightItem()
        {
            var state = CarRules.Initial(config);
            Assert.AreEqual(WorkKind.None, CarWork.Find(state, config, CarZoneKind.Wheel, 0, ItemUse.None, false).kind);
            Assert.AreEqual(WorkKind.RemoveWheel, CarWork.Find(state, config, CarZoneKind.Wheel, 0, ItemUse.None, true).kind);

            state.SetMissing(0, true);
            Assert.AreEqual(WorkKind.InstallWheel, CarWork.Find(state, config, CarZoneKind.Wheel, 0, ItemUse.Wheel, true).kind);

            state.fuel = 10f;
            Assert.AreEqual(WorkKind.None, CarWork.Find(state, config, CarZoneKind.FuelCap, 0, ItemUse.Coolant, true).kind);
            Assert.AreEqual(WorkKind.PourFuel, CarWork.Find(state, config, CarZoneKind.FuelCap, 0, ItemUse.Fuel, false).kind);
        }
    }
}
