using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.Residual;
using CoolPropSharp.Mixtures.MultiFluid;
using CoolPropSharp.Numerics;
using CoolPropSharp.Tests.Mixtures;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Helmholtz;

/// <summary>
/// An equation of state rearranges its terms to be fast. The result must be the same as that of the terms one by one.
/// </summary>
[TestClass]
public sealed class PreparedEnergyTests
{
    private const double Tolerance = 1e-11;

    /// <summary>The last two are close to a critical point, where some equations have singular terms.</summary>
    private static readonly (double Tau, double Delta)[] s_points =
        [(1.4, 0.4), (0.8, 1.5), (1.1, 2.2), (0.3, 1e-6), (1.9, 2.9), (1, 1), (1.001, 0.99)];

    private static readonly string[][] s_mixtures =
    [
        ["Methane", "Water", "CarbonDioxide", "Nitrogen"], // The departure functions have terms of GERG-2008,
        ["R32", "R125", "R134a"], // and these have ordinary Gaussian ones.
        ["Methane", "Ethane", "Hydrogen", "Helium"],
        ["CarbonDioxide", "Water"], // Both have singular terms.
    ];

    [TestMethod]
    public void The_prepared_equation_of_every_fluid_equals_the_sum_of_its_terms()
    {
        Parallel.ForEach(FluidLibrary.Shipped.Names, name =>
        {
            HelmholtzEnergy energy = HelmholtzEnergyFactory.CreateResidual(FluidLibrary.Shipped.Find(name).EquationOfState);
            PreparedEnergy prepared = energy.Prepare();
            foreach ((double tau, double delta) in s_points)
            {
                AssertAllCalculationsAgree(energy.At(tau, delta), Magnitude(energy, tau, delta), prepared, tau, delta, name);
            }
        });
    }

    [TestMethod]
    public void The_prepared_equation_of_a_mixture_equals_the_weighted_sum_of_its_parts()
    {
        foreach (string[] names in s_mixtures)
        {
            double[] fractions = [.. names.Select((_, i) => (i + 1) / (names.Length * (names.Length + 1) / 2.0))];
            MultiFluidEquation equation = MixtureFactory.EquationOf(names);
            HelmholtzEnergy[] parts =
                [.. equation.PureEquations.Select(pure => pure.Residual), .. equation.Departures.Select(pair => pair.Function)];
            double[] weights =
                [.. fractions, .. equation.Departures.Select(pair => fractions[pair.First] * fractions[pair.Second])];
            PreparedEnergy prepared = equation.ResidualParts.WeightedBy(weights);

            foreach ((double tau, double delta) in s_points)
            {
                var expected = new HelmholtzDerivatives();
                double magnitude = 0;
                foreach ((HelmholtzEnergy part, double weight) in parts.Zip(weights))
                {
                    expected.Add(part.At(tau, delta), weight);
                    magnitude += weight * Magnitude(part, tau, delta);
                }

                AssertAllCalculationsAgree(expected, magnitude, prepared, tau, delta, string.Join(" ", names));
            }
        }
    }

    /// <summary>A derivative by a mole fraction is made of single components and departure functions.</summary>
    [TestMethod]
    public void The_parts_of_a_prepared_mixture_are_those_without_their_weights()
    {
        foreach (string[] names in s_mixtures)
        {
            MultiFluidEquation equation = MixtureFactory.EquationOf(names);
            HelmholtzEnergy[] parts =
                [.. equation.PureEquations.Select(pure => pure.Residual), .. equation.Departures.Select(pair => pair.Function)];

            // The part without any weight does not count in the sum, but it is asked for all the same.
            PreparedEnergy prepared = equation.ResidualParts.WeightedBy([.. parts.Select((_, i) => 0.1 * i)]);
            foreach ((double tau, double delta) in s_points)
            {
                HelmholtzDerivatives[] actual = prepared.At(tau).PartsAt(delta);

                Assert.AreEqual(parts.Length, actual.Length);
                for (int i = 0; i < parts.Length; i++)
                {
                    AssertAreEqual(
                        UpToSecondOrder(parts[i].At(tau, delta).MultipliedByPowersOf(tau, delta)),
                        UpToSecondOrder(actual[i]),
                        Magnitude(parts[i], tau, delta),
                        $"part {i} of {string.Join(" ", names)} at tau = {tau}, delta = {delta}");
                }
            }
        }
    }

    [TestMethod]
    public void A_single_energy_does_not_keep_its_parts_apart()
    {
        PreparedEnergy prepared =
            HelmholtzEnergyFactory.CreateResidual(FluidLibrary.Shipped.Find("R32").EquationOfState).Prepare();

        Assert.ThrowsException<InvalidOperationException>(() => prepared.At(1.2).PartsAt(0.5));
    }

    /// <summary>The sum of a mixture remembers the last temperature.</summary>
    [TestMethod]
    public void A_mixture_that_many_threads_ask_for_different_temperatures_answers_each_of_them()
    {
        MultiFluidEquation equation = MixtureFactory.EquationOf(s_mixtures[1]);
        double[] weights = [0.2, 0.3, 0.5, .. equation.Departures.Select(_ => 0.1)];
        PreparedEnergy shared = equation.ResidualParts.WeightedBy(weights);
        double[] taus = [0.7, 0.9, 1.1, 1.3];
        double[] expected = [.. taus.Select(tau => equation.ResidualParts.WeightedBy(weights).At(tau).UsualAt(1.7).Value)];

        Parallel.For(0, 20_000, i =>
            Assert.AreEqual(expected[i % taus.Length], shared.At(taus[i % taus.Length]).UsualAt(1.7).Value));
    }

    /// <summary>An energy without any sum of products, as that of a cubic equation, is prepared in a shorter way.</summary>
    [TestMethod]
    public void An_energy_of_other_terms_alone_can_be_prepared_too()
    {
        HelmholtzEnergy water = HelmholtzEnergyFactory.CreateResidual(FluidLibrary.Shipped.Find("Water").EquationOfState);
        var energy = new HelmholtzEnergy([.. water.Terms.OfType<NonAnalyticTerm>()], prefactor: 0.7);
        PreparedEnergy prepared = energy.Prepare();

        foreach ((double tau, double delta) in s_points)
        {
            AssertAllCalculationsAgree(
                energy.At(tau, delta), Magnitude(energy, tau, delta), prepared, tau, delta, "singular terms");
        }

        AssertSeriesAgrees(prepared.At(1.1));
    }

    /// <summary>
    /// A fit asks for the same intervals at many temperatures, and the table remembers what it calculated for them.
    /// </summary>
    [TestMethod]
    public void What_is_remembered_for_a_fit_does_not_depend_on_the_temperature_of_an_earlier_question()
    {
        PreparedEnergy prepared =
            HelmholtzEnergyFactory.CreateResidual(FluidLibrary.Shipped.Find("Water").EquationOfState).Prepare();
        double[] taus = [1.4, 0.7, 1.4, 1.1, 0.7];
        foreach (double tau in taus)
        {
            AssertSeriesAgrees(prepared.At(tau));
        }
    }

    /// <summary>The isotherms of a mixture are fitted to this pressure. It is the pressure divided by R·T and the reducing density.</summary>
    [TestMethod]
    public void The_pressure_for_a_fit_of_a_mixture_does_not_depend_on_an_earlier_question()
    {
        const int Degree = 16;
        (double Lower, double Upper)[] intervals = [(0.1, 0.5), (0.5, 1), (0.9, 1.4), (1.4, 2.2)];
        foreach (string[] names in s_mixtures)
        {
            double[] fractions = [.. names.Select(_ => 1.0 / names.Length)];
            EquationOfState equation = MixtureFactory.EquationOf(names, fractions).Equation;
            double reducing = equation.ReducingDensity;
            foreach (double temperature in new[] { 250.0, 400, 250, 320 })
            {
                EquationAtTemperature isotherm = equation.AtTemperature(temperature);
                double unit = equation.GasConstant * temperature * reducing;

                foreach ((double lower, double upper) in intervals)
                {
                    ChebyshevSeries series = isotherm.ReducedPressureOn(lower, upper, Degree);

                    // Between its points a series is only close to a bent curve.
                    double[] deltas = PointsOfFit(lower, upper, Degree);
                    double[] expected = [.. deltas.Select(delta => isotherm.PressureAt(delta * reducing).Pressure / unit)];
                    double tolerance = 1e-13 * Math.Max(1, expected.Max(Math.Abs));
                    foreach ((double delta, double pressure) in deltas.Zip(expected))
                    {
                        Assert.AreEqual(pressure, series.At(delta), tolerance, $"delta = {delta}");
                    }
                }

                // The equation cannot be evaluated at zero density, but the pressure is zero there.
                ChebyshevSeries thinGas = isotherm.ReducedPressureOn(0, 0.1, Degree);
                Assert.AreEqual(0, thinGas.At(0), 1e-14 * Math.Max(1, Math.Abs(thinGas.At(0.1))));
            }
        }
    }

    /// <summary>
    /// The series must agree with the energy only at the points from which it is made, however bent that is. Its coefficients are as
    /// large as the largest value on the interval, and so is their rounding error.
    /// </summary>
    private static void AssertSeriesAgrees(EnergyAtTemperature energy)
    {
        const int Degree = 12;
        foreach ((double lower, double upper) in new[] { (0, 0.5), (0.5, 1), (0.9, 1.4), (1.4, 3) })
        {
            var series = new ChebyshevSeries(lower, upper, energy.SeriesForFit(lower, upper, Degree));
            double[] deltas = PointsOfFit(lower, upper, Degree);
            double[] expected =
                [.. deltas.Select(delta => delta == 0 ? 0 : delta * energy.AlongDensityAt(delta).First)];
            double tolerance = 1e-13 * expected.Max(Math.Abs);
            foreach ((double delta, double value) in deltas.Zip(expected))
            {
                Assert.AreEqual(value, series.At(delta), tolerance, $"delta = {delta}");
            }
        }
    }

    private static double[] PointsOfFit(double lower, double upper, int degree) =>
        [.. Enumerable.Range(0, degree + 1).Select(i => ChebyshevTransform.OfDegree(degree).PointAt(i, lower, upper))];

    private static void AssertAllCalculationsAgree(
        HelmholtzDerivatives expected, double magnitude, PreparedEnergy prepared, double tau, double delta, string name)
    {
        expected = expected.MultipliedByPowersOf(tau, delta);
        EnergyAtTemperature energy = prepared.At(tau);
        string place = $"{name} at tau = {tau}, delta = {delta}";

        AssertAreEqual(AllOf(expected), AllOf(energy.CompleteAt(delta)), magnitude, "complete, " + place);
        AssertAreEqual(UsualOf(expected), UsualOf(energy.UsualAt(delta)), magnitude, "usual, " + place);

        DensityDerivatives alongDensity = energy.AlongDensityAt(delta);
        AssertAreEqual(
            [expected.Delta, expected.DeltaDelta, expected.DeltaDeltaDelta, expected.DeltaDeltaDeltaDelta],
            [alongDensity.First, alongDensity.Second, alongDensity.Third, alongDensity.Fourth],
            magnitude,
            "density, " + place);
    }

    private static void AssertAreEqual(double[] expected, double[] actual, double magnitude, string message)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            double tolerance = Tolerance * Math.Max(magnitude, Math.Abs(expected[i]));
            Assert.AreEqual(expected[i], actual[i], tolerance, $"derivative {i}, {message}");
        }
    }

    /// <summary>
    /// The terms of a cold liquid nearly cancel each other. The rounding error of their sum is measured by the largest term.
    /// </summary>
    private static double Magnitude(HelmholtzEnergy energy, double tau, double delta) =>
        energy.Terms.Max(term =>
        {
            var single = new HelmholtzDerivatives();
            term.AddTo(ref single, tau, delta);
            return AllOf(single.MultipliedByPowersOf(tau, delta)).Max(Math.Abs);
        });

    private static double[] UpToSecondOrder(HelmholtzDerivatives a) => UsualOf(a)[..6];

    private static double[] UsualOf(HelmholtzDerivatives a) =>
        [a.Value, a.Delta, a.Tau, a.DeltaDelta, a.DeltaTau, a.TauTau, a.DeltaDeltaDelta, a.DeltaDeltaTau, a.DeltaTauTau];

    private static double[] AllOf(HelmholtzDerivatives a) =>
    [
        .. UsualOf(a), a.TauTauTau,
        a.DeltaDeltaDeltaDelta, a.DeltaDeltaDeltaTau, a.DeltaDeltaTauTau, a.DeltaTauTauTau, a.TauTauTauTau,
    ];
}
