using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.Residual;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Helmholtz;

/// <summary>
/// Tests of single residual terms. The coefficients are those of real fluids: a few rows of each kind of term.
/// </summary>
[TestClass]
public sealed class ResidualTermTests
{
    private static readonly Dictionary<string, IHelmholtzTerm> s_terms = new()
    {
        ["powers without and with density decay"] = new ExponentialTerm(
        [
            ExponentialCoefficients.WithDensityDecay(1.0038, 1, 0.25, 0),
            ExponentialCoefficients.WithDensityDecay(0.081363, 3, 0.25, 0),
            ExponentialCoefficients.WithDensityDecay(0.00024174, 7, 0.875, 0),
            ExponentialCoefficients.WithDensityDecay(0.75542, 2, 2, 1),
            ExponentialCoefficients.WithDensityDecay(-0.021704, 2, 12.5, 3),
        ]),
        ["decay with a factor and without a power of density"] = new ExponentialTerm(
        [
            ExponentialCoefficients.WithDensityDecay(-3.821884669859, 2, 3, 2, c: 1.65533788),
            ExponentialCoefficients.WithDensityDecay(-1.02590136933231, 0, 3, 2, c: 1.65533788),
        ]),
        ["decay in density and temperature"] = new ExponentialTerm(
        [
            ExponentialCoefficients.WithDoubleDecay(5.28076, 1, 0.669, 0, 0),
            ExponentialCoefficients.WithDoubleDecay(4.777189, 1, 2, 1, 0),
            ExponentialCoefficients.WithDoubleDecay(-1.532005, 2, 4.5, 2, 1.7),
            ExponentialCoefficients.WithDoubleDecay(-0.05883649, 3, 29, 3, 7),
        ]),
        ["negative exponents"] = new ExponentialTerm(
        [
            ExponentialCoefficients.WithDensityDecay(0.3, -1, -0.5, 2),
            ExponentialCoefficients.WithDensityDecay(0.2, 1, -1, 0),
        ]),
        ["Gaussian"] = new GaussianTerm(
        [
            new(1.2198, 1, 1, 0.9667, 0.6734, 1.24, 1.2827),
            new(-0.4883, 1, 2.124, 1.5154, 0.9239, 0.821, 0.4317),
            new(-0.51172, 3, 0.5, 12.4856, 0.8482, 437, 1.1243),
        ]),
        ["GERG Gaussian"] = new GergGaussianTerm(
        [
            new(-0.0098038985517335, 1, 0, 0, 0, 0, 0),
            new(-0.034800214576142, 1, 7.85, 1, 0.5, 1, 0.5),
            new(0.22369816716981, 3, 4.25, 0, 0.5, 3, 0.5),
        ]),
        ["Gao B"] = new GaoBTerm(
        [
            new(-1.6909858, 1, 4.3315, -2.8452, 0.3696, 1.108, 0.4478, 1.244),
            new(0.93739074, 1, 4.015, -2.8342, 0.2962, 1.313, 0.44689, 0.6826),
        ]),
        ["non-analytic"] = new NonAnalyticTerm(
        [
            new(-0.666422765408, 3.5, 0.875, 0.3, 0.7, 0.3, 10, 275),
            new(0.726086323499, 3.5, 0.925, 0.3, 0.7, 0.3, 10, 275),
            new(0.0550686686128, 3, 0.875, 0.3, 0.7, 1, 12.5, 275),
        ]),
        ["association"] = new AssociatingTerm(new(
            A: 1,
            M: 1.01871348,
            EnergyParameter: 12.2735737,
            VolumeParameter: 0.0444215309,
            BondingVolume: 1.09117041e-05)),
        ["Xiang-Deiters"] = CreateArgonByXiangAndDeiters(),
    };

    public static IEnumerable<object[]> TermNames => s_terms.Keys.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(TermNames))]
    public void EveryDerivativeMatchesAFiniteDifference(string name)
    {
        (double Tau, double Delta)[] points = [(1.3, 0.9), (0.7, 2.1), (1.05, 0.93), (0.93, 1.06), (2.0, 0.01)];
        foreach ((double tau, double delta) in points)
        {
            NumericalDerivatives.AssertAreCorrect(s_terms[name], tau, delta, tolerance: 2e-9, name);
        }
    }

    /// <summary>A fit uses these slopes. The densities lie on both sides of the critical one, at it and next to it.</summary>
    [TestMethod]
    [DynamicData(nameof(TermNames))]
    public void ThePreparedSlopesAreTheDerivativesByDensity(string name)
    {
        double[] deltas = [1e-9, 0.01, 0.6, 1 - 1e-7, 1, 1 + 1e-12, 1.02, 1.9, 3.4];

        Func<double, int, double> slopeAt = s_terms[name].SlopesAt(deltas);

        foreach (double tau in new[] { 0.5, 0.97, 1 - 1e-9, 1, 1.001, 1.2, 2.3 })
        {
            for (int i = 0; i < deltas.Length; i++)
            {
                double expected = NumericalDerivatives.Evaluate(s_terms[name], tau, deltas[i]).Delta;
                Assert.AreEqual(expected, slopeAt(tau, i), 1e-12 * Math.Abs(expected) + 1e-15, $"{name} at {tau}, {deltas[i]}");
            }
        }
    }

    [TestMethod]
    public void AZeroExponentMeansThereIsNoExponentialFactor()
    {
        var term = new ExponentialTerm(
            [ExponentialCoefficients.WithDoubleDecay(n: 2, d: 1, t: 0, l: 0, m: 0, c: 5, omega: 7)]);

        double value = NumericalDerivatives.Evaluate(term, 1.3, 0.9).Value;

        Assert.AreEqual(2 * 0.9, value, 1e-15);
    }

    [TestMethod]
    public void TheGergFormAppliesBetaAndGammaToTheDensity()
    {
        const double Tau = 1.3, Delta = 0.9;
        var term = new GergGaussianTerm([new(N: 1, D: 0, T: 0, Eta: 0.25, Epsilon: 0.5, Beta: 2.5, Gamma: 0.4)]);

        double expected = Math.Exp(-0.25 * (Delta - 0.5) * (Delta - 0.5) - 2.5 * (Delta - 0.4));

        Assert.AreEqual(expected, NumericalDerivatives.Evaluate(term, Tau, Delta).Value, 1e-15);
    }

    [TestMethod]
    public void TheNonAnalyticTermIsFiniteExactlyAtTheCriticalPoint()
    {
        HelmholtzDerivatives atCriticalPoint = NumericalDerivatives.Evaluate(s_terms["non-analytic"], 1, 1);

        Assert.IsTrue(double.IsFinite(atCriticalPoint.TauTau));
        Assert.IsTrue(double.IsFinite(atCriticalPoint.DeltaDelta));
        Assert.IsTrue(double.IsFinite(atCriticalPoint.TauTauTauTau));
        Assert.IsTrue(double.IsFinite(atCriticalPoint.DeltaDeltaDeltaDelta));
    }

    /// <summary>
    /// The original has no fourth derivatives for this term and adds zero. Their size, of the order of the value
    /// itself, shows that this is not a harmless simplification. EveryDerivativeMatchesAFiniteDifference proves that
    /// ours are right.
    /// </summary>
    [TestMethod]
    public void TheAssociationTermHasFourthDerivatives()
    {
        HelmholtzDerivatives association = NumericalDerivatives.Evaluate(s_terms["association"], 1.3, 0.9);

        Assert.IsTrue(Math.Abs(association.DeltaDeltaDeltaDelta) > 0.1 * Math.Abs(association.Value));
        Assert.IsTrue(Math.Abs(association.TauTauTauTau) > 0.1 * Math.Abs(association.Value));
    }

    /// <summary>
    /// The unbonded fraction X must satisfy the law of mass action X = 1/(1 + w·X), so w = (1 - X)/X². Solving the
    /// term's value for X and comparing w at two temperatures gives the known temperature dependence
    /// exp(epsilonbar·tau) - 1.
    /// </summary>
    [TestMethod]
    public void TheAssociationTermObeysTheLawOfMassAction()
    {
        var term = new AssociatingTerm(new(A: 2, M: 1, EnergyParameter: 3, VolumeParameter: 0.1, BondingVolume: 0.05));

        double weak = BondStrength(NumericalDerivatives.Evaluate(term, 1, 0.9).Value / 2);
        double strong = BondStrength(NumericalDerivatives.Evaluate(term, 2, 0.9).Value / 2);

        Assert.AreEqual((Math.Exp(6) - 1) / (Math.Exp(3) - 1), strong / weak, 1e-9);
    }

    /// <summary>
    /// The equation was fitted to argon and a few other substances, so it must come close to the reference equation
    /// of argon. The largest difference in this range is 1.4 %, at the critical point. A wrong digit in one of the
    /// leading coefficients would give far more.
    /// </summary>
    [TestMethod]
    [DataRow(1.0, 1.0)]
    [DataRow(1.0, 1.5)]
    [DataRow(0.8, 2.4)]
    [DataRow(1.2, 0.5)]
    [DataRow(1.5, 2.0)]
    [DataRow(2.0, 2.0)]
    [DataRow(3.0, 1.0)]
    public void TheXiangDeitersEquationDescribesArgonWithinTwoPercent(double reducedTemperature, double delta)
    {
        double tau = 1 / reducedTemperature;
        EquationOfStateData argon = FluidLibrary.Shipped.Find("Argon").EquationOfState;
        HelmholtzEnergy reference = HelmholtzEnergyFactory.CreateResidual(argon);

        double expected = 1 + delta * reference.At(tau, delta).Delta;
        double actual = 1 + delta * NumericalDerivatives.Evaluate(CreateArgonByXiangAndDeiters(), tau, delta).Delta;

        Assert.AreEqual(expected, actual, 0.02 * expected, "compressibility factor");
    }
    private const double GasConstant = 8.3144598;
    private const double ArgonCriticalTemperature = 150.687;
    private const double ArgonCriticalPressure = 4.863e6;
    private const double ArgonCriticalDensity = 13407.4;

    private static IHelmholtzTerm CreateArgonByXiangAndDeiters() => XiangDeitersEquation.CreateTerm(
        ArgonCriticalTemperature, ArgonCriticalPressure, ArgonCriticalDensity, acentricFactor: -0.00219, GasConstant);

    /// <summary>Solves ln X - X/2 + 1/2 = value for X by bisection and returns w = (1 - X)/X².</summary>
    private static double BondStrength(double value)
    {
        double low = 0, high = 1;
        for (int k = 0; k < 60; k++)
        {
            double middle = (low + high) / 2;
            bool isTooLow = Math.Log(middle) - middle / 2 + 0.5 < value;
            (low, high) = isTooLow ? (middle, high) : (low, middle);
        }

        return (1 - low) / (low * low);
    }
}
