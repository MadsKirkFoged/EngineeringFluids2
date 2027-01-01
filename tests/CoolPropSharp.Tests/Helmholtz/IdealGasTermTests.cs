using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Helmholtz;

[TestClass]
public sealed class IdealGasTermTests
{
    private const double CriticalTemperature = 345.857;
    private const double ReferenceTemperature = 273.15;

    private static readonly Dictionary<string, IHelmholtzTerm> s_terms = new()
    {
        ["lead"] = new LeadTerm(1, 3),
        ["offset"] = new OffsetTerm(-2, 5),
        ["logarithm of tau"] = new LogTauTerm(1.5),
        ["powers of tau"] = new PowerTerm([new(-0.1, 1), new(0.1, -2), new(0.3, 2), new(0.2, -0.5)]),
        ["vibration"] = new PlanckEinsteinTerm(
            [PlanckEinsteinCoefficients.Vibration(0.1, 1.5), PlanckEinsteinCoefficients.Vibration(0.5, 2)]),
        ["generalised Planck-Einstein"] = new PlanckEinsteinTerm(
            [new(0.7, -2.5, C: 1, D: 1), new(0.2, 1.1, C: 0.5, D: 3)]),
        ["heat capacity polynomial"] = HeatCapacity(new(1, 0), new(2, 1), new(3, 2), new(0.4, -0.7)),
        ["heat capacity proportional to 1/T"] = HeatCapacity(new PowerCoefficients(50, -1)),
        ["hyperbolic sine"] = new HyperbolicTerm(new(true, [new(-0.1466, -5.393067706)], 126.192), 1.3 * 126.192),
        ["hyperbolic cosine"] = new HyperbolicTerm(
            new(false, [new(0.13732, 5.25182262), new(0.90066, 13.788988208)], 126.192), 1.3 * 126.192),
    };

    public static IEnumerable<object[]> TermNames => s_terms.Keys.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(TermNames))]
    public void EveryDerivativeMatchesAFiniteDifference(string name)
    {
        (double Tau, double Delta)[] points = [(1.3, 0.9), (0.7, 2.1), (2.5, 0.01)];
        foreach ((double tau, double delta) in points)
        {
            NumericalDerivatives.AssertAreCorrect(s_terms[name], tau, delta, tolerance: 1e-9, name);
        }
    }

    /// <summary>
    /// For c_p/R = c/T the fourth derivative is -2c/(Tc·tau³). The original has the factor -3. The third derivative
    /// c/(Tc·tau²) is not disputed, and -2 is what differentiating it gives.
    /// </summary>
    [TestMethod]
    public void TheFourthDerivativeForAHeatCapacityProportionalToOneOverTIsCorrect()
    {
        const double C = 50, Tau = 1.3;

        HelmholtzDerivatives term = NumericalDerivatives.Evaluate(HeatCapacity(new PowerCoefficients(C, -1)), Tau, 1);

        Assert.AreEqual(C / (CriticalTemperature * Tau * Tau), term.TauTauTau, 1e-15);
        Assert.AreEqual(-2 * C / (CriticalTemperature * Tau * Tau * Tau), term.TauTauTauTau, 1e-15);
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    [DataRow(1.0)]
    [DataRow(-0.7)]
    public void AHeatCapacityTermReproducesItsHeatCapacity(double exponent)
    {
        const double Temperature = 410;
        double tau = CriticalTemperature / Temperature;

        double second = NumericalDerivatives.Evaluate(HeatCapacity(new PowerCoefficients(3, exponent)), tau, 1).TauTau;

        double expected = 3 * Math.Pow(Temperature, exponent);
        Assert.AreEqual(expected, -tau * tau * second, 1e-14 * expected);
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    [DataRow(1.0)]
    [DataRow(-0.7)]
    public void AHeatCapacityTermAddsNothingToEnthalpyAndEntropyAtItsReferenceTemperature(double exponent)
    {
        double tau = CriticalTemperature / ReferenceTemperature;
        HeatCapacityPolynomialTerm heatCapacityTerm = HeatCapacity(new PowerCoefficients(1, exponent));

        HelmholtzDerivatives term = NumericalDerivatives.Evaluate(heatCapacityTerm, tau, 1);

        double heatCapacity = Math.Pow(ReferenceTemperature, exponent);
        Assert.AreEqual(0, tau * term.Tau / heatCapacity, 1e-14, "enthalpy / RT");
        Assert.AreEqual(0, (tau * term.Tau - term.Value) / heatCapacity, 1e-14, "entropy / R");
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    public void TheLogarithmicSpecialCasesContinueTheGeneralFormula(double specialExponent)
    {
        HelmholtzDerivatives special = At(specialExponent);
        HelmholtzDerivatives neighbour = At(specialExponent + 1e-7);

        Assert.AreEqual(special.Value, neighbour.Value, 1e-5 * Math.Abs(special.Value));
        Assert.AreEqual(special.Tau, neighbour.Tau, 1e-5 * Math.Abs(special.Tau));

        static HelmholtzDerivatives At(double exponent) =>
            NumericalDerivatives.Evaluate(HeatCapacity(new PowerCoefficients(1, exponent)), 0.8, 1);
    }

    /// <summary>
    /// The term belongs to the fluid. Its value at a given temperature must not depend on the temperature
    /// that happens to be used to form tau. In the original this goes wrong for mixtures.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AHyperbolicTermDoesNotDependOnTheReducingTemperature(bool isSinh)
    {
        const double Temperature = 300;
        var data = new HyperbolicTermData(isSinh, [new(4.33681, 1.831882406)], CriticalTemperature: 305.322);

        double own = ValueWithReducingTemperature(305.322);
        double other = ValueWithReducingTemperature(240);

        Assert.AreEqual(own, other, 1e-14 * Math.Abs(own));

        double ValueWithReducingTemperature(double reducing) =>
            NumericalDerivatives.Evaluate(new HyperbolicTerm(data, reducing), reducing / Temperature, 1).Value;
    }

    private static HeatCapacityPolynomialTerm HeatCapacity(params PowerCoefficients[] rows) =>
        new(new HeatCapacityPolynomialData([.. rows], CriticalTemperature, ReferenceTemperature));
}
