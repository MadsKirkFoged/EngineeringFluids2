using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>EOS-LNG against table 16 of M. Thol et al., J. Phys. Chem. Ref. Data 48 (2019) 033102.</summary>
[TestClass]
public class EosLngTests
{
    /// <remarks>
    /// The states have 60 mol % of methane. The first density is printed in mol/dm³, although the table says mol/m³ and the others
    /// have this unit. At the liquid densities, the last printed digit changes the pressure by about 1E-6.
    /// </remarks>
    [TestMethod]
    [DataRow("n-butane", 150, 18002.169, 10, 77.267071, 1403.3993, -22943.229, -116.52476, -6020.0044)]
    [DataRow("n-butane", 300, 30, 0.074343218, 61.334843, 294.99437, 61.371614, 8.4300240, -4945.7429)]
    [DataRow("isobutane", 160, 17241.868, 5, 74.785284, 1331.9880, -21294.389, -107.68110, -4355.4044)]
    [DataRow("isobutane", 350, 100, 0.28707693, 67.807492, 314.72845, 3166.9980, 6.8573366, -2103.8391)]
    [DataRow("n-pentane", 130, 17089.860, 8, 79.265640, 1625.1808, -28032.170, -137.18563, -10666.152)]
    [DataRow("n-pentane", 400, 500, 1.5482355, 90.379908, 293.73614, 7003.4459, 3.9203586, 2338.8314)]
    [DataRow("isopentane", 170, 16073.699, 5, 73.858626, 1124.0030, -23615.595, -109.92284, -5239.7800)]
    [DataRow("isopentane", 380, 450, 1.3276094, 84.553729, 285.77896, 5619.9888, 1.5214116, 2091.6092)]
    public void The_published_states_are_met(
        string second, double temperature, double density, double pressure, double heatCapacity, double speedOfSound,
        double enthalpy, double entropy, double helmholtzEnergy)
    {
        MixtureState state = StateOf(second, temperature, density);

        Assert.AreEqual(pressure, state.Pressure / 1e6, 2.5e-6 * pressure);
        AssertClose(heatCapacity, state[Property.MolarIsobaricHeatCapacity]);
        AssertClose(speedOfSound, state.SpeedOfSound);
        AssertClose(enthalpy, state[Property.MolarEnthalpy]);
        AssertClose(entropy, state[Property.MolarEntropy]);
        AssertClose(helmholtzEnergy, state[Property.MolarHelmholtzEnergy]);
    }

    /// <summary>The table has these states at a density of zero.</summary>
    [TestMethod]
    [DataRow("n-butane", 200, 50.685467, 245.98640, -5437.2169)]
    [DataRow("isobutane", 210, 49.836159, 252.48358, -4824.3458)]
    [DataRow("n-pentane", 280, 66.877640, 262.83238, -1236.8530)]
    [DataRow("isopentane", 220, 57.100707, 235.86043, -4921.2983)]
    public void The_published_states_of_the_ideal_gas_are_met(
        string second, double temperature, double heatCapacity, double speedOfSound, double enthalpy)
    {
        MixtureState state = StateOf(second, temperature, 1e-7);

        AssertClose(heatCapacity, state[Property.MolarIsobaricHeatCapacity]);
        AssertClose(speedOfSound, state.SpeedOfSound);
        AssertClose(enthalpy, state[Property.MolarEnthalpy]);
    }

    [TestMethod]
    public void Other_pairs_are_those_of_GERG_2008()
    {
        Assert.AreEqual(DensityOf(GergEdition.Gerg2008), DensityOf(GergEdition.EosLng));

        static double DensityOf(GergEdition edition) => GergModel
            .Create(edition, ["methane", "ethane", "nitrogen"], new Composition(0.9, 0.08, 0.02))
            .StateAt(Property.Temperature, 110, Property.Pressure, 1e6).MolarDensity;
    }

    [TestMethod]
    public void A_fluid_string_selects_it()
    {
        double lng = CoolProp.PropsSI("Dmolar", "T", 110, "P", 5e5, "EOSLNG::Methane[0.95]&IsoButane[0.05]");
        double gerg = CoolProp.PropsSI("Dmolar", "T", 110, "P", 5e5, "GERG2008::Methane[0.95]&IsoButane[0.05]");

        Assert.AreNotEqual(gerg, lng);
        Assert.AreEqual(gerg, lng, 0.005 * gerg);
        Assert.AreEqual(
            CoolProp.PropsSI("Dmolar", "T", 110, "P", 5e5, "GERG2008::Methane"),
            CoolProp.PropsSI("Dmolar", "T", 110, "P", 5e5, "EOSLNG::Methane"));
    }

    private static MixtureState StateOf(string second, double temperature, double density) => GergModel
        .Create(GergEdition.EosLng, ["methane", second], new Composition(0.6, 0.4))
        .StateAt(Property.Temperature, temperature, Property.MolarDensity, density, density > 1000 ? Phase.Liquid : Phase.Gas);

    private static void AssertClose(double expected, double actual) =>
        Assert.AreEqual(expected, actual, 2e-7 * Math.Abs(expected));
}
