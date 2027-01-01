using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.AmmoniaWater;

/// <summary>
/// Compares <see cref="AmmoniaWaterModel"/> with every check value in tables 6, 7 and 8 of IAPWS G4-01(2001). The values are
/// written as they are printed there, and the last digit has to be right.
/// </summary>
[TestClass]
public sealed class AmmoniaWaterReferenceValueTests
{
    [TestMethod]
    [DataRow(0.1, 600.0, 35.0, "-13734.1763", "32.1221333", "53.3159544", "883.925596")]
    [DataRow(0.1, 600.0, 4.0, "-16991.6697", "12.7721090", "52.7644553", "471.762394")]
    [DataRow(0.5, 500.0, 32.0, "-12109.5369", "21.3208159", "58.0077346", "830.295833")]
    [DataRow(0.5, 500.0, 1.0, "-18281.3020", "3.6423080", "36.8228098", "510.258362")]
    [DataRow(0.9, 400.0, 30.0, "-6986.4869", "22.2830797", "51.8072415", "895.748711")]
    [DataRow(0.9, 400.0, 0.5, "-13790.6278", "1.5499708", "32.9703870", "478.608147")]
    public void A_single_phase_has_the_published_properties(
        double ammonia,
        double temperature,
        double litreDensity,
        string helmholtzEnergy,
        string megapascal,
        string heatCapacity,
        string speedOfSound)
    {
        foreach (MixtureModel model in InBothOrders(ammonia))
        {
            MixtureState state = model.StateAt(
                Property.Temperature, temperature, Property.MolarDensity, 1000 * litreDensity);

            AssertPrinted(helmholtzEnergy, state[Property.MolarHelmholtzEnergy]);
            AssertPrinted(megapascal, state.Pressure / 1e6);
            AssertPrinted(heatCapacity, state[Property.MolarIsochoricHeatCapacity]);
            AssertPrinted(speedOfSound, state.SpeedOfSound);
        }
    }

    [TestMethod]
    [DataRow(0.2, 300.0, "0.040710", "0.9360", "51.941", "0.01640")]
    [DataRow(0.4, 400.0, "2.5545", "0.9363", "43.318", "0.8608")]
    [DataRow(0.6, 500.0, "16.698", "0.7844", "25.459", "8.86")]
    public void A_boiling_liquid_has_the_published_vapour(
        double ammonia, double temperature, string megapascal, string inVapour, string liquid, string vapour)
    {
        foreach (MixtureModel model in InBothOrders(ammonia))
        {
            MixtureState state = model.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);

            AssertPrinted(megapascal, state.Pressure / 1e6);
            AssertPrinted(inVapour, AmmoniaIn(state.Vapour!));
            AssertPrinted(liquid, state.Liquid!.MolarDensity / 1000);
            AssertPrinted(vapour, state.Vapour!.MolarDensity / 1000);
        }
    }

    [TestMethod]
    [DataRow(0.2, 300.0, "0.00437062", "0.010672", "55.16434", "0.00175506")]
    [DataRow(0.4, 400.0, "0.394694", "0.051541", "50.83187", "0.122658")]
    [DataRow(0.6, 500.0, "6.52607", "0.22135", "39.93714", "2.00730")]
    public void A_condensing_vapour_has_the_published_liquid(
        double ammonia, double temperature, string megapascal, string inLiquid, string liquid, string vapour)
    {
        foreach (MixtureModel model in InBothOrders(ammonia))
        {
            MixtureState state = model.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);

            AssertPrinted(megapascal, state.Pressure / 1e6);
            AssertPrinted(inLiquid, AmmoniaIn(state.Liquid!));
            AssertPrinted(liquid, state.Liquid!.MolarDensity / 1000);
            AssertPrinted(vapour, state.Vapour!.MolarDensity / 1000);
        }
    }

    private static MixtureModel[] InBothOrders(double ammonia) =>
    [
        Fluid.LoadMixture(["Ammonia", "Water"], new Composition(ammonia, 1 - ammonia)),
        Fluid.LoadMixture(["Water", "Ammonia"], new Composition(1 - ammonia, ammonia)),
    ];

    private static double AmmoniaIn(MixtureState phase) =>
        phase.Model.Composition[phase.Model.Components[0] == "Ammonia" ? 0 : 1];

    /// <summary>The value rounded to the printed digits must be the printed number.</summary>
    private static void AssertPrinted(string printed, double value)
    {
        int decimals = printed.Length - printed.IndexOf('.') - 1;
        double halfOfLastDigit = 0.5 * Math.Pow(10, -decimals);
        Assert.AreEqual(double.Parse(printed, CultureInfo.InvariantCulture), value, 1.0001 * halfOfLastDigit);
    }
}
