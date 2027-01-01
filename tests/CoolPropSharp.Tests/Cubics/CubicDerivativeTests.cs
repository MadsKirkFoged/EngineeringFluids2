using CoolPropSharp.Cubics;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>
/// Compares every derivative of the residual Helmholtz energy with the finite difference of the derivative one order lower.
/// </summary>
[TestClass]
public sealed class CubicDerivativeTests
{
    private const double Temperature = 310;
    private const double Density = 6_000;
    private const double Step = 1e-4;

    private static readonly double[] s_fractions = [0.5, 0.3, 0.2];

    public static IEnumerable<object[]> Models => [["SRK"], ["PR"], ["VTPR"]];

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void Derivatives_with_respect_to_tau_and_delta(string model)
    {
        IMixtureAtComposition mixture = ModelWith(model, s_fractions).AtComposition;
        HelmholtzDerivatives At(double tauFactor, double deltaFactor) => mixture.ResidualAt(
            tauFactor / Temperature, Density * deltaFactor, CompositionOrder.None).Total;

        HelmholtzDerivatives middle = At(1, 1);
        double tau = 1 / Temperature;
        foreach ((Func<HelmholtzDerivatives, double> lower, double byTau, double byDelta) in
                 new (Func<HelmholtzDerivatives, double>, double, double)[]
                 {
                     (d => d.Value, middle.Tau, middle.Delta),
                     (d => d.Tau, middle.TauTau, middle.DeltaTau),
                     (d => d.Delta, middle.DeltaTau, middle.DeltaDelta),
                     (d => d.TauTau, middle.TauTauTau, middle.DeltaTauTau),
                     (d => d.DeltaTau, middle.DeltaTauTau, middle.DeltaDeltaTau),
                     (d => d.DeltaDelta, middle.DeltaDeltaTau, middle.DeltaDeltaDelta),
                     (d => d.TauTauTau, middle.TauTauTauTau, middle.DeltaTauTauTau),
                     (d => d.DeltaTauTau, middle.DeltaTauTauTau, middle.DeltaDeltaTauTau),
                     (d => d.DeltaDeltaTau, middle.DeltaDeltaTauTau, middle.DeltaDeltaDeltaTau),
                     (d => d.DeltaDeltaDelta, middle.DeltaDeltaDeltaTau, middle.DeltaDeltaDeltaDelta),
                 })
        {
            AssertSlope(change => lower(At(1 + change, 1)), byTau * tau);
            AssertSlope(change => lower(At(1, 1 + change)), byDelta * Density);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void Derivatives_with_respect_to_mole_fractions(string model)
    {
        // A composition always adds up to 1, so x_j grows at the expense of x_0. This gives d/dx_j - d/dx_0.
        MixtureResidual middle = ResidualWith(model, s_fractions);
        for (int j = 1; j < s_fractions.Length; j++)
        {
            MixtureResidual Shifted(double change)
            {
                double[] fractions = [.. s_fractions];
                fractions[j] += change;
                fractions[0] -= change;
                return ResidualWith(model, fractions);
            }

            foreach (Func<HelmholtzDerivatives, double> part in new Func<HelmholtzDerivatives, double>[]
                     {
                         d => d.Value, d => d.Delta, d => d.Tau,
                     })
            {
                AssertSlope(change => part(Shifted(change).Total), part(middle.First[j]) - part(middle.First[0]));
                for (int i = 0; i < s_fractions.Length; i++)
                {
                    AssertSlope(
                        change => part(Shifted(change).First[i]),
                        part(middle.Second[i, j]) - part(middle.Second[i, 0]));
                    for (int k = 0; k < s_fractions.Length; k++)
                    {
                        AssertSlope(
                            change => part(Shifted(change).Second[i, k]),
                            part(middle.Third![i, k, j]) - part(middle.Third[i, k, 0]));
                    }
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void Derivatives_do_not_depend_on_the_order_of_differentiation(string model)
    {
        MixtureResidual residual = ResidualWith(model, s_fractions);
        for (int i = 0; i < s_fractions.Length; i++)
        {
            for (int j = 0; j < s_fractions.Length; j++)
            {
                Assert.AreEqual(residual.Second[i, j].Value, residual.Second[j, i].Value);
                for (int k = 0; k < s_fractions.Length; k++)
                {
                    Assert.AreEqual(residual.Third![i, j, k].Value, residual.Third[k, i, j].Value);
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void The_derivative_by_the_amount_of_a_component_gives_its_fugacity(string model)
    {
        // n·alphar as a function of amounts at constant volume; its slope is ln(f_i / (x_i·rho·R·T)).
        double AmountTimesResidual(int component, double added)
        {
            double[] amounts = [.. s_fractions];
            amounts[component] += added;
            double total = amounts.Sum();
            IMixtureAtComposition mixture = ModelWith(model, [.. amounts.Select(n => n / total)]).AtComposition;
            return total * mixture.ResidualAt(1 / Temperature, Density * total, CompositionOrder.None).Total.Value;
        }

        MixtureResidual residual = ResidualWith(model, s_fractions);
        double average = Enumerable.Range(0, s_fractions.Length).Sum(k => s_fractions[k] * residual.First[k].Value);
        for (int i = 0; i < s_fractions.Length; i++)
        {
            double fromContract =
                residual.Total.Value + Density * residual.Total.Delta + residual.First[i].Value - average;
            AssertSlope(change => AmountTimesResidual(i, change), fromContract);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Models))]
    public void A_component_that_is_absent_makes_no_difference(string model)
    {
        CubicMixtureEquation equation = ModelWith(model, s_fractions).Equation;
        IMixtureAtComposition three = equation.At(new Composition(0.4, 0, 0.6));
        IMixtureAtComposition two = equation.Among([0, 2]).At(new Composition(0.4, 0.6));

        HelmholtzDerivatives ofThree = three.ResidualAt(1 / Temperature, Density, CompositionOrder.None).Total;
        HelmholtzDerivatives ofTwo = two.ResidualAt(1 / Temperature, Density, CompositionOrder.None).Total;

        Assert.AreEqual(ofTwo.Value, ofThree.Value, 1e-13);
        Assert.AreEqual(ofTwo.Tau, ofThree.Tau, 1e-13 * Math.Abs(ofTwo.Tau));
        Assert.AreEqual(ofTwo.Delta, ofThree.Delta, 1e-13 * Math.Abs(ofTwo.Delta));
    }

    private static MixtureResidual ResidualWith(string model, double[] fractions) =>
        ModelWith(model, fractions).AtComposition.ResidualAt(1 / Temperature, Density, CompositionOrder.Third);

    private static CubicModel ModelWith(string model, double[] fractions)
    {
        var composition = new Composition(fractions);
        if (model == "VTPR")
        {
            UnifacLibrary library = UnifacExample.Library;
            UnifacComponent[] components =
                [library.Find("Acetone"), library.Find("n-Pentane"), library.Find("n-Hexane")];
            return CubicModel.CreateVtpr(library, components, composition);
        }

        return CubicModel.Create(
            model == "SRK" ? CubicEquation.SoaveRedlichKwong : CubicEquation.PengRobinson,
            [
                CubicFluid.Find("Methane") with { VolumeTranslation = -1e-6 },
                CubicFluid.Find("n-Propane") with { Attraction = new TwuAttraction(0.4, 0.87, 1.9) },
                CubicFluid.Find("CarbonDioxide") with
                {
                    VolumeTranslation = 3e-6, Attraction = new MathiasCopemanAttraction(0.8, -0.4, 0.5),
                },
            ],
            composition).WithInteraction(0, 2, 0.1);
    }

    /// <summary>The five-point formula, whose error is of the fourth order in the step.</summary>
    private static void AssertSlope(Func<double, double> function, double slope)
    {
        const double Tolerance = 1e-8;
        double difference = (8 * (function(Step) - function(-Step)) - (function(2 * Step) - function(-2 * Step))) / (12 * Step);
        double scale = Math.Max(Math.Abs(slope), Math.Abs(function(0)));
        Assert.AreEqual(difference, slope, Tolerance * scale + 1e-9);
    }
}
