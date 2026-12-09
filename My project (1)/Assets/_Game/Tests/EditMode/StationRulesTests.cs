using Game.Journey;
using Game.Station;
using Game.Vehicle;
using NUnit.Framework;
using UnityEngine;

public class StationRulesTests
{
    CarSystemsConfig car;
    StationConfig config;

    [SetUp]
    public void SetUp()
    {
        car = ScriptableObject.CreateInstance<CarSystemsConfig>();
        config = ScriptableObject.CreateInstance<StationConfig>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(car);
        Object.DestroyImmediate(config);
    }

    static PartDefinition Part(byte id, PartSlot slot)
    {
        var part = ScriptableObject.CreateInstance<PartDefinition>();
        part.id = id;
        part.slot = slot;
        return part;
    }

    [Test]
    public void PartsAddUpAndStockChangesNothing()
    {
        var catalog = ScriptableObject.CreateInstance<PartCatalog>();
        var engine = Part(1, PartSlot.Engine);
        engine.factory = true;
        var thrifty = Part(2, PartSlot.Engine);
        thrifty.fuel = 0.75f;
        thrifty.power = 0.9f;
        var guard = Part(3, PartSlot.Underbody);
        guard.mass = 35f;
        guard.rockProtection = 1f;
        catalog.parts = new[] { engine, thrifty, guard };

        var loadout = catalog.Factory();
        Assert.AreEqual(1, loadout.Get(PartSlot.Engine));
        Assert.AreEqual(1f, CarTuning.From(catalog, loadout).fuel);

        loadout.Set(PartSlot.Engine, 2);
        loadout.Set(PartSlot.Underbody, 3);
        var tuning = CarTuning.From(catalog, loadout);
        Assert.AreEqual(0.75f, tuning.fuel);
        Assert.AreEqual(0.9f, tuning.power);
        Assert.AreEqual(35f, tuning.mass);

        foreach (var part in catalog.parts) Object.DestroyImmediate(part);
        Object.DestroyImmediate(catalog);
    }

    [Test]
    public void EconomyEngineBurnsLessFuel()
    {
        var stock = CarRules.Initial(car);
        stock.engineOn = true;
        var thrifty = stock;
        var tuning = CarTuning.Stock;
        tuning.fuel = 0.75f;

        CarRules.Tick(ref stock, car, 1f, 10f, 0f, 10f);
        CarRules.Tick(ref thrifty, car, tuning, 1f, 10f, 0f, 10f);

        Assert.AreEqual((car.startFuel - stock.fuel) * 0.75f, car.startFuel - thrifty.fuel, 0.001f);
    }

    [Test]
    public void GuardStopsRocksAndRamTakesFrontHits()
    {
        var bare = CarRules.Initial(car);
        var guarded = bare;
        var tuning = CarTuning.Stock;
        tuning.rockProtection = 1f;
        tuning.frontDamage = 0.4f;

        CarRules.Rocks(ref bare, car, CarTuning.Stock, 0.1f);
        CarRules.Rocks(ref guarded, car, tuning, 0.1f);
        Assert.Less(bare.oil, car.oilCapacity);
        Assert.Less(bare.frame, 1f);
        Assert.AreEqual(car.oilCapacity, guarded.oil);
        Assert.AreEqual(1f, guarded.frame);

        var plain = CarRules.Initial(car);
        var rammed = plain;
        CarRules.ApplyImpact(ref plain, car, 15f, true);
        CarRules.ApplyImpact(ref rammed, car, tuning, 15f, true);
        Assert.Greater(rammed.frame, plain.frame);
        Assert.Greater(rammed.radiator, plain.radiator);
    }

    [Test]
    public void PumpTakesNoMoreThanRoomAndMoney()
    {
        Assert.AreEqual(5f, StationRules.PumpVolume(10f, 45f, 5f, 2f, 100));
        Assert.AreEqual(2f, StationRules.PumpVolume(43f, 45f, 5f, 2f, 100), 0.001f);
        Assert.AreEqual(1.5f, StationRules.PumpVolume(10f, 45f, 5f, 2f, 3), 0.001f);
        Assert.AreEqual(0f, StationRules.PumpVolume(10f, 45f, 5f, 2f, 0));
        Assert.AreEqual(10, StationRules.PumpCost(5f, 2f));
        Assert.AreEqual(3, StationRules.PumpCost(1.5f, 2f));
    }

    [Test]
    public void RepairCostsOnlyWhatIsBroken()
    {
        var state = CarRules.Initial(car);
        Assert.AreEqual(0, StationRules.RepairPrice(state, config));

        state.frame = 0.5f;
        state.tyres = new Vector4(0f, 1f, 1f, 1f);
        Assert.AreEqual(65, StationRules.RepairPrice(state, config));

        StationRules.FullRepair(ref state);
        Assert.AreEqual(1f, state.frame);
        Assert.AreEqual(1f, state.tyres.x);
        Assert.AreEqual(0, StationRules.RepairPrice(state, config));
    }

    [Test]
    public void LootSellsInFullAndGoodsAtHalf()
    {
        Assert.AreEqual(400, StationRules.SellPrice(400, true, 1f));
        Assert.AreEqual(30, StationRules.SellPrice(60, false, 1f));
        Assert.AreEqual(5, StationRules.SellPrice(20, false, 0.5f));
        Assert.AreEqual(0, StationRules.SellPrice(20, false, 0f));
    }

    [Test]
    public void AidMakesStrandedCarDrivable()
    {
        var state = CarRules.Initial(car);
        Assert.IsFalse(StationRules.NeedsAid(state, config));

        state.fuel = 0f;
        state.frame = 0f;
        state.SetMissing(2, true);
        Assert.IsTrue(StationRules.NeedsAid(state, config));

        StationRules.Aid(ref state, config, car);
        Assert.AreEqual(config.aidFuel, state.fuel);
        Assert.IsTrue(CarRules.CanStart(state));
        Assert.AreEqual(0, state.missingWheels);
        Assert.Less(state.frame, 1f);
    }

    [Test]
    public void DepartureListsWhatIsMissing()
    {
        var state = CarRules.Initial(car);
        Assert.IsEmpty(StationRules.Missing(state, config, true, true));
        state.fuel = 3f;
        Assert.AreEqual(3, StationRules.Missing(state, config, false, false).Count);
    }

    [Test]
    public void ShortRoadGainsOnTheStorm()
    {
        var route = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 100), new Vector3(100, 0, 100), new Vector3(100, 0, 0) };
        var branch = new[] { new Vector3(0, 0, 50), new Vector3(100, 0, 50) };

        // Середина объезда — середина участка основной дороги между 50 и 250 м.
        float mark = RouteMath.Progress(route, branch, 50f, 250f, new Vector3(50, 0, 50), 100f, 200f);
        Assert.AreEqual(150f, mark, 0.1f);
        // На основной дороге объезд не мешает.
        Assert.AreEqual(80f, RouteMath.Progress(route, branch, 50f, 250f, new Vector3(0, 0, 80), 70f, 40f), 0.1f);
    }
}
