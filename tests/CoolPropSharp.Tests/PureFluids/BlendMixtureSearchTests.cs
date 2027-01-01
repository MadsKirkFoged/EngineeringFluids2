using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Equilibrium;
using CoolPropSharp.PureFluids.Flashes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// The fast search for boiling blends must find the usual mixtures itself, and leave all others to the thorough search.
/// </summary>
[TestClass]
public sealed class BlendMixtureSearchTests
{
    /// <summary>All blends of the library that are treated as one fluid.</summary>
    public static IEnumerable<object[]> Blends =>
        [["Air"], ["R404A"], ["R407C"], ["R410A"], ["R507A"], ["SES36"]];

    [TestMethod]
    [DynamicData(nameof(Blends))]
    public void A_mixture_is_found_from_its_density_and_an_energy(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        var search = new BlendMixtureSearch(fluid.Equations);
        foreach (PureFluidState wanted in Mixtures(fluid, reducedPressures: [0.02, 0.3, 0.8], qualities: [0.01, 0.4, 0.95]))
        {
            foreach (Property energy in new[] { H, S, U })
            {
                AssertIsSame(wanted, search.FindByDensity(wanted.MolarDensity, energy, wanted[energy]), $"{wanted}, {energy}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Blends))]
    public void A_mixture_is_found_from_enthalpy_and_entropy(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        var search = new BlendMixtureSearch(fluid.Equations);
        foreach (PureFluidState wanted in Mixtures(fluid, reducedPressures: [0.02, 0.3, 0.8], qualities: [0.4, 0.7, 0.95]))
        {
            AssertIsSame(wanted, search.FindByEntropy(wanted[H], wanted[S]), $"{wanted}");
        }
    }

    /// <summary>
    /// With few bubbles two mixtures can have the same enthalpy and entropy. The thorough search returns the one with the lower pressure,
    /// so the fast one must return the same one or none.
    /// </summary>
    [TestMethod]
    [DataRow("SES36", 0.02, 0.01)]
    [DataRow("SES36", 0.1, 0.03)]
    [DataRow("R407C", 0.02, 0.01)]
    [DataRow("Air", 0.1, 0.003)]
    public void The_second_one_of_two_mixtures_is_never_returned(
        string name, double reducedPressure, double quality)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        PureFluidEquations equations = fluid.Equations;
        PureFluidState mixture = Mixtures(fluid, [reducedPressure], [quality]).Single();
        double QualityOf(SaturatedPhases phases) => equations.QualityOf(phases, S, mixture[S]);
        SaturatedPhases first = equations.Saturation
            .FindMixtures(phases => new TwoPhaseProperties(equations.Equation, phases, QualityOf(phases))[H] - mixture[H])
            .First(phases => QualityOf(phases) is > 0 and < 1);

        FlashResult? found = new BlendMixtureSearch(equations).FindByEntropy(mixture[H], mixture[S]);

        AssertAreClose(first.Liquid.Pressure, found?.Pressure ?? first.Liquid.Pressure, 1e-9);
    }

    [TestMethod]
    [DynamicData(nameof(Blends))]
    public void A_single_phase_is_not_taken_for_a_mixture(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        var search = new BlendMixtureSearch(fluid.Equations);
        double critical = fluid.Constant(Property.CriticalTemperature);
        double pressure = 0.3 * fluid.Constant(Property.CriticalPressure);
        foreach (double reducedTemperature in new[] { 0.7, 1.05, 1.3 })
        {
            PureFluidState uniform = fluid.StateAt(T, reducedTemperature * critical, P, pressure);

            Assert.IsNull(search.FindByDensity(uniform.MolarDensity, H, uniform[H]), $"{reducedTemperature}");
            Assert.IsNull(search.FindByEntropy(uniform[H], uniform[S]), $"{reducedTemperature}");
        }
    }

    /// <summary>
    /// Close to the critical point, and with only a trace of one phase, curves and equation do not fit well enough for a decision.
    /// </summary>
    [TestMethod]
    [DataRow("R410A", 0.97, 0.5)]
    [DataRow("R404A", 0.95, 0.3)]
    [DataRow("Air", 0.3, 1e-6)]
    [DataRow("R507A", 0.3, 1 - 1e-6)]
    public void A_difficult_mixture_is_found_by_the_thorough_search(string name, double reducedPressure, double quality)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        PureFluidState wanted = Mixtures(fluid, [reducedPressure], [quality]).Single();
        var search = new BlendMixtureSearch(fluid.Equations);

        Assert.IsNull(search.FindByDensity(wanted.MolarDensity, U, wanted[U]));
        Assert.IsNull(search.FindByEntropy(wanted[H], wanted[S]));

        PureFluidState byDensity = fluid.StateAt(Rho, wanted.MolarDensity, U, wanted[U]);
        AssertAreClose(wanted.Temperature, byDensity.Temperature, 1e-8);
        AssertAreClose(wanted.Pressure, byDensity.Pressure, 1e-7);

        // With a trace of vapour, the liquid alone can have the same enthalpy and entropy under a slightly higher pressure.
        PureFluidState byEntropy = fluid.StateAt(H, wanted[H], S, wanted[S]);
        AssertAreClose(wanted.Temperature, byEntropy.Temperature, 1e-6);
        AssertAreClose(wanted[H], byEntropy[H], 1e-9);
        AssertAreClose(wanted[S], byEntropy[S], 1e-9);
    }

    [TestMethod]
    [DynamicData(nameof(Blends))]
    public void The_pressures_at_a_temperature_are_those_of_the_phases(string name)
    {
        SaturationCurve curve = Fluid.LoadPure(name).Equations.Saturation;
        double temperature = 0.8 * Fluid.LoadPure(name).Constant(Property.CriticalTemperature);

        SaturatedPhases phases = curve.AtTemperature(temperature);

        Assert.AreEqual((phases.Liquid.Pressure, phases.Vapour.Pressure), curve.PressuresAt(temperature));
        Assert.AreEqual(temperature, phases.Liquid.Isotherm?.Temperature);
        Assert.AreSame(phases.Liquid.Isotherm, phases.Vapour.Isotherm);
    }

    private static IEnumerable<PureFluidState> Mixtures(PureFluidModel fluid, double[] reducedPressures, double[] qualities) =>
        from reducedPressure in reducedPressures
        from quality in qualities
        select fluid.StateAt(P, reducedPressure * fluid.Equations.Limits.HighestSaturationPressure, Q, quality);

    private static void AssertIsSame(PureFluidState wanted, FlashResult? found, string what)
    {
        Assert.IsNotNull(found?.Boiling, what);
        AssertAreClose(wanted.Temperature, found.Temperature, 1e-10, what);
        AssertAreClose(wanted.Pressure, found.Pressure, 1e-9, what);
        AssertAreClose(wanted.MolarDensity, found.Density, 1e-8, what);
    }
}
