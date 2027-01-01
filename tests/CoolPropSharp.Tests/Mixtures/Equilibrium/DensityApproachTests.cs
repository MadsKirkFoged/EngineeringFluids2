using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// The short search for a density must not contradict <see cref="Isotherm"/>, which examines the whole pressure curve.
/// </summary>
[TestClass]
public sealed class DensityApproachTests
{
    private const int Count = 3000;

    [TestMethod]
    [DataRow("CarbonDioxide", "R32", "R1234yf")]
    [DataRow("CarbonDioxide", "n-Propane", "Ethane")]
    [DataRow("Methane", "Ethane", "Nitrogen")]
    [DataRow("R125", "R143a", "R134a")]
    [DataRow("Methane", "n-Hexane", "Hydrogen")]
    [DataRow("R32", "R1234ze(E)", "R1234yf")]
    public void What_it_decides_agrees_with_the_whole_curve(params string[] fluids)
    {
        var random = new Random(5);
        (int densities, int ends) = (0, 0);
        for (int i = 0; i < Count; i++)
        {
            // Every second mixture is almost pure, as many trial phases are.
            double[] amounts = [.. fluids.Select(_ => Math.Pow(random.NextDouble(), i % 2 == 0 ? 1 : 12))];
            IMixtureAtComposition mixture = MixtureFactory.EquationOf(fluids, [.. Composition.FromAmounts(amounts)]);
            double temperature = mixture.Equation.ReducingTemperature * (0.6 + 0.8 * random.NextDouble());
            double pressure = Math.Pow(10, 4 + 3.5 * random.NextDouble());
            var curve = new Isotherm(mixture, temperature);
            string where = $"{temperature} K, {pressure} Pa, {mixture.Composition}";

            DensityApproach liquid = DensityApproach.From(Side.Liquid, mixture, temperature, pressure);
            DensityApproach gas = DensityApproach.From(Side.Gas, mixture, temperature, pressure);

            AssertAgrees(liquid, curve.LiquidDensityAt(pressure), "liquid at " + where);
            AssertAgrees(gas, curve.GasDensityAt(pressure), "gas at " + where);
            densities += gas is { IsCertain: true, Density: not null } ? 1 : 0;
            ends += liquid.Ends ? 1 : 0;
        }

        Assert.IsTrue(densities > Count / 2 && ends > Count / 50, $"{densities} densities, {ends} ends");
    }

    private static void AssertAgrees(DensityApproach found, double? expected, string where)
    {
        if (found.Ends)
        {
            Assert.IsNull(expected, $"The branch reaches the pressure at {where}.");
        }
        else if (found is { IsCertain: true, Density: { } density })
        {
            Assert.IsNotNull(expected, $"There is no such density at {where}.");
            Assert.AreEqual(1, density / expected.Value, 1e-7, where);
        }
    }
}
