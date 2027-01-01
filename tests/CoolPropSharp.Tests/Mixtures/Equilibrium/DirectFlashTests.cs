using System.Globalization;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// The short way to a state must end at the same state as the thorough search. Where it cannot be sure, it must say so.
/// </summary>
[TestClass]
public sealed class DirectFlashTests
{
    private static readonly (Property First, Property Second)[] s_pairs =
    [
        (Property.Pressure, Property.MolarDensity),
        (Property.Pressure, Property.MolarEnthalpy),
        (Property.Pressure, Property.MolarEntropy),
        (Property.Pressure, Property.MolarInternalEnergy),
        (Property.Temperature, Property.MolarDensity),
        (Property.MolarDensity, Property.MolarEnthalpy),
        (Property.MolarDensity, Property.MolarEntropy),
        (Property.MolarDensity, Property.MolarInternalEnergy),
        (Property.MolarEnthalpy, Property.MolarEntropy),
        (Property.MolarEntropy, Property.MolarInternalEnergy),
    ];

    [TestMethod]
    [DataRow("R32 0.215 R1234yf 0.785")]
    [DataRow("CarbonDioxide 0.7 n-Propane 0.3")]
    [DataRow("Methane 0.9 Nitrogen 0.06 Ethane 0.04")]
    [DataRow("Ethanol 0.5 Water 0.5")]
    public void It_finds_the_state_of_the_thorough_search(string text)
    {
        const int Count = 12;
        Mixture mixture = Parse(text);
        var random = new Random(3);
        (int asked, int found) = (0, 0);
        foreach (StableState state in Enumerable.Range(0, Count).Select(i => mixture.AtRandom(random, isBoiling: i % 2 == 0)))
        {
            foreach ((Property first, Property second) in s_pairs)
            {
                var a = new KnownProperty(first, state[first]);
                var b = new KnownProperty(second, state[second]);
                asked++;
                if (mixture.Direct.TryFind(a, b) is { } direct)
                {
                    found++;
                    AssertSame(mixture.Solver.SearchThoroughly(a, b), direct, $"{text} with {a} and {b}");
                }
            }
        }

        Assert.IsTrue(found > 0.85 * asked, $"Only {found} of {asked} states were found directly.");
    }

    /// <summary>
    /// At constant entropy, the internal energy of a liquid hardly changes with density, so Newton's method does not find this state.
    /// </summary>
    [TestMethod]
    public void What_it_does_not_find_is_left_to_the_thorough_search()
    {
        Mixture mixture = Parse("R32 0.215 R1234yf 0.785");
        StableState state = mixture.Equilibrium.Find(230, 1e6);
        var entropy = new KnownProperty(Property.MolarEntropy, state[Property.MolarEntropy]);
        var internalEnergy = new KnownProperty(Property.MolarInternalEnergy, state[Property.MolarInternalEnergy]);
        Assert.IsNull(mixture.Direct.TryFind(entropy, internalEnergy), "Choose a state that is still difficult.");

        MixtureFlashResult found = mixture.Solver.Solve(
            entropy.Property, entropy.Value, internalEnergy.Property, internalEnergy.Value, imposedPhase: null);

        Assert.AreEqual(230, found.Overall.Temperature, 1e-6);
        Assert.AreEqual(state.Point.Density, found.Overall.Density, 1e-6 * state.Point.Density);
    }

    /// <summary>
    /// A uniform state with both properties exists, but the mixture takes a different one, which has two phases.
    /// </summary>
    [TestMethod]
    public void A_uniform_state_that_is_not_stable_is_not_returned()
    {
        Mixture mixture = Parse("R32 0.215 R1234yf 0.785");
        double temperature = 280;
        double density = mixture.At.DensityBetweenGasAndLiquid;

        StableState? found = mixture.Direct.TryFind(
            new KnownProperty(Property.Temperature, temperature), new KnownProperty(Property.MolarDensity, density));

        Assert.IsNotNull(found?.Pair);
        Assert.AreEqual(density, found.Point.Density, 1e-9 * density);
    }

    /// <summary>
    /// Water has its highest density at 277 K, so a pressure and a density can belong to two temperatures. The warmer one is returned.
    /// </summary>
    [TestMethod]
    [DataRow(270.0)]
    [DataRow(284.0)]
    public void Of_two_liquids_with_the_same_density_the_warmer_one_is_returned(double temperature)
    {
        Mixture mixture = Parse("Ammonia 0.001 Water 0.999");
        StableState state = mixture.Equilibrium.Find(temperature, 1e5);
        var pressure = new KnownProperty(Property.Pressure, 1e5);
        var density = new KnownProperty(Property.MolarDensity, state.Point.Density);

        StableState thorough = mixture.Solver.SearchThoroughly(pressure, density);

        Assert.IsTrue(thorough.Point.Temperature > 277);
        if (mixture.Direct.TryFind(pressure, density) is { } direct)
        {
            AssertSame(thorough, direct, $"the density at {temperature} K");
        }
    }

    /// <summary>
    /// Below the freezing point of carbon dioxide, its equation has a boiling mixture that contracts when it is heated. The same pressure
    /// and density belong to 191.0 K and to 203.9 K.
    /// </summary>
    [TestMethod]
    public void Of_two_boiling_mixtures_with_the_same_density_the_same_one_is_returned()
    {
        Mixture mixture = Parse("CarbonDioxide 0.95 Nitrogen 0.05");
        StableState state = mixture.Equilibrium.Find(190.98709102731465, 3758471.4943464734);
        var pressure = new KnownProperty(Property.Pressure, state.Point.Pressure);
        var density = new KnownProperty(Property.MolarDensity, state.Point.Density);

        StableState thorough = mixture.Solver.SearchThoroughly(pressure, density);

        if (mixture.Direct.TryFind(pressure, density) is { } direct)
        {
            AssertSame(thorough, direct, $"thorough: {thorough.Point}, direct: {direct.Point}");
        }
    }

    [TestMethod]
    [DataRow(Property.Temperature, Property.MolarEnthalpy)]
    [DataRow(Property.Temperature, Property.MolarEntropy)]
    [DataRow(Property.Temperature, Property.Pressure)]
    [DataRow(Property.MolarEnthalpy, Property.MolarInternalEnergy)]
    [DataRow(Property.Pressure, Property.MassQuality)]
    public void Properties_that_can_belong_to_several_states_are_left_to_other_searches(Property first, Property second) =>
        Assert.IsFalse(DirectFlash.IsUnambiguous(first, second));

    private static void AssertSame(StableState expected, StableState actual, string where)
    {
        const double Tolerance = 1e-7; // At a bubble point, two energies determine the density hardly better than this.
        Assert.AreEqual(expected.Pair is null, actual.Pair is null, where);
        Assert.AreEqual(1, actual.Point.Temperature / expected.Point.Temperature, Tolerance, where);
        Assert.AreEqual(1, actual.Point.Density / expected.Point.Density, Tolerance, where);
        Assert.AreEqual(expected.Pair?.Quality ?? 0, actual.Pair?.Quality ?? 0, Tolerance, where);
    }

    private static Mixture Parse(string text)
    {
        string[] words = text.Split(' ');
        string[] names = [.. words.Where((_, i) => i % 2 == 0)];
        double[] fractions = [.. words.Where((_, i) => i % 2 == 1).Select(word => double.Parse(word, CultureInfo.InvariantCulture))];
        return new Mixture(MixtureFactory.EquationOf(names), new Composition(fractions));
    }

    /// <summary>Both ways to a state of one mixture.</summary>
    private sealed class Mixture(IMixtureEquation equation, Composition composition)
    {
        private readonly double _criticalTemperature = composition.Average(i => equation.Components[i].CriticalTemperature);
        private readonly double _criticalPressure = composition.Average(i => equation.Components[i].CriticalPressure);

        public IMixtureAtComposition At { get; } = equation.At(composition);

        public DirectFlash Direct { get; } = new(equation, composition, UniformFlash.Create(equation, composition));

        public MixtureSolver Solver { get; } = new(equation, composition, MixtureOptions.Default);

        public PhaseEquilibrium Equilibrium { get; } = new(equation, composition);

        /// <summary>A state of one or two phases at a usual temperature and pressure.</summary>
        public StableState AtRandom(Random random, bool isBoiling)
        {
            double pressure = _criticalPressure * Math.Pow(10, -2 + 1.6 * random.NextDouble());
            return isBoiling
                ? new StableState(new QualityFlash(equation, composition).AtPressure(pressure, random.NextDouble()))
                : Equilibrium.Find(_criticalTemperature * (0.7 + 0.7 * random.NextDouble()), pressure);
        }
    }
}
