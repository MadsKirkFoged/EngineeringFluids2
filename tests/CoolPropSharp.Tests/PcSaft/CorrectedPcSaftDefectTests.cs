using CoolPropSharp.Data;
using CoolPropSharp.PcSaft;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PcSaft;

/// <summary>
/// Proven errors of CoolProp 8.1.0 with its backend PCSAFT. docs/DIFFERENCES.md lists them under the same references.
/// Results of the original in the comments were recorded from its DLL.
/// </summary>
/// <remarks>
/// The original calculates the Helmholtz energy itself without an error, but some of its derivatives are wrong. So the
/// right values in these tests follow from the energy of the original by finite differences.
/// </remarks>
[TestClass]
public class CorrectedPcSaftDefectTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property D = Property.MolarDensity;
    private const Property Q = Property.MolarQuality;
    private const Property H = Property.ResidualMolarEnthalpy;

    [TestMethod]
    public void Defect_09_B2_water_at_ambient_conditions_is_a_liquid()
    {
        // The original returns 50.675 mol/m³, although water boils at 997.459 Pa here.
        PcSaftModel water = PcSaftModel.Create("WATER");

        MixtureState state = water.StateAt(T, 280, P, 101325);

        Assert.IsTrue(water.StateAt(T, 280, Q, 0).Pressure < 1100);
        Assert.AreEqual(Phase.Liquid, state.Phase);
        AssertAreClose(55504.58694550491, state.MolarDensity, 1e-12);
    }

    [TestMethod]
    [DataRow("METHANE", 300, 1e5)]
    [DataRow("PROPANE", 400, 1e6)]
    public void Defect_09_B3_a_supercritical_gas_is_found_from_temperature_and_pressure(
        string name, double temperature, double pressure)
    {
        // The original finds no solution, but it calculates the right pressure from the density that is found here.
        PcSaftModel model = PcSaftModel.Create(name);

        MixtureState state = model.StateAt(T, temperature, P, pressure);

        AssertAreClose(pressure, model.StateAt(T, temperature, D, state.MolarDensity).Pressure, 1e-13);
        double idealDensity = pressure / (state[Property.GasConstant] * temperature);
        Assert.AreEqual(1, state.MolarDensity / idealDensity, 0.1);
    }

    [TestMethod]
    public void Defect_09_B4_the_enthalpy_of_a_mixture_of_dipoles_is_the_slope_of_the_energy()
    {
        // The original returns -24344.885 J/mol. From its own Helmholtz energy at 299.4 to 300.6 K follow -24347.65083.
        AssertAreClose(-24347.65083, TwoDipoles().StateAt(T, 300, D, 14500, Phase.Liquid)[H], 1e-9);
    }

    [TestMethod]
    public void Defect_09_B5_the_enthalpy_with_bonds_between_different_molecules_is_the_slope_of_the_energy()
    {
        // The original returns -57993.315 J/mol. From its own Helmholtz energy follow -57843.95513.
        PcSaftModel mixture = Mixture("METHANOL&1-OCTANOL", 0.4, 0.6);

        AssertAreClose(-57843.95513, mixture.StateAt(T, 300, D, 9000, Phase.Liquid)[H], 1e-9);
    }

    [TestMethod]
    [DataRow("WATER", new[] { 1.0 }, 325, 54794, -42903.54574, DisplayName = "water, the original returns -42723.659")]
    [DataRow("Na+&Cl-&WATER", new[] { 0.02, 0.02, 0.96 }, 380, 54500, -38143.51091,
        DisplayName = "salt solution, the original returns -40138.527")]
    [DataRow("Na+&Cl-&WATER", new[] { 0.0907304774758426, 0.0907304774758426, 0.8185390450483148 }, 298.15, 62500,
        -28075.25471, DisplayName = "strong salt solution, the original returns -34918.606")]
    public void Defect_09_B6_the_enthalpy_includes_all_parameters_that_change_with_temperature(
        string names, double[] fractions, double temperature, double density, double enthalpy)
    {
        // The segment diameter and the permittivity of water and the interaction of water with Na+ depend on temperature.
        // The expected values follow from the Helmholtz energy of the original.
        MixtureState state = Mixture(names, fractions).StateAt(T, temperature, D, density, Phase.Liquid);

        AssertAreClose(enthalpy, state[H], 1e-9);
    }

    [TestMethod]
    public void Defect_09_B7_the_fugacity_coefficients_of_dipoles_are_the_changes_of_the_energy()
    {
        // The original returns -2.7984318 and -5.8558930. If the amounts change in its Helmholtz energy, the values below
        // follow. The average of both values is right in the original too, so the usual check does not reveal the error.
        MixtureState state = TwoDipoles().StateAt(T, 300, D, 14500, Phase.Liquid);

        Assert.AreEqual(-2.8899308867, Math.Log(state.FugacityCoefficientOf(0)), 1e-9);
        Assert.AreEqual(-5.7948935890, Math.Log(state.FugacityCoefficientOf(1)), 1e-9);
    }

    [TestMethod]
    public void Defect_09_B8_a_salt_solution_boils_at_the_same_temperature_and_pressure_in_both_directions()
    {
        // The original finds 2930.86 Pa at 298.15 K, and for this pressure 298.719 K.
        PcSaftModel mixture = Mixture("Na+&Cl-&WATER", 0.0907304774758426, 0.0907304774758426, 0.8185390450483148);

        double pressure = mixture.StateAt(T, 298.15, Q, 0).Pressure;

        AssertAreClose(298.15, mixture.StateAt(P, pressure, Q, 0).Temperature, 1e-12);
        AssertAreClose(2387.42669687, pressure, 5e-3, "expected value of the test of the original, which allows 23 %");
    }

    [TestMethod]
    public void Defect_10_7_8_a_boiling_mixture_has_two_different_phases()
    {
        // The original returns 800 K, where the mixture is a gas of 75.2 mol/m³ and does not boil at any pressure.
        PcSaftModel mixture = Mixture("METHANE&N-BUTANE", 0.5, 0.5);

        MixtureState state = mixture.StateAt(P, 5e5, Q, 0);

        AssertAreClose(138.6564309625810, state.Temperature, 1e-10);
        AssertAreClose(5e5, mixture.StateAt(T, state.Temperature, Q, 0).Pressure, 1e-10);
        Assert.IsTrue(state.Vapour!.Model.Composition[0] > 0.99);
        Assert.IsTrue(state.Liquid!.MolarDensity > 10 * state.Vapour.MolarDensity);
    }

    [TestMethod]
    public void Defect_09_P1_the_missed_liquid_of_a_mixture_is_found_from_temperature_and_pressure()
    {
        // The original returns a uniform gas of 278.675 mol/m³. The two phases found here have a lower Gibbs energy.
        PcSaftModel mixture = Mixture("METHANE&N-BUTANE", 0.5, 0.5);

        MixtureState state = mixture.StateAt(T, 240, P, 5e5);
        MixtureState gas = mixture.StateAt(T, 240, P, 5e5, Phase.Gas);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        AssertAreClose(278.675, gas.MolarDensity, 1e-5);
        double gibbsOfPhases = 0;
        double gibbsOfGas = 0;
        for (int i = 0; i < 2; i++)
        {
            gibbsOfPhases += 0.5 * Math.Log(state.FugacityOf(i));
            gibbsOfGas += 0.5 * Math.Log(gas.FugacityOf(i));
        }

        Assert.IsTrue(gibbsOfPhases < gibbsOfGas - 0.05, $"{gibbsOfPhases}, {gibbsOfGas}");
    }

    [TestMethod]
    public void Defect_09_P2_a_mixture_of_two_phases_has_the_pressure_that_belongs_to_its_density()
    {
        // The original returns the bubble pressure 6822434.7 Pa for every density in the two-phase region. But a
        // mixture only has this pressure when all of it is liquid.
        PcSaftModel mixture = Mixture("METHANE&N-BUTANE", 0.5, 0.5);

        MixtureState state = mixture.StateAt(T, 240, D, 500);

        AssertAreClose(505646.969327529, state.Pressure, 1e-9);
        AssertAreClose(500, mixture.StateAt(T, 240, P, state.Pressure).MolarDensity, 1e-8);
    }

    [TestMethod]
    public void Defect_09_P3_the_residual_enthalpy_of_two_phases_is_that_of_liquid_and_vapour_together()
    {
        // The original evaluates the equation at the density of both phases together, where no uniform phase can exist.
        PcSaftModel propane = PcSaftModel.Create("PROPANE");
        MixtureState liquid = propane.StateAt(T, 300, Q, 0);
        MixtureState vapour = propane.StateAt(T, 300, Q, 1);

        MixtureState half = propane.StateAt(T, 300, Q, 0.5);

        AssertAreClose(0.5 * (liquid[H] + vapour[H]), half[H], 1e-12);
    }

    [TestMethod]
    public void Defect_09_P9_a_mixture_has_the_mass_quality_that_was_asked_for()
    {
        // The original returns 5339808.94 Pa and the molar quality 0.187933. For this molar quality the original itself
        // calculates the mass quality 0.162365, and for 0.196010538 it calculates 0.1697548 and the pressure below.
        PcSaftModel mixture = Mixture("METHANE&CARBON DIOXIDE", 0.1362, 0.8638);

        MixtureState state = mixture.StateAt(T, 268.3305, Property.MassQuality, 0.1697548);

        AssertAreClose(0.1697548, state[Property.MassQuality], 1e-9);
        AssertAreClose(0.196010538, state[Q], 1e-8);
        AssertAreClose(5301583.475, state.Pressure, 1e-7);
    }

    [TestMethod]
    [DataRow("N-BUTANE", 4, 10, 0)]
    [DataRow("1-HEXENE", 6, 12, 0)]
    [DataRow("2-OCTANONE", 8, 16, 1)]
    [DataRow("3-OCTANONE", 8, 16, 1)]
    public void Defect_09_P4_mistyped_molar_masses_are_corrected(string name, int carbon, int hydrogen, int oxygen)
    {
        double fromFormula = (carbon * 12.011 + hydrogen * 1.008 + oxygen * 15.999) / 1000;

        AssertAreClose(fromFormula, PcSaftComponent.Find(name).MolarMass, 2e-5);
    }

    [TestMethod]
    public void The_data_file_still_has_the_mistyped_molar_masses()
    {
        // If the file is updated some day, the corrections in PcSaftReader are superfluous.
        string text = DataArchive.ReadText(PcSaftReader.ComponentFile);

        StringAssert.Contains(text, "0.055123");
        StringAssert.Contains(text, "0.084616");
        StringAssert.Contains(text, "0.12888");
    }

    /// <summary>
    /// The original has the parameters of butyl ethanoate under this name and returns 399.467 K. The measured value is from the NIST
    /// Chemistry WebBook: 372.2 ± 0.5 K.
    /// </summary>
    [TestMethod]
    public void Defect_09_P10_ethyl_propanoate_boils_at_the_measured_temperature()
    {
        PcSaftModel ester = PcSaftModel.Create("ETHYL PROPANOATE");

        Assert.AreEqual(372.2, ester.StateAt(P, 101325, Q, 0).Temperature, 1);
    }

    /// <summary>The original only finds the numbers with a zero too many, which are no CAS numbers.</summary>
    [TestMethod]
    [DataRow("554-12-1", "554-12-01", "METHYL PROPANOATE")]
    [DataRow("98-01-1", "98-01-01", "FURFURAL")]
    public void Defect_09_P11_a_substance_is_found_by_its_right_CAS_number(string right, string inFile, string name)
    {
        Assert.AreSame(PcSaftComponent.Find(name), PcSaftComponent.Find(right));
        Assert.AreSame(PcSaftComponent.Find(name), PcSaftComponent.Find(inFile));
    }

    /// <summary>
    /// Dimethyl ether and acetone with the interaction of methane and butane, as the DLL was made to use it.
    /// </summary>
    private static PcSaftModel TwoDipoles() => PcSaftModel.Create(
        [PcSaftComponent.Find("DIMETHYL ETHER"), PcSaftComponent.Find("ACETONE")],
        new Composition(0.4, 0.6),
        new Dictionary<(int, int), PcSaftInteraction> { [(0, 1)] = new(0.022) });

    private static PcSaftModel Mixture(string names, params double[] fractions) =>
        PcSaftModel.Create(names.Split('&'), new Composition(fractions));

    /// <summary>09-P7. The original calls both supercritical or liquid.</summary>
    [TestMethod]
    public void A_gas_below_the_critical_temperature_is_a_gas()
    {
        FluidState butene = PcSaftModel.Create("1-BUTENE").StateAt(
            Property.Temperature, 423.3099, Property.MolarDensity, 59.86071);
        FluidState mixture = PcSaftModel.Create(["PROPANE", "N-BUTANE"], new Composition(0.4834, 0.5166)).StateAt(
            Property.Temperature, 383.8645, Property.MolarDensity, 25.94);

        Assert.AreEqual(Phase.Gas, butene.Phase);
        Assert.AreEqual(Phase.Gas, mixture.Phase);
    }
}
