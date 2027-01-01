using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>
/// Results that are known from elsewhere. "Test" values are the expected values in src/Tests/CoolProp-Tests.cpp of
/// CoolProp 8.1.0. "Recorded" values were calculated with its DLL, for states in which no error of the original is
/// known.
/// </summary>
[TestClass]
public class PcSaftReferenceValueTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property D = Property.MolarDensity;
    private const Property Q = Property.MolarQuality;

    [TestMethod]
    [DataRow("TOLUENE", 320, 9033.114359706229)]
    [DataRow("WATER", 274, 55530.40675319466)]
    [DataRow("ACETIC ACID", 305, 16965.6697209874)]
    [DataRow("DIMETHYL ETHER", 240, 15955.50941242)]
    public void Liquids_at_1_atm_have_the_densities_of_the_tests_of_the_original(
        string name, double temperature, double density)
    {
        MixtureState state = PcSaftModel.Create(name).StateAt(T, temperature, P, 101325);

        AssertAreClose(density, state[D], 1e-12);
        Assert.AreEqual(Phase.Liquid, state.Phase);
    }

    [TestMethod]
    public void Methanol_in_cyclohexane_has_the_density_of_the_tests_of_the_original()
    {
        MixtureState state = Mixture("METHANOL&CYCLOHEXANE", 0.055, 0.945).StateAt(T, 298.15, P, 101325);

        AssertAreClose(9368.903838750752, state.MolarDensity, 1e-12);
    }

    [TestMethod]
    [DataRow("TOLUENE", 300, 4177.1803639)]
    [DataRow("TOLUENE", 572.6667, 3290651.18)]
    [DataRow("WATER", 362, 66925.906816)]
    [DataRow("ACETIC ACID", 413.5385, 190061.78)]
    [DataRow("DIMETHYL ETHER", 300, 622763.506)]
    public void Vapour_pressures_agree_with_the_tests_of_the_original(string name, double temperature, double pressure)
    {
        // The original ends its search when the pressure changes by less than about 1e-6.
        MixtureState state = PcSaftModel.Create(name).StateAt(T, temperature, Q, 0);

        AssertAreClose(pressure, state.Pressure, 3e-6);
    }

    [TestMethod]
    [DataRow("TOLUENE", 8983.377722763931, -36809.9766593103, -50.81696643159278, -20294.462569042647)]
    [DataRow("ACETIC ACID", 16655.853047419932, -38925.26528219062, -47.42725801354586, -23511.40642778822)]
    [DataRow("DIMETHYL ETHER", 37.963459290365265, -93.81964844473114, -0.08427665187869329, -66.42973658415582)]
    public void Residual_energies_agree_with_recorded_values(
        string name, double density, double enthalpy, double entropy, double gibbsEnergy)
    {
        MixtureState state = PcSaftModel.Create(name).StateAt(T, 325, D, density);

        AssertAreClose(enthalpy, state[Property.ResidualMolarEnthalpy], 1e-12);
        AssertAreClose(entropy, state[Property.ResidualMolarEntropy], 1e-12);
        AssertAreClose(gibbsEnergy, state[Property.ResidualMolarGibbsEnergy], 1e-12);
    }

    [TestMethod]
    public void Fugacity_coefficients_agree_with_recorded_values()
    {
        MixtureState neutral = Mixture("METHANOL&CYCLOHEXANE", 0.4, 0.6).StateAt(T, 300, D, 12000, Phase.Liquid);
        MixtureState salt = Mixture("Na+&Cl-&WATER", 0.02, 0.02, 0.96).StateAt(T, 380, D, 54500, Phase.Liquid);

        AssertLogarithms(neutral, -3.1465579195844398, -3.6300262054688495);
        AssertLogarithms(salt, -6.710671187479328, -1.4595480317491316, -5.569151026567328);
    }

    [TestMethod]
    public void Methane_in_benzene_boils_as_in_the_tests_of_the_original()
    {
        // The test names H.-M. Lin et al., J. Chem. Eng. Data 24 (1979) 146 as the source. The test of the opposite
        // search, for the temperature, is switched off there, because the original does not find it.
        PcSaftModel mixture = Mixture("METHANE&BENZENE", 0.0252, 0.9748);

        AssertAreClose(1816840.45112607, mixture.StateAt(T, 421.05, Q, 0).Pressure, 2e-6);
        AssertAreClose(421.05, mixture.StateAt(P, 1816840.45112607, Q, 0).Temperature, 1e-6);
    }

    [TestMethod]
    public void Methane_in_benzene_at_high_pressure_boils_close_to_the_measurement()
    {
        // 6.691 MPa was measured by T. J. Hughes et al., J. Chem. Thermodyn. 85 (2015) 141, as quoted by a test of the
        // original that is switched off, because the original does not find this state. PC-SAFT with the interaction of
        // the library is 7 % lower. This only shows that the right kind of state was found.
        MixtureState state = Mixture("METHANE&BENZENE", 0.119, 0.881).StateAt(T, 348.15, Q, 0);

        AssertAreClose(6691000, state.Pressure, 0.1);
    }

    [TestMethod]
    public void The_bubble_pressure_of_methanol_and_cyclohexane_agrees_with_the_test_of_the_original()
    {
        MixtureState state = Mixture("METHANOL&CYCLOHEXANE", 0.3, 0.7).StateAt(T, 327.48, Q, 0);

        AssertAreClose(96634.2439, state.Pressure, 2e-6);
    }

    [TestMethod]
    [DataRow(403.574, 0.9898662364, 274890.4)]
    [DataRow(372.774, 0.2691800943, 72915.92)]
    public void Water_with_acetic_acid_and_an_own_interaction_agrees_with_the_test_of_the_original(
        double temperature, double water, double pressure)
    {
        PcSaftModel mixture = PcSaftModel.Create(
            [PcSaftComponent.Find("WATER"), PcSaftComponent.Find("ACETIC ACID")],
            new Composition(water, 1 - water),
            new Dictionary<(int, int), PcSaftInteraction> { [(0, 1)] = new(-0.127) });

        AssertAreClose(pressure, mixture.StateAt(T, temperature, Q, 0).Pressure, 2e-6);
    }

    private static PcSaftModel Mixture(string names, params double[] fractions) =>
        PcSaftModel.Create(names.Split('&'), new Composition(fractions));

    private static void AssertLogarithms(MixtureState state, params double[] expected)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], Math.Log(state.FugacityCoefficientOf(i)), 1e-11, $"component {i}");
        }
    }
}
