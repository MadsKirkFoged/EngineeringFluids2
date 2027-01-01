using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.Interactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// Pairs for which T. Neumann and others, Int. J. Thermophys. 44 (2023) 178 (EOS-CG-2021), have newer parameters than CoolProp. The
/// database of Clapeyron.jl has the same numbers. They are only used with <see cref="MixtureOptions.UseNewerInteractions"/>.
/// </summary>
[TestClass]
public sealed class NewerPairTests
{
    private static readonly MixtureOptions s_newer = new() { UseNewerInteractions = true };

    /// <summary>Table 4: betaT, gammaT, betaV and gammaV, and F. The order of the fluids is that of the table.</summary>
    [TestMethod]
    [DataRow("CarbonDioxide", "Argon", 0.998705, 1.039675, 1.003766, 1.013833, 1)]
    [DataRow("CarbonDioxide", "CarbonMonoxide", 0.989782, 1.162130, 1.033802, 1.000162, 1)]
    [DataRow("CarbonDioxide", "SulfurDioxide", 1.020063, 1.007975, 0.889865, 1.005778, 0)]
    [DataRow("Methane", "Water", 1.263000, 0.748000, 1.176000, 1.038000, 1)]
    [DataRow("HydrogenSulfide", "Water", 0.960526, 0.924026, 0.945818, 1.189702, 1)]
    [DataRow("Argon", "Ammonia", 1.146326, 0.998353, 0.756526, 1.041113, 1)]
    [DataRow("SulfurDioxide", "Oxygen", 0.927961, 1.035878, 1.219246, 1.660632, 0)]
    [DataRow("SulfurDioxide", "Methane", 0.999432, 1.115714, 1.315534, 1.119543, 0)]
    [DataRow("Chlorine", "HydrogenChloride", 1.007373, 0.968865, 0.928100, 0.917288, 0)]
    [DataRow("SulfurDioxide", "HydrogenChloride", 1.002605, 1.048380, 1.000000, 1.000000, 0)]
    public void They_have_the_published_parameters(
        string first, string second, double betaT, double gammaT, double betaV, double gammaV, double factor)
    {
        BinaryInteraction newer = PairOf(first, second, s_newer);
        BinaryInteraction usual = PairOf(first, second, MixtureOptions.Default);

        Assert.AreEqual((betaT, gammaT, betaV, gammaV, factor), (
            newer.TemperatureBeta, newer.TemperatureGamma, newer.VolumeBeta, newer.VolumeGamma, newer.DepartureFactor));
        Assert.AreNotEqual(gammaT, usual.TemperatureGamma);
    }

    /// <summary>
    /// In a thin gas the parameters hardly matter, and all of them were fitted to measurements of the same fluids. A slip in one of
    /// the many numbers would show as a large difference.
    /// </summary>
    [TestMethod]
    [DataRow("CarbonDioxide", "Argon", 350, 0.01)]
    [DataRow("CarbonDioxide", "CarbonMonoxide", 350, 0.01)]
    [DataRow("CarbonDioxide", "SulfurDioxide", 450, 0.03)]
    [DataRow("Methane", "Water", 650, 0.03)]
    [DataRow("HydrogenSulfide", "Water", 650, 0.03)]
    [DataRow("Argon", "Ammonia", 450, 0.03)]
    [DataRow("SulfurDioxide", "Oxygen", 450, 0.03)]
    [DataRow("SulfurDioxide", "Methane", 450, 0.03)]
    [DataRow("Chlorine", "HydrogenChloride", 450, 0.03)]
    [DataRow("SulfurDioxide", "HydrogenChloride", 450, 0.03)]
    public void A_gas_hardly_differs_from_that_with_the_usual_parameters(
        string first, string second, double temperature, double largestDifference)
    {
        const double Density = 1000;
        double PressureWith(MixtureOptions options) => MultiFluidModel.Create([first, second], new Composition(0.5, 0.5), options)
            .StateAt(Property.Temperature, temperature, Property.MolarDensity, Density, Phase.Gas).Pressure;

        double expected = PressureWith(MixtureOptions.Default);

        Assert.AreEqual(expected, PressureWith(s_newer), largestDifference * expected);
    }

    /// <summary>
    /// The functions as table 5 of the article prints them: n, t and d, then l for a term with exp(-delta^l), or
    /// eta, beta, gamma and epsilon for a bell.
    /// </summary>
    [TestMethod]
    [DataRow("CarbonDioxide-CarbonMonoxide-EOS-CG-2021", new[] {
        1.861, 2.82, 1, 0, 0, 0, 0, 0, -4.017, 3.26, 1, 0, 0, 0, 0, 0, 0.2734, 0.94, 2, 1, 0, 0, 0, 0, 2.393, 3.944, 4, 1, 0, 0, 0, 0,
        26.46, 2.53, 1, 0, 0.385, 0.144, 5.1, 0.109, -1.213, 4.38, 1, 0, 0.295, 0.31, 1.661, 2.596 })]
    [DataRow("Methane-Water-EOS-CG-2021", new[] {
        3.3, 1.1, 1, 0, 0, 0, 0, 0, -2.88, 0.8, 1, 0, 0, 0, 0, 0, 9.6, 0.8, 1, 1, 0, 0, 0, 0, -11.7, 1, 1, 1, 0, 0, 0, 0,
        2.13, 4, 2, 1, 0, 0, 0, 0, -0.53, 3.4, 4, 1, 0, 0, 0, 0 })]
    [DataRow("HydrogenSulfide-Water-EOS-CG-2021", new[] {
        0.17, 0.9, 1, 0, 0, 0, 0, 0, -0.1116, 4.04, 1, 0, 0, 0, 0, 0, 0.121, 6.88, 2, 1, 0, 0, 0, 0, -0.002352, 8.15, 4, 1, 0, 0, 0, 0,
        -0.0431, 5.35, 8, 2, 0, 0, 0, 0, 0.7764, 2.7, 1, 1, 0, 0, 0, 0 })]
    [DataRow("Argon-Ammonia-EOS-CG-2021", new[] {
        0.2350785, 2.3, 3, 1, 0, 0, 0, 0, -1.913776, 1.65, 1, 0, 1.3, 0.6, 0.9, 0.31, 1.624062, 0.42, 1, 0, 1.5, 0.5, 1.5, 0.39 })]
    public void They_have_the_published_departure(string name, double[] numbers)
    {
        const int NumbersPerTerm = 8;
        HelmholtzEnergy function = DepartureFunctionLibrary.Shipped.Find(name);
        foreach ((double tau, double delta) in new[] { (1.3, 0.4), (0.7, 1.8), (1, 1) })
        {
            double expected = numbers.Chunk(NumbersPerTerm).Sum(k => k[0] * Math.Pow(tau, k[1]) * Math.Pow(delta, k[2])
                * (k[3] > 0 ? Math.Exp(-Math.Pow(delta, k[3])) : 1)
                * Math.Exp(-k[4] * Math.Pow(delta - k[7], 2) - k[5] * Math.Pow(tau - k[6], 2)));

            Assert.AreEqual(expected, function.At(tau, delta).Value, 1e-12 * Math.Max(1, Math.Abs(expected)));
        }
    }

    /// <summary>The bells of this function depend on temperature only by a power, as in GERG-2008.</summary>
    [TestMethod]
    [DataRow(1.3, 0.4)]
    [DataRow(0.7, 1.8)]
    public void Carbon_dioxide_and_argon_have_the_published_departure(double tau, double delta)
    {
        double expected = -0.0656 * Math.Pow(delta, 2) * Math.Pow(tau, 3.22) + 0.0237 * Math.Pow(delta, 3) * Math.Pow(tau, 2.9)
            + 3.5217 * delta * Math.Pow(tau, 1.9) * Bell(1.243, 0.65, 1.208)
            - 2.831 * delta * Math.Pow(tau, 1.57) * Bell(1.072, 0.727, 0.82)
            - 1.406 * delta * Math.Pow(tau, 2.73) * Bell(1.465, 0.648, 1.527)
            + 0.864 * Math.Pow(delta, 2) * Math.Pow(tau, 1.08) * Bell(0.946, 0.706, 0.86);

        HelmholtzEnergy function = DepartureFunctionLibrary.Shipped.Find("CarbonDioxide-Argon-EOS-CG-2021");

        Assert.AreEqual(expected, function.At(tau, delta).Value, 1e-13);

        double Bell(double eta, double epsilon, double beta) =>
            Math.Exp(-eta * Math.Pow(delta - epsilon, 2) - beta * (delta - 0.5));
    }

    private static BinaryInteraction PairOf(string first, string second, MixtureOptions options) =>
        MultiFluidModel.Create([first, second], new Composition(0.5, 0.5), options).InteractionBetween(0, 1);
}
