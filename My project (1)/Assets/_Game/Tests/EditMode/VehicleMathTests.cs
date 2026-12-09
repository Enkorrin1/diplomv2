using Game.Vehicle;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class VehicleMathTests
    {
        VehicleConfig config;

        [SetUp]
        public void SetUp() => config = ScriptableObject.CreateInstance<VehicleConfig>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        [TestCase(1f, 0f, 1f, 0f)]
        [TestCase(-1f, 10f, 0f, 1f)]
        [TestCase(-1f, 0f, -1f, 0f)]
        [TestCase(1f, -5f, 0f, 1f)]
        [TestCase(0f, 20f, 0f, 0f)]
        public void Pedal_BrakesAgainstMotion_OtherwiseDrives(float pedal, float speed, float drive, float brake)
        {
            VehicleMath.ResolvePedals(pedal, speed, out float actualDrive, out float actualBrake);
            Assert.AreEqual(drive, actualDrive);
            Assert.AreEqual(brake, actualBrake);
        }

        [Test]
        public void SteerAngle_NarrowsWithSpeed()
        {
            Assert.AreEqual(config.steerAngleLowSpeed, VehicleMath.SteerAngle(config, 0f));
            Assert.AreEqual(config.steerAngleHighSpeed, VehicleMath.SteerAngle(config, 100f));
            Assert.Less(VehicleMath.SteerAngle(config, 20f), VehicleMath.SteerAngle(config, 5f));
        }

        [Test]
        public void DriveForce_FadesToZeroAtMaxSpeed()
        {
            Assert.AreEqual(config.engineForce, VehicleMath.DriveForce(config, 1f, 0f));
            Assert.AreEqual(0f, VehicleMath.DriveForce(config, 1f, config.maxSpeed));
            Assert.AreEqual(-config.reverseForce, VehicleMath.DriveForce(config, -1f, 0f));
        }

        [Test]
        public void Stability_DampsOnlyExcessSpin()
        {
            Assert.Less(VehicleMath.YawCorrection(2f, 20f, 0f, 2.75f, 1.25f), 0f);
            Assert.Greater(VehicleMath.YawCorrection(-1f, 20f, 9f, 2.75f, 1.25f), 0f);
            Assert.AreEqual(0f, VehicleMath.YawCorrection(0.1f, 20f, 9f, 2.75f, 1.25f));
        }

        [Test]
        public void EngineRevs_DropOnGearChange_AndStayInRange()
        {
            Assert.AreEqual(0f, VehicleMath.EngineRevs(0f, 40f, 4));
            Assert.Less(VehicleMath.EngineRevs(10.1f, 40f, 4), VehicleMath.EngineRevs(9.9f, 40f, 4));
            Assert.AreEqual(1f, VehicleMath.EngineRevs(400f, 40f, 4), 0.001f);
        }

        [Test]
        public void Suspension_NeverPullsDown()
        {
            Assert.AreEqual(0f, VehicleMath.SuspensionForce(config, config.suspensionRest, 5f));
            Assert.Greater(VehicleMath.SuspensionForce(config, config.suspensionRest - 0.1f, 0f), 0f);
        }
    }
}
