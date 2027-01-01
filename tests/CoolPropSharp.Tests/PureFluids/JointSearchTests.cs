using CoolPropSharp.Helmholtz;
using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Flashes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// The fast searches start from a nearby state. They must find the state itself, and leave the difficult cases to the slower
/// searches, so what is checked here is that the usual cases do not need those.
/// </summary>
[TestClass]
public sealed class JointSearchTests
{
    [TestMethod]
    [DataRow("Water")]
    [DataRow("CarbonDioxide")]
    [DataRow("Ammonia")]
    [DataRow("n-Propane")]
    [DataRow("R134a")]
    public void A_liquid_and_a_gas_are_found_from_the_boiling_state_of_the_same_pressure(string name)
    {
        PureFluidEquations fluid = Fluid.LoadPure(name).Equations;
        double critical = fluid.Limits.CriticalTemperature;
        SaturatedPhases phases = fluid.Saturation.AtTemperature(0.85 * critical);
        foreach ((PhasePoint start, Phase phase, double change) in new[]
            { (phases.Liquid, Phase.Liquid, -0.08), (phases.Liquid, Phase.Liquid, -0.001),
              (phases.Vapour, Phase.Gas, 0.001), (phases.Vapour, Phase.Gas, 0.5) })
        {
            EquationAtTemperature isotherm = fluid.Equation.AtTemperature(start.Temperature + change * critical);
            HomogeneousState wanted = isotherm.StateAt(fluid.Densities.Solve(isotherm, start.Pressure, phase));
            foreach (Property property in new[] { H, S, U })
            {
                HomogeneousState? found = JointSearch.Find(
                    fluid.Equation,
                    fluid.Equation.At(start.Temperature, start.Density),
                    start.Pressure,
                    property,
                    wanted[property]);

                Assert.IsNotNull(found, $"{property}, {phase}, {change}");
                Close.AssertAreClose(wanted.Temperature, found.Temperature, 1e-10, $"{property}, {phase}, {change}");
                Close.AssertAreClose(wanted.Density, found.Density, 1e-9, $"{property}, {phase}, {change}");
            }
        }
    }

    [TestMethod]
    public void An_impossible_value_gives_no_state()
    {
        PureFluidEquations fluid = Fluid.LoadPure("n-Propane").Equations;
        HomogeneousState start = fluid.Equation.At(300, 40);

        Assert.IsNull(JointSearch.Find(fluid.Equation, start, start.Pressure, H, double.NaN));
        Assert.IsNull(JointSearch.Find(fluid.Equation, start, start.Pressure, H, -1e9));
    }

    /// <summary>Around these states the heat capacity has its highest peak, so a search easily goes astray.</summary>
    [TestMethod]
    [DataRow("CarbonDioxide")]
    [DataRow("Water")]
    [DataRow("Ethane")]
    public void A_state_just_above_the_critical_pressure_is_found(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double critical = fluid.Constant(Property.CriticalTemperature);
        foreach (double reducedPressure in new[] { 1.001, 1.01, 1.1, 1.5, 4 })
        {
            foreach (double reducedTemperature in new[] { 0.8, 0.95, 0.999, 1.0005, 1.02, 1.3, 1.7 })
            {
                PureFluidState wanted = fluid.StateAt(
                    T, reducedTemperature * critical, P, reducedPressure * fluid.Constant(Property.CriticalPressure));
                foreach (Property property in new[] { H, S, U })
                {
                    PureFluidState found = fluid.StateAt(P, wanted.Pressure, property, wanted[property]);

                    string what = $"{property}, {reducedPressure}, {reducedTemperature}";
                    Close.AssertAreClose(wanted.Temperature, found.Temperature, 1e-8, what);
                    Close.AssertAreClose(wanted.MolarDensity, found.MolarDensity, 1e-6, what);
                }
            }
        }
    }

    [TestMethod]
    [DataRow("Water")]
    [DataRow("CarbonDioxide")]
    [DataRow("n-Butane")]
    public void Enthalpy_and_entropy_tell_a_boiling_fluid_from_its_neighbours(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        foreach (double reducedPressure in new[] { 0.2, 0.6, 0.9, 0.99 })
        {
            double pressure = reducedPressure * fluid.Constant(Property.CriticalPressure);
            PureFluidState boiling = fluid.StateAt(P, pressure, Q, 0);
            foreach (double quality in new[] { -0.01, 0.01, 0.5, 0.99, 1.01 })
            {
                double heat = fluid.StateAt(P, pressure, Q, 1)[H] - boiling[H];
                PureFluidState wanted = fluid.StateAt(P, pressure, H, boiling[H] + quality * heat);

                PureFluidState found = fluid.StateAt(H, wanted[H], S, wanted[S]);

                Assert.AreEqual(wanted.Phase, found.Phase, $"{reducedPressure}, {quality}");
                Close.AssertAreClose(wanted.Temperature, found.Temperature, 1e-8, $"{reducedPressure}, {quality}");
                Close.AssertAreClose(wanted.MolarDensity, found.MolarDensity, 1e-6, $"{reducedPressure}, {quality}");
            }
        }
    }

    /// <summary>A state calculates some of its values when they are asked for, and models remember a few of them.</summary>
    [TestMethod]
    public void One_state_can_be_read_by_many_threads()
    {
        PureFluidModel fluid = Fluid.LoadPure("CarbonDioxide");
        Property[] properties =
            [H, S, Property.MolarIsobaricHeatCapacity, Property.Viscosity, Property.ThermalConductivity];
        double[][] expected = [.. Enumerable.Range(0, 20).Select(i => ValuesOf(StateNumber(i)))];
        for (int i = 0; i < expected.Length; i++)
        {
            PureFluidState shared = StateNumber(i);
            Parallel.For(0, 32, _ => CollectionAssert.AreEqual(expected[i], ValuesOf(shared)));
        }

        PureFluidState StateNumber(int i) => fluid.StateAt(T, 310 + i, P, 8e6);
        double[] ValuesOf(PureFluidState state) => [.. properties.Select(property => state[property])];
    }
}
