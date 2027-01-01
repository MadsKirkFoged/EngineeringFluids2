using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// Shows with <see cref="VanDerWaalsMixture"/> that <see cref="IMixtureEquation"/> gives the solvers all they need, and what
/// its convention for derivatives with respect to mole fractions means.
/// </summary>
[TestClass]
public sealed class MixtureEquationContractTests
{
    private const double Temperature = 250;
    private const double Density = 4_000;
    private const double R = VanDerWaalsMixture.GasConstant;

    private static readonly double[] s_fractions = [0.5, 0.3, 0.2];

    private static IMixtureAtComposition Mixture => new VanDerWaalsMixture().At(new Composition(s_fractions));

    [TestMethod]
    public void The_pressure_of_a_mixture_comes_from_the_same_code_as_that_of_a_pure_fluid()
    {
        double sqrtA = Sum(i => Math.Sqrt(VanDerWaalsMixture.AttractionOf(i)));
        double b = Sum(VanDerWaalsMixture.CovolumeOf);
        double expected = R * Temperature / (1 / Density - b) - sqrtA * sqrtA * Density * Density;

        Assert.AreEqual(expected, Mixture.Equation.PressureAt(Temperature, Density).Pressure, 1e-12 * expected);
    }

    [TestMethod]
    public void Fugacity_coefficients_from_the_contract_are_those_of_the_textbook()
    {
        // ln phi_i = ln(v/(v - b)) + b_i/(v - b) - 2·sqrt(a_i)·sqrt(a)/(R·T·v) - ln Z follows from the equation on paper.
        double v = 1 / Density;
        double sqrtA = Sum(i => Math.Sqrt(VanDerWaalsMixture.AttractionOf(i)));
        double b = Sum(VanDerWaalsMixture.CovolumeOf);
        double z = Mixture.Equation.PressureAt(Temperature, Density).Pressure * v / (R * Temperature);

        for (int i = 0; i < s_fractions.Length; i++)
        {
            double expected = Math.Log(v / (v - b)) + VanDerWaalsMixture.CovolumeOf(i) / (v - b)
                - 2 * Math.Sqrt(VanDerWaalsMixture.AttractionOf(i)) * sqrtA / (R * Temperature * v) - Math.Log(z);

            Assert.AreEqual(expected, LogFugacityCoefficient(Mixture, i), 1e-13);
        }
    }

    [TestMethod]
    public void The_chemical_potentials_add_up_to_the_Gibbs_energy()
    {
        IMixtureAtComposition mixture = Mixture;
        double z = mixture.Equation.PressureAt(Temperature, Density).Pressure / (Density * R * Temperature);

        // mu_i/(R·T) = share of the ideal gas + 1 + ln phi_i + ln Z, and g/(R·T) = alpha0 + alphar + Z.
        double sum = Sum(i => mixture.IdealGasShareOf(i, Temperature, Density) + 1
                              + LogFugacityCoefficient(mixture, i) + Math.Log(z));
        double gibbs = mixture.Equation.At(Temperature, Density)[Property.MolarGibbsEnergy] / (R * Temperature);

        Assert.AreEqual(gibbs, sum, 1e-12);
    }

    [TestMethod]
    public void Derivatives_vary_one_mole_fraction_and_leave_the_others_alone()
    {
        // The formulas of first, second and third order must match finite differences of the order before.
        const double Step = 1e-5;
        MixtureResidual middle = Residual(Mixture);
        for (int j = 0; j < s_fractions.Length; j++)
        {
            // A composition always adds up to 1, so x_j grows at the expense of x_0. This gives d/dx_j - d/dx_0.
            MixtureResidual above = Residual(Shifted(j, Step));
            MixtureResidual below = Residual(Shifted(j, -Step));
            for (int i = 0; i < s_fractions.Length; i++)
            {
                AssertSlope(above.First[i], below.First[i], middle.Second[i, j], middle.Second[i, 0]);
                AssertSlope(above.Second[i, j], below.Second[i, j], middle.Third![i, j, j], middle.Third[i, j, 0]);
            }

            AssertSlope(above.Total, below.Total, middle.First[j], middle.First[0]);
        }

        static void AssertSlope(
            HelmholtzDerivatives above, HelmholtzDerivatives below, HelmholtzDerivatives byJ, HelmholtzDerivatives by0)
        {
            AssertClose((above.Value - below.Value) / (2 * Step), byJ.Value - by0.Value);
            AssertClose((above.Delta - below.Delta) / (2 * Step), byJ.Delta - by0.Delta);
            AssertClose((above.Tau - below.Tau) / (2 * Step), byJ.Tau - by0.Tau);
        }
    }

    [TestMethod]
    public void An_equation_that_can_be_solved_directly_returns_all_densities()
    {
        IMixtureAtComposition mixture = Mixture;
        double pressure = mixture.Equation.PressureAt(200, 1_000).Pressure;

        var densities = mixture.SolveForDensities(200, pressure)!.Value;

        Assert.AreEqual(3, densities.Length);
        CollectionAssert.AreEqual(densities.Order().ToArray(), densities.ToArray());
        foreach (double density in densities)
        {
            Assert.AreEqual(pressure, mixture.Equation.PressureAt(200, density).Pressure, 1e-9 * pressure);
        }
    }

    [TestMethod]
    public void Derivatives_that_were_not_requested_are_refused()
    {
        MixtureResidual residual = Mixture.ResidualAt(1 / Temperature, Density, CompositionOrder.None);

        Assert.ThrowsException<InvalidOperationException>(() => residual.First);
        Assert.ThrowsException<InvalidOperationException>(() => residual.Second);
    }

    /// <summary>
    /// Section 6.1 of docs/behaviour/08 for a constant reducing state: ln phi_i = alphar + na_i - ln Z with
    /// na_i = delta·alphar_delta + dalphar/dx_i - sum_k x_k dalphar/dx_k.
    /// </summary>
    private static double LogFugacityCoefficient(IMixtureAtComposition mixture, int component)
    {
        MixtureResidual residual = Residual(mixture);
        double compression = Density * residual.Total.Delta;
        double perAmount = compression + residual.First[component].Value - Sum(k => residual.First[k].Value);
        return residual.Total.Value + perAmount - Math.Log(1 + compression);
    }

    private static MixtureResidual Residual(IMixtureAtComposition mixture) =>
        mixture.ResidualAt(1 / Temperature, Density, CompositionOrder.Third);

    private static IMixtureAtComposition Shifted(int component, double step)
    {
        double[] fractions = [.. s_fractions];
        fractions[component] += step;
        fractions[0] -= step;
        return new VanDerWaalsMixture().At(new Composition(fractions));
    }

    private static double Sum(Func<int, double> term) => new Composition(s_fractions).Average(term);

    private static void AssertClose(double expected, double actual) =>
        Assert.AreEqual(expected, actual, 1e-6 * Math.Max(1e-3, Math.Abs(expected)));
}
