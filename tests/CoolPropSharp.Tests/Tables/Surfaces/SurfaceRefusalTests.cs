using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>What the tables cannot do ends with an explanation, and never with NaN.</summary>
[TestClass]
public sealed class SurfaceRefusalTests
{
    [TestMethod]
    [DataRow(Property.Pressure, 1e5, Property.Temperature, 900, DisplayName = "too hot")]
    [DataRow(Property.Pressure, 1e5, Property.Temperature, 60, DisplayName = "too cold")]
    [DataRow(Property.Pressure, 2e9, Property.Temperature, 300, DisplayName = "pressure too high")]
    [DataRow(Property.Pressure, 1e-7, Property.Temperature, 300, DisplayName = "pressure too low")]
    [DataRow(Property.Pressure, -1, Property.Temperature, 300, DisplayName = "negative pressure")]
    [DataRow(Property.Pressure, 1e5, Property.MassEnthalpy, 1e7, DisplayName = "enthalpy too high")]
    [DataRow(Property.Temperature, 300, Property.MassDensity, 2000, DisplayName = "density too high")]
    [DataRow(Property.Temperature, 300, Property.MassDensity, 1e-12, DisplayName = "density too low")]
    [DataRow(Property.Pressure, 6e6, Property.MassQuality, 0.5, DisplayName = "boiling above the critical pressure")]
    [DataRow(Property.Temperature, 400, Property.MassQuality, 0.5, DisplayName = "boiling above the critical point")]
    [DataRow(Property.Temperature, 50, Property.MassQuality, 0.5, DisplayName = "boiling below the triple point")]
    [DataRow(Property.Pressure, 1e5, Property.MassQuality, 1.2, DisplayName = "quality above 1")]
    public void A_state_outside_the_tables_is_refused(Property first, double a, Property second, double b) =>
        Assert.ThrowsException<OutOfRangeException>(() => SampleSurfaces.Propane.StateAt(first, a, second, b));

    /// <summary>The range of propane ends at 650 K, that of its tables half a kelvin earlier.</summary>
    [TestMethod]
    public void The_message_names_the_range_of_the_tables_and_not_that_of_the_equations()
    {
        var ofPropane = Assert.ThrowsException<OutOfRangeException>(
            () => SampleSurfaces.Propane.StateAt(Property.Pressure, 1e5, Property.Temperature, 649.8));
        var ofWater = Assert.ThrowsException<OutOfRangeException>(
            () => SampleSurfaces.IndustrialWater.StateAt(Property.Pressure, 1e5, Property.Temperature, 3000));

        StringAssert.Contains(ofPropane.Message, "85.525 K to 649.5 K");
        StringAssert.Contains(ofWater.Message, "for a gas above 1073.15 K up to 2273.15 K and 50000000 Pa");
    }

    [TestMethod]
    [DataRow(Property.Pressure, Property.MassDensity)]
    [DataRow(Property.MassEnthalpy, Property.MassEntropy)]
    [DataRow(Property.Temperature, Property.MassEnthalpy)]
    [DataRow(Property.Pressure, Property.MassInternalEnergy)]
    public void A_pair_without_tables_is_refused(Property first, Property second)
    {
        var error = Assert.ThrowsException<UnsupportedInputException>(
            () => SampleSurfaces.Propane.StateAt(first, 1e5, second, 500));

        StringAssert.Contains(error.Message, "There are no tables for");
    }

    [TestMethod]
    public void Pressure_and_temperature_of_boiling_do_not_determine_a_state()
    {
        double boiling = SampleSurfaces.Propane.StateAt(Property.Pressure, 1e5, Property.MassQuality, 0).Temperature;

        Assert.ThrowsException<AmbiguousStateException>(
            () => SampleSurfaces.Propane.StateAt(Property.Pressure, 1e5, Property.Temperature, boiling));
    }

    [TestMethod]
    public void A_phase_cannot_be_imposed() => Assert.ThrowsException<UnsupportedInputException>(
        () => SampleSurfaces.Propane.StateAt(Property.Pressure, 1e5, Property.Temperature, 300, Phase.Gas));

    [TestMethod]
    public void The_industrial_formulation_has_no_tables_for_density()
    {
        var error = Assert.ThrowsException<UnsupportedInputException>(
            () => SampleSurfaces.IndustrialWater.StateAt(Property.Temperature, 300, Property.MassDensity, 1000));

        StringAssert.Contains(error.Message, "HEOS");
    }

    [TestMethod]
    [DataRow(Property.MassIsobaricHeatCapacity)]
    [DataRow(Property.MassGibbsEnergy)]
    [DataRow(Property.PrandtlNumber)]
    [DataRow(Property.MassQuality)]
    public void Properties_without_a_table_are_not_available(Property property)
    {
        SurfaceState gas = SampleSurfaces.Propane.StateAt(Property.Pressure, 1e5, Property.Temperature, 300);

        Assert.ThrowsException<PropertyNotAvailableException>(() => gas[property]);
    }

    [TestMethod]
    [DataRow(Property.SpeedOfSound)]
    [DataRow(Property.Viscosity)]
    [DataRow(Property.SurfaceTension)]
    public void A_boiling_fluid_has_only_the_properties_that_can_be_mixed(Property property)
    {
        SurfaceState boiling = SampleSurfaces.Propane.StateAt(Property.Pressure, 1e5, Property.MassQuality, 0.5);

        Assert.ThrowsException<PropertyNotAvailableException>(() => boiling[property]);
    }

    [TestMethod]
    public void A_fluid_without_an_equation_for_the_viscosity_has_no_table_for_it()
    {
        SurfaceModel refrigerant = SampleSurfaces.Create("R113", SampleSurfaces.TinyGrid);

        SurfaceState gas = refrigerant.StateAt(Property.Pressure, 1e5, Property.Temperature, 350);

        Assert.ThrowsException<PropertyNotAvailableException>(() => gas[Property.Viscosity]);
    }

    [TestMethod]
    public void Mixtures_cubic_equations_and_other_tables_cannot_be_the_source()
    {
        FluidModel[] sources =
        [
            Fluid.Load("Methane[0.6]&Ethane[0.4]"), Fluid.Load("SRK::Propane"), SampleSurfaces.Propane,
        ];
        foreach (FluidModel source in sources)
        {
            Assert.ThrowsException<UnsupportedModelException>(() => SurfaceModel.Create(source));
        }
    }

    [TestMethod]
    public void Tables_cannot_start_below_the_triple_point() => Assert.ThrowsException<OutOfRangeException>(
        () => SampleSurfaces.Create("Water", new SurfaceOptions { MinimumPressure = 300 }));

    [TestMethod]
    public void Impossible_grids_are_refused()
    {
        SurfaceOptions[] wrong =
        [
            new() { NodesAcross = 1 },
            new() { NodesAlong = 100_001 },
            new() { NodesAcross = 2000, NodesAlong = 2000 },
            new() { NodesAcross = 10, Rank = 11 },
            new() { Rank = 0 },
            new() { MinimumPressure = double.NaN },
            new() { CriticalPatch = new() { Box = new CriticalPatchBox(1.1, 0.9, 0.9, 1.1) } },
        ];
        foreach (SurfaceOptions options in wrong)
        {
            Assert.ThrowsException<InvalidTableOptionsException>(() => SampleSurfaces.Create("Water", options), options.ToString());
        }
    }
}
