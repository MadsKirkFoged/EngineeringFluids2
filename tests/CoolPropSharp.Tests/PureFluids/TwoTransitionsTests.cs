using CoolPropSharp.Helmholtz;
using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Checks <see cref="TwoTransitions"/> with the equation of Xiang and Deiters. For many fluids its isotherms have two loops close
/// to the critical point.
/// </summary>
[TestClass]
public sealed class TwoTransitionsTests
{
    /// <summary>The comparison of all phases takes a hundred times as long as the usual search.</summary>
    [TestMethod]
    [DataRow("n-Propane")]
    [DataRow("Water")]
    [DataRow("Toluene")]
    [DataRow("CarbonDioxide")]
    public void A_fluid_with_one_transition_needs_no_comparison(string name)
    {
        PureFluidEquations fluid = Load(name);
        var transitions = new TwoTransitions(fluid.Equation, fluid.Limits);

        foreach (double part in new[] { 0.986, 0.99, 0.995, 0.999, 0.9999 })
        {
            Assert.IsFalse(transitions.AreNear(part * fluid.Limits.CriticalTemperature), $"{name} at {part}");
        }
    }

    /// <summary>
    /// The loops are counted here on the isotherms themselves. Next to the ends of the range the answer does not matter.
    /// </summary>
    [TestMethod]
    public void Phases_are_compared_exactly_where_there_are_two_loops()
    {
        const int Temperatures = 60;
        const double Lowest = 0.9855;
        const double Beside = 5e-5;
        int fluidsWithTwoLoops = 0;
        Parallel.ForEach(Fluid.Names, new ParallelOptions { MaxDegreeOfParallelism = 3 }, name =>
        {
            PureFluidEquations fluid = Load(name);
            var transitions = new TwoTransitions(fluid.Equation, fluid.Limits);
            bool hasTwoLoops = false;
            for (int i = 0; i < Temperatures; i++)
            {
                double temperature = (Lowest + (1 - Lowest) * i / Temperatures) * fluid.Limits.CriticalTemperature;
                int loops = CountLoops(fluid, temperature);
                hasTwoLoops |= loops == 2;
                if (CountLoops(fluid, temperature * (1 - Beside)) == loops
                    && CountLoops(fluid, temperature * (1 + Beside)) == loops)
                {
                    Assert.AreEqual(loops == 2, transitions.AreNear(temperature), $"{name} at {temperature} K");
                }
            }

            Interlocked.Add(ref fluidsWithTwoLoops, hasTwoLoops ? 1 : 0);
        });

        Assert.IsTrue(fluidsWithTwoLoops > 40, $"Only {fluidsWithTwoLoops} fluids have two loops.");
    }

    /// <summary>
    /// The expected densities have the given pressure, and no other density with this pressure has a lower Gibbs energy. They
    /// come from a separate search in small steps.
    /// </summary>
    [TestMethod]
    [DataRow("Methanol", 516.6180575268938, 7964951.0622, 14605.147111582803)]
    [DataRow("Ethanol", 517.1859521515644, 6326083.354537463, 5339.554065320271)]
    [DataRow("D4", 588.4419742200752, 1344777.570469344, 1054.221746366724)]
    public void The_stable_phase_is_found_from_every_pair_of_inputs(
        string name, double temperature, double pressure, double density)
    {
        PureFluidModel fluid = Fluid.LoadPure(name).WithEquation(GeneralisedEquation.XiangDeiters);

        PureFluidState state = fluid.StateAt(T, temperature, P, pressure);

        Close.AssertAreClose(density, state.MolarDensity, 1e-9);
        foreach ((Property first, Property second) in new[]
            { (P, H), (P, S), (P, U), (P, Rho), (T, H), (T, S), (T, U), (Rho, H), (Rho, S), (Rho, U), (H, S) })
        {
            PureFluidState found = fluid.StateAt(first, state[first], second, state[second]);
            string pair = $"{first} and {second}";
            Close.AssertAreClose(temperature, found.Temperature, 1e-7, pair);
            Close.AssertAreClose(density, found.MolarDensity, 1e-5, pair);
        }
    }

    [TestMethod]
    public void Pressure_and_temperature_lead_to_the_phase_with_the_lowest_Gibbs_energy() =>
        Parallel.ForEach(Fluid.Names, new ParallelOptions { MaxDegreeOfParallelism = 3 }, name =>
        {
            PureFluidModel fluid = Fluid.LoadPure(name).WithEquation(GeneralisedEquation.XiangDeiters);
            foreach (double part in new[] { 0.986, 0.99, 0.9935, 0.9955, 0.997, 0.9985, 0.9995 })
            {
                double temperature = part * fluid.Constant(Property.CriticalTemperature);
                double boiling = fluid.StateAt(T, temperature, Q, 1).Pressure;
                foreach (double factor in new[] { 0.98, 0.995, 0.998, 0.9995, 1.001, 1.005, 1.02, 1.1 })
                {
                    AssertIsStable(fluid, temperature, factor * boiling);
                }
            }
        });

    /// <summary>
    /// The pressure falls only over a small range of density here. A search in steps of 2 % passed over it and returned the
    /// other phase.
    /// </summary>
    [TestMethod]
    [DataRow("MethylLinolenate", 787.5058467223197, 1609346.6147686923, 1108.701)]
    [DataRow("MethylLinolenate", 787.5067132547862, 1609371.9561155748, 1108.875)]
    [DataRow("n-Heptane", 540.0108268044704, 2738409.0439525633, 2027.982)]
    [DataRow("MD3M", 630.2067236970533, 938341.1880829533, 585.9116)]
    [DataRow("R410A", 344.2437113207296, 4867352.551798373, 7257.280)]
    public void A_narrow_loop_is_not_overlooked(string name, double temperature, double pressure, double density)
    {
        PureFluidModel fluid = Fluid.LoadPure(name).WithEquation(GeneralisedEquation.XiangDeiters);

        Close.AssertAreClose(density, fluid.StateAt(T, temperature, P, pressure).MolarDensity, 1e-6);
        AssertIsStable(fluid, temperature, pressure, step: 1.0002);
    }

    private static PureFluidEquations Load(string name) =>
        Fluid.LoadPure(name).WithEquation(GeneralisedEquation.XiangDeiters).Equations;

    /// <summary>Counts the ranges of density in which the pressure falls.</summary>
    private static int CountLoops(PureFluidEquations fluid, double temperature)
    {
        const int Points = 600;
        EquationAtTemperature isotherm = fluid.Equation.AtTemperature(temperature);
        bool[] falls = [.. Enumerable.Range(0, Points + 1)
            .Select(i => (0.4 + 1.2 * i / Points) * fluid.Limits.CriticalDensity)
            .Select(density => isotherm.PressureAt(density).First < 0)];
        return Enumerable.Range(1, Points).Count(i => falls[i] && !falls[i - 1]);
    }

    /// <summary>
    /// No other density may have a lower value of a + p·v than the state, for which this is the Gibbs energy.
    /// </summary>
    private static void AssertIsStable(PureFluidModel fluid, double temperature, double pressure, double step = 1.005)
    {
        EquationAtTemperature isotherm = fluid.Equations.Equation.AtTemperature(temperature);
        double thermalEnergy = fluid.Constant(Property.GasConstant) * temperature;
        double EnergyAt(double density) =>
            isotherm.ResidualAt(density).Value + Math.Log(density) + pressure / (density * thermalEnergy);

        PureFluidState state = fluid.StateAt(T, temperature, P, pressure);

        double expected = EnergyAt(state.MolarDensity);
        double critical = fluid.Constant(Property.CriticalMolarDensity);
        for (double density = 0.05 * critical; density < 2.8 * critical; density *= step)
        {
            Assert.IsTrue(
                EnergyAt(density) > expected - 1e-9,
                $"{fluid.Name} at {temperature} K and {pressure} Pa: {state.MolarDensity} instead of {density} mol/m³");
        }
    }
}
