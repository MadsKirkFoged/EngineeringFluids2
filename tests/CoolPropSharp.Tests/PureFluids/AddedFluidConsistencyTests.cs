using CoolPropSharp.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Tests what the laws of thermodynamics demand of the fluids in <c>data/added-fluids</c>, and how the rest of the library deals
/// with them. The tests of all fluids, for example those of round trips, cover them as well.
/// </summary>
[TestClass]
public class AddedFluidConsistencyTests
{
    /// <summary>The names of the fluids that CoolProp does not have.</summary>
    public static IEnumerable<object[]> AddedFluids =>
        FluidIndex.Read().Where(entry => entry.Folder == "added-fluids").Select(entry => new object[] { entry.Name });

    [TestMethod]
    public void The_added_fluids_are_in_the_list_of_all_fluids()
    {
        Assert.AreEqual(11, AddedFluids.Count());
        CollectionAssert.IsSubsetOf(AddedFluids.Select(row => row[0]).ToArray(), Fluid.Names.ToArray());
        Assert.IsFalse(Fluid.Names.Any(name => name.Contains(',')), "The list of names is separated by commas.");
    }

    [TestMethod]
    [DynamicData(nameof(AddedFluids))]
    public void Liquid_and_vapour_are_in_equilibrium_from_the_triple_point_to_the_critical_point(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double gasConstant = fluid.Constant(Property.GasConstant);
        double triple = fluid.Constant(Property.TriplePointTemperature);
        double critical = fluid.Constant(Property.CriticalTemperature);
        (double previousPressure, double previousLiquid) = (0, double.PositiveInfinity);
        for (int i = 0; i <= 60; i++)
        {
            double temperature = triple + (critical * (1 - 1e-7) - triple) * (1 - Math.Pow(1 - i / 60.0, 2));
            PureFluidState liquid = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
            PureFluidState vapour = fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);
            double difference = (liquid[Property.MolarGibbsEnergy] - vapour[Property.MolarGibbsEnergy]) / (gasConstant * temperature);
            double vapourPressure = fluid.Equations.Equation.PressureAt(temperature, vapour.MolarDensity).Pressure;
            double liquidPressure = fluid.Equations.Equation.PressureAt(temperature, liquid.MolarDensity).Pressure;

            Assert.AreEqual(0, difference, 1e-9, $"Gibbs energy at {temperature} K");
            AssertAreClose(liquid.Pressure, vapourPressure, 1e-10, $"vapour pressure at {temperature} K");
            // The pressure of a cold liquid is a small difference of large terms. The equation of nitrogen trifluoride has the largest.
            Assert.AreEqual(
                liquid.Pressure, liquidPressure, 1e-10 * liquid.MolarDensity * gasConstant * temperature + 1e-10 * liquid.Pressure,
                $"liquid pressure at {temperature} K");
            Assert.IsTrue(liquid.Pressure > previousPressure && liquid.MolarDensity < previousLiquid, $"order at {temperature} K");
            (previousPressure, previousLiquid) = (liquid.Pressure, liquid.MolarDensity);
        }
    }

    /// <summary>The slope of the vapour pressure follows from the enthalpy of vaporisation: Clapeyron's equation.</summary>
    [TestMethod]
    [DynamicData(nameof(AddedFluids))]
    public void The_enthalpy_of_vaporisation_fits_to_the_slope_of_the_vapour_pressure(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        foreach (double reduced in new[] { 0.72, 0.8, 0.95 })
        {
            double temperature = reduced * fluid.Constant(Property.CriticalTemperature);
            PureFluidState At(double t, double quality) => fluid.StateAt(Property.Temperature, t, Property.MolarQuality, quality);
            double slope = (At(temperature + 0.01, 0).Pressure - At(temperature - 0.01, 0).Pressure) / 0.02;
            (PureFluidState liquid, PureFluidState vapour) = (At(temperature, 0), At(temperature, 1));

            double heat = temperature * slope * (1 / vapour.MolarDensity - 1 / liquid.MolarDensity);

            AssertAreClose(vapour[Property.MolarEnthalpy] - liquid[Property.MolarEnthalpy], heat, 1e-6, $"at {temperature} K");
        }
    }

    [TestMethod]
    [DynamicData(nameof(AddedFluids))]
    public void The_heat_capacities_are_positive_and_the_fluid_is_stable(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double triple = fluid.Constant(Property.TriplePointTemperature);
        double highest = fluid.Constant(Property.MaximumTemperature);
        double critical = fluid.Constant(Property.CriticalPressure);
        double highestPressure = fluid.Constant(Property.MaximumPressure);
        foreach (double temperature in Enumerable.Range(1, 30).Select(i => triple + (highest - triple) * i / 30))
        {
            foreach (double pressure in new[] { 0.01 * critical, 0.5 * critical, 1.5 * critical, 0.3 * highestPressure })
            {
                PureFluidState state = fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

                Assert.IsTrue(state[Property.MolarIsochoricHeatCapacity] > 0, $"cv at {temperature} K and {pressure} Pa");
                Assert.IsTrue(state[Property.MolarIsobaricHeatCapacity] > state[Property.MolarIsochoricHeatCapacity]);
                Assert.IsTrue(state.SpeedOfSound > 0);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(AddedFluids))]
    public void A_mixture_without_parameters_is_refused(string name) => Assert.ThrowsException<UnknownFluidException>(
        () => CoolProp.PropsSI("D", "T", 800, "P", 1e5, $"HEOS::{name}[0.5]&Methane[0.5]"));

    [TestMethod]
    [DataRow("NitrogenTrifluoride")]
    [DataRow("CarbonDioxide-2026")]
    [DataRow("n-Docosane")]
    [DataRow("22Dimethylbutane")]
    public void Tables_can_be_calculated(string name)
    {
        FluidModel tables = CoolProp.LoadModel($"BICUBIC&HEOS::{name}");
        PureFluidModel fluid = Fluid.LoadPure(name);
        double temperature = 0.8 * fluid.Constant(Property.CriticalTemperature);
        double pressure = 1.5 * fluid.Constant(Property.CriticalPressure);

        double density = CoolProp.PropsSI("Dmolar", "T", temperature, "P", pressure, tables);

        AssertAreClose(
            fluid.StateAt(Property.Temperature, temperature, Property.Pressure, pressure).MolarDensity, density, 1e-5);
    }
}
