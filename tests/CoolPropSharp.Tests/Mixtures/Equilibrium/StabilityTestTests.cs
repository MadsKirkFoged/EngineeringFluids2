using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.Mixtures.MultiFluid;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// The searches of <see cref="StabilityTest"/> stop early where they can. They must not miss a phase because of that, so they are
/// compared with a scan over all compositions.
/// </summary>
[TestClass]
public sealed class StabilityTestTests
{
    private const int StatesOfEachMixture = 300;

    [TestMethod]
    [DataRow("Methane", "Ethane")]
    [DataRow("Methane", "HydrogenSulfide")]
    [DataRow("CarbonDioxide", "Ethane")]
    [DataRow("CarbonDioxide", "n-Propane")]
    [DataRow("Methane", "n-Hexane")]
    [DataRow("R32", "R1234yf")]
    [DataRow("Ethanol", "Water")]
    public void No_better_phase_of_two_components_is_missed(string first, string second)
    {
        // The scan is coarse, so it does not see the tiniest gains. But whatever it sees must be found.
        const double ClearlyBetter = -1e-6;
        MultiFluidEquation equation = MixtureFactory.EquationOf([first, second]);
        var test = new StabilityTest(equation);
        int splits = 0;
        foreach (UniformPhase mixture in RandomMixtures(equation))
        {
            bool isUnstable = LowestDistanceOfScan(equation, mixture) < ClearlyBetter;
            UniformPhase? any = test.FindAnyBetterPhase(mixture);

            string where = $"{mixture.Point.Temperature} K, {mixture.Point.Pressure} Pa, {mixture.Composition}";
            Assert.IsTrue(any is not null || !isUnstable, $"A phase was missed at {where}.");
            Assert.AreEqual(any is not null, test.FindBetterPhases(mixture).Any(), $"Both searches disagree at {where}.");
            splits += isUnstable ? 1 : 0;
        }

        Assert.IsTrue(splits > StatesOfEachMixture / 20, $"only {splits} states split");
    }

    [TestMethod]
    [DataRow("CarbonDioxide", "Ethane")]
    [DataRow("Methane", "Ethane")]
    [DataRow("Methane", "n-Hexane")]
    public void The_short_question_for_two_phases_has_the_answer_of_the_complete_search(string first, string second)
    {
        MultiFluidEquation equation = MixtureFactory.EquationOf([first, second]);
        var test = new StabilityTest(equation);
        int pairs = 0;
        foreach (UniformPhase mixture in RandomMixtures(equation))
        {
            if (test.FindAnyBetterPhase(mixture) is { } any
                && new PhaseSplit(equation, mixture.Composition).Find(mixture, mixture, any) is { } pair)
            {
                pairs++;
                Assert.AreEqual(!test.FindBetterPhases(pair).Any(), test.IsStable(pair));
            }
        }

        Assert.IsTrue(pairs > 10, $"only {pairs} pairs");
    }

    [TestMethod]
    [DataRow("Methane", "Ethane", "n-Propane", "Nitrogen", "CarbonDioxide")]
    [DataRow("Methane", "CarbonDioxide", "HydrogenSulfide")]
    [DataRow("Methane", "n-Hexane", "Nitrogen")]
    [DataRow("R32", "R125", "R1234yf", "R134a", "CarbonDioxide")]
    [DataRow("Water", "CarbonDioxide", "Methane")]
    public void The_short_question_for_a_mixture_has_the_answer_of_the_complete_search(params string[] fluids)
    {
        MultiFluidEquation equation = MixtureFactory.EquationOf(fluids);
        var test = new StabilityTest(equation);
        foreach (UniformPhase mixture in RandomMixtures(equation))
        {
            Assert.AreEqual(
                test.FindBetterPhases(mixture).Any(),
                test.FindAnyBetterPhase(mixture) is not null,
                $"{mixture.Point.Temperature} K, {mixture.Point.Pressure} Pa, {mixture.Composition}");
        }
    }

    [TestMethod]
    public void A_third_phase_is_found_that_begins_as_a_pure_component_with_traces_of_the_others()
    {
        // The search starts from ethane with almost no methane, and the phase that it has to find contains 22 % methane.
        MultiFluidEquation equation = MixtureFactory.EquationOf(["Methane", "Ethane", "n-Propane", "Nitrogen", "CarbonDioxide"]);
        var whole = new Composition(0.1872, 0.0636, 0.0095, 0.6827, 0.057);
        UniformPhase mixture = new PhaseFactory(equation, 91.42720523095313, 21306257.47752631).MostStable(whole)!;
        var test = new StabilityTest(equation);
        PhasePair pair = new PhaseSplit(equation, whole).Find(mixture, mixture, test.FindAnyBetterPhase(mixture)!)!;

        Assert.IsFalse(test.IsStable(pair));
        Assert.ThrowsException<SolutionNotFoundException>(
            () => new PhaseEquilibrium(equation, whole).Find(pair.Temperature, pair.Pressure));
    }

    /// <summary>Mixtures as the most stable of their uniform states, half of them with little of one component.</summary>
    private static IEnumerable<UniformPhase> RandomMixtures(MultiFluidEquation equation)
    {
        const double Spread = 0.25; // Decades to both sides of the pressure at which the mixture may boil.
        var random = new Random(31);
        for (int i = 0; i < StatesOfEachMixture; i++)
        {
            int power = i % 2 == 0 ? 1 : 3;
            Composition composition = Composition.FromAmounts(
                [.. equation.Components.Select(_ => Math.Pow(0.01 + 0.98 * random.NextDouble(), power))]);
            double temperature = equation.At(composition).Equation.ReducingTemperature * (0.5 + 0.6 * random.NextDouble());
            double pressure = VapourPressureOf(composition, temperature) * Math.Pow(10, Spread * (2 * random.NextDouble() - 1));
            if (new PhaseFactory(equation, temperature, pressure).MostStable(composition) is { } mixture)
            {
                yield return mixture;
            }
        }

        // Wilson's estimate of K_i is the vapour pressure of the component divided by the pressure.
        double VapourPressureOf(Composition composition, double temperature)
        {
            const double AnyPressure = 1e5;
            double[] logRatios = WilsonEstimate.LogRatios(equation, temperature, AnyPressure);
            return AnyPressure * composition.Average(i => Math.Exp(logRatios[i]));
        }
    }

    private static double LowestDistanceOfScan(MultiFluidEquation equation, UniformPhase mixture)
    {
        const int Steps = 50;
        var phases = new PhaseFactory(equation, mixture.Point.Temperature, mixture.Point.Pressure);
        return Enumerable.Range(1, Steps - 1)
            .SelectMany(i => new[] { Side.Gas, Side.Liquid }.Select(side => phases.Create([i, Steps - i], side)))
            .OfType<UniformPhase>()
            .Min(phase => StabilityTest.DistanceOf(phase, mixture.LogReducedFugacities));
    }
}
