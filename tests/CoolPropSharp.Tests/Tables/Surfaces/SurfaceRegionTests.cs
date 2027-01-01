using CoolPropSharp.Tables.Surfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>The regions follow the peculiarities of each fluid.</summary>
[TestClass]
public sealed class SurfaceRegionTests
{
    [TestMethod]
    [DataRow("Water", 277.15, 0.05)]
    [DataRow("HeavyWater", 284.77, 0.05)]
    public void The_liquid_is_divided_where_the_boiling_liquid_is_densest(
        string fluid, double expected, double tolerance)
    {
        Region[] liquid = [.. RegionsOf(fluid, SurfaceKind.TemperatureDensity).Where(region => region.Name == "liquid")];

        Assert.AreEqual(2, liquid.Length);
        Assert.AreEqual(expected, liquid[0].Primary.Upper, tolerance);
        Assert.AreEqual(liquid[0].Primary.Upper, liquid[1].Primary.Lower);
    }

    [TestMethod]
    public void The_liquid_of_other_fluids_is_not_divided() => Assert.AreEqual(
        1, RegionsOf("n-Propane", SurfaceKind.TemperatureDensity).Count(region => region.Name == "liquid"));

    [TestMethod]
    [DataRow("R161")]
    [DataRow("R236EA")]
    [DataRow("MD2M")]
    public void Fluids_whose_range_ends_next_to_the_critical_point_have_tables(string fluid)
    {
        SurfaceModel tables = SampleSurfaces.Create(fluid, SampleSurfaces.TinyGrid);

        foreach (SurfaceKind kind in SurfaceKind.All)
        {
            Assert.IsTrue(tables.Surfaces[kind].Regions.Length >= 4, kind.Name);
        }
    }

    [TestMethod]
    [DataRow("Air")]
    [DataRow("R507A")]
    [DataRow("R410A")]
    public void Blends_whose_saturation_curve_ends_early_have_tables(string fluid)
    {
        SurfaceModel tables = SampleSurfaces.Create(fluid, SampleSurfaces.SmallGrid);
        double pressure = 0.5 * tables.Constant(Property.CriticalPressure);
        double temperature = 1.2 * tables.Constant(Property.CriticalTemperature);
        FluidState expected = tables.Source.StateAt(Property.Pressure, pressure, Property.Temperature, temperature);

        SurfaceState actual = tables.StateAt(
            Property.Pressure, pressure, Property.MassEnthalpy, expected[Property.MassEnthalpy]);

        Assert.AreEqual(1, actual.MassDensity / expected.MassDensity, 1e-3);
        Assert.AreEqual(temperature, actual.Temperature, 0.05);
    }

    [TestMethod]
    public void A_higher_lowest_pressure_leaves_out_the_states_below_it()
    {
        SurfaceModel tables = SampleSurfaces.Create(
            "n-Propane", SampleSurfaces.SmallGrid with { MinimumPressure = 1e4 });

        Assert.AreEqual(300, tables.StateAt(Property.Pressure, 1.1e4, Property.Temperature, 300).Temperature);
        Assert.ThrowsException<OutOfRangeException>(
            () => tables.StateAt(Property.Pressure, 9e3, Property.Temperature, 300));
    }

    [TestMethod]
    public void A_lowest_pressure_next_to_the_critical_one_leaves_only_the_regions_there()
    {
        var source = SurfaceSource.Of(Fluid.LoadPure("n-Propane"));
        string[] all = NamesFrom(source.LowestPressure);

        string[] rest = NamesFrom(0.95 * source.CriticalPressure);

        CollectionAssert.AreEqual(all[2..], rest);

        string[] NamesFrom(double pressure) =>
            [.. source.RegionsFor(SurfaceKind.PressureEnthalpy, pressure).Select(region => region.Name)];
    }

    [TestMethod]
    public void A_point_of_a_region_is_found_again_from_its_properties()
    {
        foreach (SurfaceKind kind in SurfaceKind.All)
        {
            foreach (Region region in RegionsOf("Water", kind))
            {
                var expected = new UnitPoint(Along: 0.37, Across: 0.81);
                (double primary, double secondary) = region.At(expected);

                UnitPoint? actual = region.Locate(primary, secondary);

                Assert.IsNotNull(actual, region.Name);
                Assert.AreEqual(expected.Along, actual.Value.Along, 1e-12, region.Name);
                Assert.AreEqual(expected.Across, actual.Value.Across, 1e-10, region.Name);
            }
        }
    }

    [TestMethod]
    public void The_number_of_threads_does_not_change_the_tables()
    {
        var plan = SurfacePlan.Create(
            SurfaceSource.Of(Fluid.LoadPure("n-Propane")), SurfaceKind.PressureEnthalpy, SampleSurfaces.TinyGrid);

        Surface one = new SurfaceBuilder(maximumThreads: 1).Build(plan);
        Surface many = new SurfaceBuilder().Build(plan);

        for (int i = 0; i < one.Regions.Length; i++)
        {
            foreach (Property property in plan.Properties)
            {
                DecomposedTable expected = one.Regions[i].Tables[property];
                DecomposedTable actual = many.Regions[i].Tables[property];
                CollectionAssert.AreEqual(
                    expected.Across.Curves.SelectMany(x => x).ToArray(),
                    actual.Across.Curves.SelectMany(x => x).ToArray());
                CollectionAssert.AreEqual(
                    expected.Along.Curves.SelectMany(x => x).ToArray(),
                    actual.Along.Curves.SelectMany(x => x).ToArray());
            }
        }
    }

    private static IEnumerable<Region> RegionsOf(string fluid, SurfaceKind kind)
    {
        var source = SurfaceSource.Of(Fluid.LoadPure(fluid));
        return source.RegionsFor(kind, source.LowestPressure);
    }
}
