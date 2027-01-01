using CoolPropSharp.Cubics;
using CoolPropSharp.Mixtures;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>
/// The formulas in closed form must give the same derivatives as the rules for sums, products and powers, or as finite
/// differences.
/// </summary>
[TestClass]
public sealed class CubicSeriesTests
{
    private const double Density = 9_000;

    private static readonly double[] s_fractions = [0.5, 0.3, 0.2];
    private static readonly double[] s_volumes = [3e-5, 7e-5, 5.5e-5];

    [TestMethod]
    [DataRow(-4e-5)]
    [DataRow(8e-5)]
    [DataRow(0.0)]
    public void Closed_forms_of_series_agree_with_the_general_rules(double factor)
    {
        PowerSeries x = PowerSeries.Variable(Density);
        PowerSeries sum = 1 + factor * x;

        AssertAreSame(sum.Log(), PowerSeries.LogOfOnePlus(factor, Density));
        AssertAreSame(x * sum.Reciprocal(), PowerSeries.RatioToOnePlus(factor, Density));
        AssertAreSame(sum, sum.SquareRoot() * sum.SquareRoot());
        AssertAreSame(sum.Power(0.5), sum.SquareRoot());
    }

    [TestMethod]
    public void A_logarithm_of_a_negative_number_is_not_a_number()
    {
        PowerSeries series = PowerSeries.LogOfOnePlus(-2 / Density, Density);

        Assert.IsTrue(double.IsNaN(series.Value) && double.IsNaN(series.Derivative(1)));
    }

    [TestMethod]
    public void Volumes_have_the_derivatives_of_their_polynomials()
    {
        CompositionSeries volume = VolumeAt(s_fractions).ToSeries(CompositionOrder.Third);

        AssertDerivatives(volume, x => VolumeAt(x).ToSeries(CompositionOrder.Third));
        for (int i = 0; i < s_fractions.Length; i++)
        {
            Assert.AreEqual(0, volume.Third(i, 0, 1).Value);
        }
    }

    [TestMethod]
    public void The_logarithm_of_a_volume_has_the_right_derivatives()
    {
        CompositionSeries LogarithmAt(double[] x) => VolumeAt(x).LogOfOnePlusProductWith(Density, CompositionOrder.Third);

        CompositionSeries logarithm = LogarithmAt(s_fractions);

        AssertAreSame(PowerSeries.LogOfOnePlus(VolumeAt(s_fractions).Value, Density), logarithm.Value);
        AssertDerivatives(logarithm, LogarithmAt);
    }

    [TestMethod]
    public void A_quotient_with_a_volume_has_the_right_derivatives()
    {
        CompositionSeries QuotientAt(double[] x) =>
            VolumeAt(x).Divide(OtherVolumeAt(x).LogOfOnePlusProductWith(Density, CompositionOrder.Third));

        AssertDerivatives(QuotientAt(s_fractions), QuotientAt);
    }

    /// <summary>A volume with first and second derivatives, as in VTPR.</summary>
    private static MixtureVolume VolumeAt(double[] fractions) => MixtureVolume.Combine(
        1.4, MixtureVolume.Quadratic(fractions, (i, j) => 0.5 * (s_volumes[i] + s_volumes[j]) * (i == j ? 1 : 0.9)),
        -0.3, MixtureVolume.Linear(fractions, i => s_volumes[i] * s_volumes[i] * 1e4));

    private static MixtureVolume OtherVolumeAt(double[] fractions) =>
        MixtureVolume.Quadratic(fractions, (i, j) => Math.Sqrt(s_volumes[i] * s_volumes[j]) * (i == j ? 1 : 1.1));

    /// <summary>Compares each derivative with the central difference of the one below. All x_i change independently.</summary>
    private static void AssertDerivatives(CompositionSeries middle, Func<double[], CompositionSeries> at)
    {
        for (int k = 0; k < s_fractions.Length; k++)
        {
            AssertSlope(k, at, series => series.Value, middle.First(k));
            for (int i = 0; i < s_fractions.Length; i++)
            {
                AssertSlope(k, at, series => series.First(i), middle.Second(i, k));
                for (int j = 0; j < s_fractions.Length; j++)
                {
                    AssertSlope(k, at, series => series.Second(i, j), middle.Third(i, j, k));
                }
            }
        }
    }

    private static void AssertSlope(
        int component, Func<double[], CompositionSeries> at, Func<CompositionSeries, PowerSeries> part, PowerSeries expected)
    {
        const double Step = 1e-4;
        PowerSeries Shifted(double change)
        {
            double[] fractions = [.. s_fractions];
            fractions[component] += change;
            return part(at(fractions));
        }

        PowerSeries above = Shifted(Step);
        PowerSeries below = Shifted(-Step);
        for (int order = 0; order <= 4; order++)
        {
            double slope = (above.Derivative(order) - below.Derivative(order)) / (2 * Step);
            double scale = Math.Abs(above.Derivative(order)) + Math.Abs(expected.Derivative(order));
            Assert.AreEqual(expected.Derivative(order), slope, 1e-6 * scale, $"derivative {order} with x{component}");
        }
    }

    private static void AssertAreSame(PowerSeries expected, PowerSeries actual)
    {
        for (int order = 0; order <= 4; order++)
        {
            double scale = Math.Abs(expected.Derivative(order)) + Math.Pow(Density, -order) * 1e-3;
            Assert.AreEqual(expected.Derivative(order), actual.Derivative(order), 1e-12 * scale, $"derivative {order}");
        }
    }
}
