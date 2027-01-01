using CoolPropSharp.Mixtures.Equilibrium;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>The derivatives of the properties of two phases must agree with the differences between neighbouring states.</summary>
[TestClass]
public sealed class PairPropertiesTests
{
    private const double Quality = 0.4;
    private const double Beside = 1e-4;

    [TestMethod]
    [DataRow(Property.MolarDensity)]
    [DataRow(Property.MolarEnthalpy)]
    [DataRow(Property.MolarEntropy)]
    [DataRow(Property.MolarInternalEnergy)]
    public void Derivatives_agree_with_differences(Property property)
    {
        BoilingStates mixture = new(["R32", "R125", "R1234yf"], new Composition(0.3, 0.3, 0.4));
        AssertAgree(mixture, KnownCondition.OfPressure(1e6), property); // The temperature changes, but not the pressure.
        AssertAgree(mixture, KnownCondition.OfTemperature(290), property); // The pressure changes, but not the temperature.
    }

    private static void AssertAgree(BoilingStates mixture, KnownCondition known, Property property)
    {
        PhasePair lower = mixture.At(known, Quality - Beside);
        PhasePair upper = mixture.At(known, Quality + Beside);
        PairProperty slopes = new PairProperties(mixture.At(known, Quality)).Of(property);

        double expected = new PairProperties(upper).Of(property).Value - new PairProperties(lower).Of(property).Value;
        double evaporation = Enumerable.Range(0, slopes.PerEvaporation.Length)
            .Sum(i => slopes.PerEvaporation[i] * (VapourOf(upper, i) - VapourOf(lower, i)));
        double actual = slopes.PerTemperature * (upper.Temperature - lower.Temperature)
            + slopes.PerPressure * (upper.Pressure - lower.Pressure)
            + evaporation;

        Assert.AreEqual(1, actual / expected, 1e-5, $"{property} at known {known}");
    }

    /// <summary>The amount of a component in the vapour of one mole of the mixture.</summary>
    private static double VapourOf(PhasePair pair, int component) => pair.Quality * pair.Vapour.Composition[component];

    private sealed class BoilingStates(string[] names, Composition composition)
    {
        private readonly QualityFlash _flash = new(MixtureFactory.EquationOf(names), composition);

        public PhasePair At(KnownCondition known, double quality) =>
            _flash.TryFind(known, quality) ?? throw new InvalidOperationException("The mixture does not boil here.");
    }
}
