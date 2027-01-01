using CoolPropSharp.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Checks the critical points and the spinodal.</summary>
[TestClass]
public sealed class CriticalPointTests
{
    [TestMethod]
    public void The_critical_point_is_that_of_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL. The two others have a negative pressure and are not stable.
        IReadOnlyList<CriticalPoint> points = SampleMixtures.MethaneEthane.FindCriticalPoints();

        CriticalPoint stable = points.Single(point => point.IsStable);
        EquilibriumAssert.AreClose(262.5286424489317, stable.Temperature, 1e-10);
        EquilibriumAssert.AreClose(6761718.32212401, stable.Pressure, 1e-9);
        EquilibriumAssert.AreClose(9016.626310648331, stable.MolarDensity, 1e-8);
        Assert.IsTrue(points.Where(point => !point.IsStable).All(point => point.Pressure < 0));
    }

    [TestMethod]
    [DataRow(false, 254.3470480678204, 8232371.982193668)]
    [DataRow(true, 254.3546208061289, 8252425.324680535)]
    public void The_critical_point_of_three_components_is_that_of_the_original(
        bool isGerg, double temperature, double pressure)
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MixtureModel mixture = isGerg ? SampleMixtures.LightGasOfGerg : SampleMixtures.LightGas;

        CriticalPoint stable = mixture.FindCriticalPoints().Single(point => point.IsStable);

        EquilibriumAssert.AreClose(temperature, stable.Temperature, 1e-9);
        EquilibriumAssert.AreClose(pressure, stable.Pressure, 1e-8);
    }

    /// <summary>
    /// A second stable critical point belongs to two liquids in the cold. Usually nobody means that one. The temperatures are
    /// recorded from the CoolProp 8.1.0 DLL, which finds only the first of these points.
    /// </summary>
    [TestMethod]
    [DataRow("Methane 0.7883 Ethane 0.2117", 227.33383)]
    [DataRow("Ethane 0.1915 IsoButane 0.8085", 397.01128)]
    [DataRow("HydrogenSulfide 0.4893 n-Hexane 0.5107", 475.34790)]
    [DataRow("Ethane 0.3554 Water 0.6446", 545.41272)]
    public void Of_several_stable_critical_points_that_of_gas_and_liquid_is_the_constant_of_the_mixture(
        string mixture, double temperature)
    {
        MixtureModel model = SampleMixtures.Parse(mixture);

        Assert.IsTrue(model.FindCriticalPoints().Count(point => point.IsStable) > 1);
        EquilibriumAssert.AreClose(temperature, model.Constant(Property.CriticalTemperature), 1e-7);
    }

    /// <summary>
    /// The spinodal of this mixture has a sharp corner close to its critical point. The temperature is recorded from the
    /// CoolProp 8.1.0 DLL.
    /// </summary>
    [TestMethod]
    public void A_corner_of_the_spinodal_does_not_hide_the_critical_point()
    {
        CriticalPoint[] stable =
            [.. SampleMixtures.Parse("n-Hexane 0.4892 Ethane 0.5108").FindCriticalPoints().Where(point => point.IsStable)];

        Assert.AreEqual(1, stable.Length);
        EquilibriumAssert.AreClose(463.30608, stable[0].Temperature, 1e-7);
        EquilibriumAssert.AreClose(6524628.39, stable[0].Pressure, 1e-6);
    }

    [TestMethod]
    public void A_van_der_Waals_mixture_of_equal_substances_has_the_critical_point_of_the_substance()
    {
        // The formulas are v = 3b, T = 8a/(27·b·R) and p = a/(27·b²).
        var solver = new MixtureSolver(new VanDerWaalsMixture(1, 1), new Composition(0.4, 0.6), MixtureOptions.Default);
        (double a, double b) = (VanDerWaalsMixture.AttractionOf(1), VanDerWaalsMixture.CovolumeOf(1));

        CriticalPoint point = solver.FindCriticalPoints()[0];

        EquilibriumAssert.AreClose(8 * a / (27 * b * VanDerWaalsMixture.GasConstant), point.Temperature, 1e-6);
        EquilibriumAssert.AreClose(a / (27 * b * b), point.Pressure, 1e-6);
        EquilibriumAssert.AreClose(1 / (3 * b), point.MolarDensity, 1e-3);
    }

    [TestMethod]
    [DataRow("Methane 0.5 Ethane 0.5")]
    [DataRow("Nitrogen 0.3 CarbonDioxide 0.7")]
    [DataRow("R32 0.6 R134a 0.4")]
    public void Inside_the_spinodal_a_mixture_decays_and_outside_it_resists(string mixture)
    {
        // On the spinodal, the second derivative of the Gibbs energy of mixing by the composition passes through zero. It is
        // calculated here with the tangent plane distance of two neighbouring compositions.
        MixtureModel model = SampleMixtures.Parse(mixture);
        IReadOnlyList<SpinodalPoint> all = model.CalculateSpinodal();
        double highest = all.Max(point => point.Temperature);
        SpinodalPoint[] points = [.. all.Where(point => point.Pressure > 1e5 && point.Temperature > 0.9 * highest)];

        Assert.IsTrue(points.Length > 10);
        foreach (SpinodalPoint point in points.Where((_, i) => i % 5 == 0))
        {
            MixtureState state = model.StateAt(
                Property.Temperature, point.Temperature, Property.MolarDensity, point.MolarDensity, Phase.Gas);
            EquilibriumAssert.AreClose(point.Pressure, state.Pressure, 1e-9);
            Assert.IsTrue(Resistance(model, point.Temperature * 1.01, point.MolarDensity) > 0, $"{point} above");
            Assert.IsTrue(Resistance(model, point.Temperature * 0.99, point.MolarDensity) < 0, $"{point} below");
        }
    }

    [TestMethod]
    public void The_stable_critical_point_lies_on_the_spinodal()
    {
        CriticalPoint critical = SampleMixtures.LightGas.FindCriticalPoints().Single(point => point.IsStable);

        SpinodalPoint[] points = [.. SampleMixtures.LightGas.CalculateSpinodal()];

        int next = Array.FindIndex(points, point => point.MolarDensity > critical.MolarDensity);
        double share = (critical.MolarDensity - points[next - 1].MolarDensity)
            / (points[next].MolarDensity - points[next - 1].MolarDensity);
        double temperature = points[next - 1].Temperature
            + share * (points[next].Temperature - points[next - 1].Temperature);
        EquilibriumAssert.AreClose(critical.Temperature, temperature, 1e-3);
    }

    /// <summary>
    /// The smallest curvature of the Helmholtz energy per volume when densities of components change at constant volume. For two
    /// components it has the sign of the determinant of d(ln f_i)/dn_j, taken from finite differences of the fugacities.
    /// </summary>
    private static double Resistance(MixtureModel model, double temperature, double density)
    {
        const double Step = 1e-4;
        double[] amounts = [.. model.Composition.Select(fraction => fraction * density)];
        double[] LogFugacities(int changed, double factor)
        {
            double[] others = [.. amounts.Select((amount, i) => i == changed ? amount * factor : amount)];
            MixtureState state = model.WithComposition(Composition.FromAmounts(others))
                .StateAt(Property.Temperature, temperature, Property.MolarDensity, others.Sum(), Phase.Gas);
            return [state.FugacityOf(0), state.FugacityOf(1)];
        }

        // The columns are the changes of ln f_1 and ln f_2 with the amount of one component.
        double[][] columns = [.. Enumerable.Range(0, 2).Select(changed =>
        {
            double[] above = LogFugacities(changed, 1 + Step);
            double[] below = LogFugacities(changed, 1 - Step);
            return above.Zip(below, (a, b) => Math.Log(a / b)).ToArray();
        })];
        double determinant = columns[0][0] * columns[1][1] - columns[0][1] * columns[1][0];
        return columns[0][0] > 0 ? determinant : -1;
    }
}
