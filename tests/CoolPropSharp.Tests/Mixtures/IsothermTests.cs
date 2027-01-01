using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.MultiFluid;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Checks the search for the density of a uniform mixture.</summary>
[TestClass]
public sealed class IsothermTests
{
    private static readonly IMixtureAtComposition s_naturalGas = MultiFluid(["Methane", "Ethane"], 0.5, 0.5);

    [TestMethod]
    [DataRow(230.0, true)]
    [DataRow(240.0, false)]
    public void Liquid_water_is_missing_far_below_its_freezing_point(double temperature, bool isMissing)
    {
        // At 230 K, the lowest pressure of the liquid is more than 10 MPa, far above that at which a gas becomes unstable.
        var isotherm = new Isotherm(MultiFluid(["Water", "Methane"], 0.99999, 0.00001), temperature);

        Assert.AreEqual(isMissing, isotherm.IsLiquidMissingAt(1e5));
    }

    [TestMethod]
    [DataRow(1e6, 723.3761, 18_047.6835)]
    [DataRow(5e6, null, 18_496.3272)]
    public void Gas_and_liquid_have_the_densities_of_the_original(double pressure, double? gas, double? liquid)
    {
        // Recorded from the CoolProp 8.1.0 DLL with an imposed phase. At 5 MPa the gas has no density.
        var isotherm = new Isotherm(s_naturalGas, 200);

        Assert.IsTrue(isotherm.HasTwoBranches);
        AssertClose(gas, isotherm.GasDensityAt(pressure), 1e-7);
        AssertClose(liquid, isotherm.LiquidDensityAt(pressure), 1e-7);
    }

    [TestMethod]
    [DataRow(200.0)]
    [DataRow(120.0)]
    [DataRow(230.0)]
    [DataRow(262.0)]
    [DataRow(400.0)]
    public void Every_density_has_the_wanted_pressure_and_is_stable(double temperature)
    {
        var isotherm = new Isotherm(s_naturalGas, temperature);
        int found = 0;
        for (double pressure = 1e-3; pressure < 1e9; pressure *= 1.7)
        {
            foreach (double? density in (double?[])[
                isotherm.GasDensityAt(pressure), isotherm.LiquidDensityAt(pressure)])
            {
                if (density is { } value)
                {
                    var p = s_naturalGas.Equation.PressureAt(temperature, value);
                    Assert.IsTrue(p.First > 0, $"unstable at {pressure} Pa");
                    Assert.AreEqual(value, value + (pressure - p.Pressure) / p.First, 1e-11 * value);
                    found++;
                }
            }
        }

        Assert.IsTrue(found > 50, $"only {found} densities");
    }

    [TestMethod]
    public void Above_the_last_loop_there_is_only_one_density()
    {
        var isotherm = new Isotherm(s_naturalGas, 400);

        Assert.IsFalse(isotherm.HasTwoBranches);
        Assert.AreEqual(isotherm.GasDensityAt(3e7), isotherm.LiquidDensityAt(3e7));
    }

    [TestMethod]
    public void Extrema_at_very_high_density_do_not_separate_gas_from_liquid()
    {
        // The equation for this hot gas has a maximum of the pressure above three times the reducing density. The density was
        // recorded from the CoolProp 8.1.0 DLL with the phase "liquid" imposed.
        var isotherm = new Isotherm(MultiFluid(["R143a", "R22"], 0.170536, 0.829464), 700);

        Assert.IsFalse(isotherm.HasTwoBranches);
        AssertClose(4574.98751704798, isotherm.LiquidDensityAt(26_921_660.79644124), 1e-12);
    }

    [TestMethod]
    [DataRow(1e-6)]
    [DataRow(1.0)]
    [DataRow(2109.9390450401793)]
    public void The_density_of_a_thin_gas_is_found(double pressure)
    {
        IMixtureAtComposition mixture = MultiFluid(["n-Pentane", "Oxygen"], 0.598072, 0.401928);

        double density = new Isotherm(mixture, 445.8948935474227).GasDensityAt(pressure)!.Value;

        double ideal = pressure / (mixture.Equation.GasConstant * 445.8948935474227);
        AssertClose(ideal, density, 1e-6 * Math.Max(1, pressure));
    }

    [TestMethod]
    public void The_stable_phase_is_the_one_with_the_lower_Gibbs_energy()
    {
        var isotherm = new Isotherm(s_naturalGas, 200);
        double GibbsEnergy(double? density) =>
            s_naturalGas.Equation.At(200, density!.Value)[Property.MolarGibbsEnergy];

        // Between these two pressures the more stable phase changes.
        foreach (double pressure in (double[])[0.3e6, 1e6])
        {
            double? gas = isotherm.GasDensityAt(pressure);
            double? liquid = isotherm.LiquidDensityAt(pressure);
            double? expected = GibbsEnergy(gas) < GibbsEnergy(liquid) ? gas : liquid;

            Assert.AreEqual(expected, isotherm.StableDensityAt(pressure));
        }
    }

    [TestMethod]
    public void A_phase_that_cannot_exist_is_refused()
    {
        var isotherm = new Isotherm(s_naturalGas, 200);

        Assert.ThrowsException<SolutionNotFoundException>(() => isotherm.DensityAt(5e6, Phase.Gas));
        Assert.ThrowsException<SolutionNotFoundException>(() => isotherm.StableDensityAt(1e12));
        Assert.ThrowsException<UnsupportedInputException>(() => isotherm.DensityAt(1e6, Phase.TwoPhase));
    }

    [TestMethod]
    [DataRow(Phase.Supercritical, 723.3761)]
    [DataRow(Phase.SupercriticalGas, 723.3761)]
    [DataRow(Phase.SupercriticalLiquid, 18_047.6835)]
    public void Supercritical_phases_select_the_side_they_are_closer_to(Phase phase, double density)
    {
        // Recorded from the CoolProp 8.1.0 DLL at 200 K, where two densities exist.
        AssertClose(density, new Isotherm(s_naturalGas, 200).DensityAt(1e6, phase), 1e-7);
    }

    [TestMethod]
    public void The_curve_can_be_followed_in_small_steps_from_a_known_density()
    {
        var isotherm = new Isotherm(s_naturalGas, 200);
        double liquid = isotherm.LiquidDensityAt(5e6)!.Value;

        double? next = isotherm.DensityNear(5.1e6, liquid);

        AssertClose(isotherm.LiquidDensityAt(5.1e6), next, 1e-11);
    }

    [TestMethod]
    public void An_equation_with_a_formula_for_the_density_gives_the_same_answers()
    {
        // The van der Waals equation returns all densities at once. Without this formula, the general search is used.
        IMixtureAtComposition mixture = new VanDerWaalsMixture().At(new Composition(0.5, 0.3, 0.2));
        var isotherm = new Isotherm(mixture, 200);
        double pressure = mixture.Equation.PressureAt(200, 1_000).Pressure;

        double[] all = [.. mixture.SolveForDensities(200, pressure)!.Value];

        Assert.AreEqual(all[0], isotherm.GasDensityAt(pressure));
        Assert.AreEqual(all[^1], isotherm.LiquidDensityAt(pressure));
    }

    private static MultiFluidAtComposition MultiFluid(string[] names, params double[] fractions) =>
        MixtureFactory.EquationOf(names, fractions);

    private static void AssertClose(double? expected, double? actual, double tolerance)
    {
        Assert.AreEqual(expected is null, actual is null, $"expected {expected}, but got {actual}");
        if (expected is { } value)
        {
            Assert.AreEqual(value, actual!.Value, tolerance * value);
        }
    }
}
