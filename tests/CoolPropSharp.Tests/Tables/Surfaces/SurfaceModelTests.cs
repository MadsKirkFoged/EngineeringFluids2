using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>States from tables are those of the model that the tables were made from.</summary>
[TestClass]
public sealed class SurfaceModelTests
{
    private static readonly Property[] s_equilibrium =
    [
        Property.Temperature, Property.Pressure, Property.MassDensity, Property.MassEnthalpy, Property.MassEntropy,
        Property.MassInternalEnergy, Property.SpeedOfSound,
    ];

    private static readonly Property[] s_transport = [Property.Viscosity, Property.ThermalConductivity];

    /// <summary>Temperature in K and pressure in Pa of one state in each region.</summary>
    private static IEnumerable<object[]> PropaneStates =>
    [
        [250, 2e6, "liquid"],
        [400, 1e5, "vapour"],
        [320, 4.1e6, "liquid near the critical pressure"],
        [450, 4.1e6, "vapour near the critical pressure"],
        [300, 4.5e6, "just above the critical pressure"],
        [500, 3e7, "supercritical"],
    ];

    private static IEnumerable<object[]> WaterStates =>
    [
        [350, 2e6, "liquid"],
        [800, 1e5, "vapour"],
        [550, 2.1e7, "liquid near the critical pressure"],
        [900, 2.1e7, "vapour near the critical pressure"],
        [500, 5e7, "compressed liquid"],
        [680, 6e7, "dense fluid"],
        [900, 5e7, "supercritical gas"],
        [1500, 1e6, "hot gas"],
    ];

    [TestMethod]
    [DynamicData(nameof(PropaneStates))]
    public void Each_region_and_pair_of_inputs_gives_the_properties_of_the_equations(
        double temperature, double pressure, string region)
    {
        FluidState expected = SampleSurfaces.Propane.Source.StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure);
        (Property, Property)[] pairs =
        [
            (Property.Pressure, Property.Temperature),
            (Property.Pressure, Property.MassEnthalpy),
            (Property.MassEntropy, Property.Pressure),
            (Property.MassDensity, Property.Temperature),
        ];
        foreach ((Property a, Property b) in pairs)
        {
            SurfaceState actual = SampleSurfaces.Propane.StateAt(a, expected[a], b, expected[b]);

            Assert.IsFalse(actual.IsFromModel, region);
            AssertAreClose(expected, actual, s_equilibrium, 2e-4, $"{region} from {a} and {b}");
            AssertAreClose(expected, actual, s_transport, 2e-3, $"{region} from {a} and {b}");
        }
    }

    [TestMethod]
    [DynamicData(nameof(WaterStates))]
    public void Tables_of_the_industrial_formulation_give_its_properties(
        double temperature, double pressure, string region)
    {
        SurfaceModel water = SampleSurfaces.IndustrialWater;
        FluidState expected = water.Source.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
        foreach (Property second in new[] { Property.Temperature, Property.MassEnthalpy, Property.MassEntropy })
        {
            SurfaceState actual = water.StateAt(Property.Pressure, pressure, second, expected[second]);

            Assert.IsFalse(actual.IsFromModel, region);
            AssertAreClose(expected, actual, s_equilibrium, 2e-4, $"{region} from the pressure and {second}");
        }
    }

    [TestMethod]
    public void The_given_properties_are_returned_unchanged()
    {
        SurfaceState state = SampleSurfaces.Propane.StateAt(Property.MassEnthalpy, 650_000.25, Property.Pressure, 123_456.75);

        Assert.AreEqual(650_000.25, state[Property.MassEnthalpy]);
        Assert.AreEqual(123_456.75, state.Pressure);
    }

    [TestMethod]
    public void Molar_and_specific_inputs_give_the_same_state()
    {
        SurfaceModel propane = SampleSurfaces.Propane;
        SurfaceState specific = propane.StateAt(Property.Pressure, 1e5, Property.MassEnthalpy, 700_000);

        SurfaceState molar = propane.StateAt(
            Property.Pressure, 1e5, Property.MolarEnthalpy, 700_000 * propane.MolarMass);

        Assert.AreEqual(specific.Temperature, molar.Temperature, 1e-10);
        Assert.AreEqual(specific.MassDensity, molar.MolarDensity * propane.MolarMass, 1e-12);
        Assert.AreEqual(specific[Property.MassEntropy] * propane.MolarMass, molar[Property.MolarEntropy], 1e-10);
    }

    [TestMethod]
    [DataRow(Property.Pressure, 5e5)]
    [DataRow(Property.Temperature, 300)]
    public void A_boiling_fluid_has_the_properties_of_the_equations(Property property, double value)
    {
        SurfaceModel propane = SampleSurfaces.Propane;
        foreach (double quality in new[] { 0, 0.3, 1 })
        {
            FluidState expected = propane.Source.StateAt(property, value, Property.MassQuality, quality);

            SurfaceState actual = propane.StateAt(property, value, Property.MassQuality, quality);

            Assert.AreEqual(quality, actual.VapourQuality);
            Assert.AreEqual(Phase.TwoPhase, actual.Phase);
            foreach (Property known in s_equilibrium[..^1])
            {
                Assert.AreEqual(1, actual[known] / expected[known], 1e-10, $"{known}, quality {quality}");
            }
        }
    }

    [TestMethod]
    [DataRow(Property.Pressure, Property.MassEnthalpy)]
    [DataRow(Property.Pressure, Property.MassEntropy)]
    [DataRow(Property.Temperature, Property.MassDensity)]
    public void The_quality_is_found_from_enthalpy_entropy_and_density(Property first, Property second)
    {
        SurfaceModel propane = SampleSurfaces.Propane;
        foreach (double quality in new[] { 0, 1e-6, 0.4, 1 - 1e-6, 1 })
        {
            SurfaceState boiling = propane.StateAt(Property.Pressure, 5e5, Property.MassQuality, quality);

            SurfaceState found = propane.StateAt(first, boiling[first], second, boiling[second]);

            Assert.AreEqual(quality, found.VapourQuality!.Value, 1e-9);
        }
    }

    [TestMethod]
    public void Next_to_the_saturation_curve_the_properties_approach_those_of_the_saturated_phases()
    {
        SurfaceModel propane = SampleSurfaces.Propane;
        foreach (double pressure in new[] { 1, 1e3, 1e5, 1e6, 3.5e6 })
        {
            SurfaceState liquid = propane.StateAt(Property.Pressure, pressure, Property.MassQuality, 0);
            SurfaceState vapour = propane.StateAt(Property.Pressure, pressure, Property.MassQuality, 1);

            SurfaceState colder = propane.StateAt(
                Property.Pressure, pressure, Property.Temperature, liquid.Temperature * (1 - 1e-8));
            SurfaceState warmer = propane.StateAt(
                Property.Pressure, pressure, Property.Temperature, liquid.Temperature * (1 + 1e-8));

            Assert.AreEqual(1, colder.MassDensity / liquid.MassDensity, 1e-3, $"liquid at {pressure} Pa");
            Assert.AreEqual(1, warmer.MassDensity / vapour.MassDensity, 1e-3, $"vapour at {pressure} Pa");
        }
    }

    [TestMethod]
    [DataRow(250, 2e6, Phase.Liquid)]
    [DataRow(300, 1e5, Phase.Gas)]
    [DataRow(420, 1e6, Phase.SupercriticalGas)]
    [DataRow(300, 1e7, Phase.SupercriticalLiquid)]
    [DataRow(500, 1e7, Phase.Supercritical)]
    public void A_single_phase_has_a_name_and_no_quality(double temperature, double pressure, Phase expected)
    {
        SurfaceState state = SampleSurfaces.Propane.StateAt(
            Property.Pressure, pressure, Property.Temperature, temperature);

        Assert.AreEqual(expected, state.Phase);
        Assert.IsNull(state.VapourQuality);
    }

    [TestMethod]
    public void Constants_and_description_are_those_of_the_source()
    {
        SurfaceModel propane = SampleSurfaces.Propane;

        Assert.AreEqual(propane.Source.Name, propane.Name);
        Assert.AreEqual(propane.Source.MolarMass, propane.MolarMass);
        Assert.AreEqual(
            propane.Source.Constant(Property.CriticalPressure), propane.Constant(Property.CriticalPressure));
        Assert.AreSame(propane.Source.Description, propane.Description);
    }

    [TestMethod]
    public void The_default_grid_is_that_of_the_original()
    {
        SurfaceOptions options = SurfaceOptions.Default;

        Assert.AreEqual((200, 800, 20), (options.NodesAcross, options.NodesAlong, options.Rank));
        Assert.AreEqual(CriticalPatchMode.Automatic, options.CriticalPatch.Mode);
        Assert.IsNull(options.MinimumPressure);
    }

    private static void AssertAreClose(
        FluidState expected, FluidState actual, Property[] properties, double tolerance, string message)
    {
        foreach (Property property in properties)
        {
            // Enthalpy, entropy and internal energy can be close to zero, so their differences count relative to a typical
            // size. The pressure of a liquid follows from its density only as well as the liquid is compressible, and
            // density times the square of the speed of sound tells how much the pressure rises with the density.
            double scale = property switch
            {
                Property.MassEnthalpy or Property.MassInternalEnergy => Math.Max(Math.Abs(expected[property]), 1e5),
                Property.MassEntropy => Math.Max(Math.Abs(expected[property]), 1e3),
                Property.Pressure => expected.MassDensity * Math.Pow(expected[Property.SpeedOfSound], 2),
                _ => expected[property],
            };
            Assert.AreEqual(expected[property] / scale, actual[property] / scale, tolerance, $"{property}, {message}");
        }
    }
}
