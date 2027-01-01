using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>What the model answers, and what it refuses.</summary>
[TestClass]
public class Water97ModelTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property H = Property.MassEnthalpy;
    private const Property S = Property.MassEntropy;
    private const Property Q = Property.MassQuality;

    private static readonly Water97Model s_water = new();

    [TestMethod]
    [DataRow("IF97::Water")]
    [DataRow("IF97::water")]
    [DataRow("IF97::H2O")]
    public void The_backend_is_chosen_with_the_fluid_string(string fluid) =>
        AssertAreClose(997.852940, CoolProp.PropsSI("Dmass", "T", 300, "P", 3e6, fluid), 1e-8);

    [TestMethod]
    public void Other_fluids_than_water_are_unknown() => Assert.ThrowsException<UnknownFluidException>(
        () => CoolProp.PropsSI("Dmass", "T", 300, "P", 3e6, "IF97::Ammonia"));

    /// <summary>Recorded from the DLL of CoolProp 8.1.0. The critical and triple point are those of IAPWS.</summary>
    [TestMethod]
    [DataRow(Property.MolarMass, 0.018015268)]
    [DataRow(Property.GasConstant, 8.314514578968002)]
    [DataRow(Property.AcentricFactor, 0.3443682785677622)]
    [DataRow(Property.CriticalTemperature, 647.096)]
    [DataRow(Property.CriticalPressure, 22.064e6)]
    [DataRow(Property.CriticalMassDensity, 322)]
    [DataRow(Property.CriticalMolarDensity, 17873.727995609057)]
    [DataRow(Property.TriplePointTemperature, 273.16)]
    [DataRow(Property.TriplePointPressure, 611.657)]
    [DataRow(Property.MinimumTemperature, 273.15)]
    [DataRow(Property.MaximumTemperature, 1073.15)]
    [DataRow(Property.MinimumPressure, 611.657)]
    [DataRow(Property.MaximumPressure, 100e6)]
    public void The_constants_are_those_of_the_original(Property constant, double value) =>
        AssertAreClose(value, s_water.Constant(constant), 1e-13);

    [TestMethod]
    public void Molar_inputs_and_outputs_differ_by_the_molar_mass()
    {
        Water97State state = s_water.StateAt(P, 3e6, H, 3000e3);

        Water97State molar = s_water.StateAt(P, 3e6, Property.MolarEnthalpy, 3000e3 * s_water.MolarMass);

        AssertAreClose(state.Temperature, molar.Temperature, 1e-13);
        AssertAreClose(state[S] * s_water.MolarMass, molar[Property.MolarEntropy], 1e-13);
        AssertAreClose(state[Property.MassDensity] / s_water.MolarMass, molar.MolarDensity, 1e-13);
    }

    [TestMethod]
    [DataRow(273.1, 1e5, DisplayName = "too cold")]
    [DataRow(1073.2, 51e6, DisplayName = "too hot for this pressure")]
    [DataRow(2274, 1e5, DisplayName = "too hot")]
    [DataRow(300, 610, DisplayName = "too thin")]
    [DataRow(300, 101e6, DisplayName = "too dense")]
    [DataRow(double.NaN, 1e5)]
    [DataRow(300, double.PositiveInfinity)]
    public void Temperature_and_pressure_must_be_in_range(double temperature, double pressure) =>
        Assert.ThrowsException<OutOfRangeException>(() => s_water.StateAt(T, temperature, P, pressure));

    [TestMethod]
    [DataRow(P, 1e5, H, 5e6)]
    [DataRow(P, 1e5, H, -1e4)]
    [DataRow(P, 1e5, S, 2e4)]
    [DataRow(P, 101e6, H, 2e6)]
    [DataRow(P, 1e5, Q, 1.1)]
    [DataRow(P, 23e6, Q, 0.5)]
    [DataRow(T, 650, Q, 0.5)]
    [DataRow(T, 273, Q, 0.5)]
    [DataRow(H, 1e9, S, 5e3)]
    [DataRow(H, 5e6, S, 7e3)]
    [DataRow(H, 1e6, S, 8e3, DisplayName = "enthalpy and entropy of water with ice")]
    [DataRow(H, 4.3e6, S, 9e3, DisplayName = "hotter than the range")]
    [DataRow(H, 2.4e6, S, 9.3e3, DisplayName = "thinner than the range")]
    [DataRow(H, 3e5, S, 500, DisplayName = "denser than the range")]
    public void Other_inputs_must_be_in_range(Property first, double value1, Property second, double value2) =>
        Assert.ThrowsException<OutOfRangeException>(() => s_water.StateAt(first, value1, second, value2));

    [TestMethod]
    public void The_message_about_impossible_enthalpy_and_entropy_names_both()
    {
        var error = Assert.ThrowsException<OutOfRangeException>(() => s_water.StateAt(H, 5e6, S, 1000));

        StringAssert.Contains(error.Message, "an enthalpy of 5000000 J/kg and an entropy of 1000 J/(kg·K)");
    }

    /// <summary>The numbers in <see cref="EnthalpyEntropyFlash"/> follow from the equations of regions 1 and 2.</summary>
    [TestMethod]
    public void The_limits_between_the_regions_are_values_of_the_equations()
    {
        const double Hottest = WaterConstants.MinimumTemperatureOfNearCritical;
        double saturation = SaturationLine.PressureAt(Hottest);
        UniformWater[] border = [.. Enumerable.Range(0, 200_001)
            .Select(i => double.Lerp(Hottest, 863.15, i / 200_000.0))
            .Select(T => IndustrialFormulation.InRegion(
                Region.Vapour, T, RegionBoundaries.PressureBetween2And3(T)))];

        AssertAreClose(
            EnthalpyEntropyFlash.LowestEntropyOfRegion3,
            IndustrialFormulation.LiquidAt(Hottest, WaterConstants.MaximumPressure).Entropy, 1e-9);
        AssertAreClose(
            EnthalpyEntropyFlash.EntropyOfVapourAtRegion3,
            IndustrialFormulation.VapourAt(Hottest, saturation).Entropy, 1e-9);
        AssertAreClose(EnthalpyEntropyFlash.LowestEntropyBetween2And3, border.Min(water => water.Entropy), 1e-9);
        AssertAreClose(EnthalpyEntropyFlash.HighestEntropyBetween2And3, border.Max(water => water.Entropy), 1e-9);
        AssertAreClose(EnthalpyEntropyFlash.LowestEnthalpyBetween2And3, border.Min(water => water.Enthalpy), 1e-9);
        AssertAreClose(EnthalpyEntropyFlash.HighestEnthalpyBetween2And3, border.Max(water => water.Enthalpy), 1e-9);
    }

    [TestMethod]
    public void Density_is_not_a_possible_input() => Assert.ThrowsException<UnsupportedInputException>(
        () => s_water.StateAt(T, 300, Property.MassDensity, 1000));

    [TestMethod]
    public void A_mixture_has_no_heat_capacity_but_a_surface_tension()
    {
        Water97State mixture = s_water.StateAt(T, 400, Q, 0.5);
        Water97State liquid = s_water.StateAt(T, 400, Q, 0);
        Water97State compressed = s_water.StateAt(T, 400, P, 1e6);

        foreach (Property property in new[]
        {
            Property.MassIsobaricHeatCapacity, Property.MassIsochoricHeatCapacity, Property.SpeedOfSound,
            Property.Viscosity, Property.ThermalConductivity, Property.PrandtlNumber,
        })
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => mixture[property], property.ToString());
            Assert.IsTrue(liquid[property] > 0, property.ToString());
        }

        Assert.IsTrue(mixture[Property.SurfaceTension] > 0);
        Assert.ThrowsException<PropertyNotAvailableException>(() => compressed[Property.SurfaceTension]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => compressed[Property.MassQuality]);
    }

    [TestMethod]
    [DataRow(300, 1e5, Phase.Liquid)]
    [DataRow(300, 1e3, Phase.Gas)]
    [DataRow(640, 30e6, Phase.SupercriticalLiquid)]
    [DataRow(700, 1e6, Phase.SupercriticalGas)]
    [DataRow(700, 30e6, Phase.Supercritical)]
    public void The_phase_has_a_name(double temperature, double pressure, Phase phase) =>
        Assert.AreEqual(phase, s_water.StateAt(T, temperature, P, pressure).Phase);

    /// <summary>
    /// The model of humid air uses the two equations at any temperature, whichever phase water has there.
    /// </summary>
    [TestMethod]
    public void The_equations_of_liquid_and_vapour_can_be_used_on_both_sides_of_the_saturation_line()
    {
        AssertAreClose(996.5, IndustrialFormulation.LiquidAt(300, 1000).Density, 1e-3);
        AssertAreClose(0.6, IndustrialFormulation.VapourAt(373.15, 101325).Density, 1e-2);
        AssertAreClose(
            IndustrialFormulation.At(300, 1e5).IsothermalCompressibility,
            IndustrialFormulation.LiquidAt(300, 1e5).IsothermalCompressibility, 0);
    }
}
