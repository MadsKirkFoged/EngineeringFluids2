using CoolPropSharp.PcSaft;
using CoolPropSharp.PcSaft.Contributions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>
/// Compares every derivative of every contribution with finite differences of its value. Wrong derivatives are the
/// cause of most defects of the original: 09-B4 to 09-B7 in docs/DIFFERENCES.md.
/// </summary>
[TestClass]
public class ContributionDerivativeTests
{
    /// <summary>
    /// The errors of the differences of values and of first derivatives, relative to the larger one of the derivative
    /// itself and the energy divided by the variable.
    /// </summary>
    private const double Tolerance = 2e-8;

    private static IEnumerable<object[]> Samples => SampleMixtures.All.Select(sample => new object[] { sample.Name });

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void Derivatives_with_temperature_agree_with_finite_differences(string name)
    {
        SampleMixtures.Sample sample = Find(name);
        Differentiable[] amounts = [.. sample.Fractions.Select(x => (Differentiable)x)];

        AssertDerivatives(sample, sample.Temperature, temperature =>
            sample.Equation.CreateMixture(temperature, sample.Density, amounts));
    }

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void Derivatives_with_density_agree_with_finite_differences(string name)
    {
        SampleMixtures.Sample sample = Find(name);
        Differentiable[] amounts = [.. sample.Fractions.Select(x => (Differentiable)x)];

        AssertDerivatives(sample, sample.Density, density =>
            sample.Equation.CreateMixture(sample.Temperature, density, amounts));
    }

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void Derivatives_with_every_amount_agree_with_finite_differences(string name)
    {
        SampleMixtures.Sample sample = Find(name);
        for (int component = 0; component < sample.Fractions.Length; component++)
        {
            int added = component;
            AssertDerivatives(sample, sample.Fractions[added], amount =>
            {
                Differentiable[] amounts = [.. sample.Fractions.Select(x => (Differentiable)x)];
                amounts[added] = amount;
                return sample.Equation.CreateMixture(sample.Temperature, sample.Density, amounts);
            });
        }
    }

    [TestMethod]
    public void Together_the_samples_use_every_contribution()
    {
        foreach (IContribution contribution in SampleMixtures.Contributions)
        {
            int users = SampleMixtures.All.Count(sample => EnergyOf(contribution, sample) != 0);

            Assert.IsTrue(users >= 3, $"{contribution.GetType().Name}: {users}");
        }
    }

    private static SampleMixtures.Sample Find(string name) => SampleMixtures.All.Single(sample => sample.Name == name);

    private static double EnergyOf(IContribution contribution, SampleMixtures.Sample sample) =>
        contribution.EnergyOf(sample.Equation.CreateMixture(
            sample.Temperature, sample.Density, [.. sample.Fractions.Select(x => (Differentiable)x)])).Value;

    /// <summary>Checks each contribution alone, and the sum of those that the equation uses.</summary>
    private static void AssertDerivatives(
        SampleMixtures.Sample sample, double variable, Func<Differentiable, SegmentMixture> mixtureAt)
    {
        foreach (IContribution contribution in SampleMixtures.Contributions)
        {
            AssertDerivatives(x => contribution.EnergyOf(mixtureAt(x)), variable, $"{contribution.GetType().Name}, {sample}");
        }

        AssertDerivatives(x => sample.Equation.EnergyOf(mixtureAt(x)), variable, $"sum, {sample}");
    }

    private static void AssertDerivatives(Func<Differentiable, Differentiable> energy, double x, string what)
    {
        Differentiable exact = energy(Differentiable.Variable(x));
        double first = SlopeOf(at => energy(at).Value, x);
        double second = SlopeOf(at => energy(Differentiable.Variable(at)).First, x);

        Assert.AreEqual(exact.Value, energy(x).Value, 1e-15 * Math.Abs(exact.Value), what);
        double scale = Math.Abs(exact.Value / x);
        Assert.AreEqual(first, exact.First, Tolerance * Math.Max(scale, Math.Abs(first)), $"first derivative, {what}");
        scale = Math.Max(Math.Abs(exact.First), scale) / x;
        Assert.AreEqual(second, exact.Second, Tolerance * Math.Max(scale, Math.Abs(second)), $"second derivative, {what}");
    }

    /// <summary>A central difference of fourth order.</summary>
    private static double SlopeOf(Func<double, double> function, double x)
    {
        double step = 1e-3 * x;
        return (8 * (function(x + step) - function(x - step)) - (function(x + 2 * step) - function(x - 2 * step)))
            / (12 * step);
    }
}
