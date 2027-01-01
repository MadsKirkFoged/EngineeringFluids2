using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// Checks states that are found from two properties such as density and enthalpy: a state that is known already must be found
/// again.
/// </summary>
[TestClass]
public sealed class OtherInputsTests
{
    private static readonly Property[] s_energies =
        [Property.MolarEnthalpy, Property.MolarEntropy, Property.MolarInternalEnergy];

    [TestMethod]
    [DataRow(Property.MolarEnthalpy, 12000.0, Property.MolarEntropy, 90.0, 166.7277603414961)]
    [DataRow(Property.Pressure, 0.5e6, Property.MolarEntropy, 60.0, 194.21316554729657)]
    public void The_temperature_is_that_of_the_original(
        Property first, double firstValue, Property second, double secondValue, double temperature)
    {
        // Recorded from the CoolProp 8.1.0 DLL for methane and ethane in equal amounts.
        MixtureState state = SampleMixtures.MethaneEthane.StateAt(first, firstValue, second, secondValue);

        EquilibriumAssert.AreClose(temperature, state.Temperature, 1e-7);
        EquilibriumAssert.AreClose(firstValue, state[first], 1e-8);
        EquilibriumAssert.AreClose(secondValue, state[second], 1e-8);
    }

    [TestMethod]
    public void The_pressure_for_temperature_and_density_is_that_of_the_original()
    {
        // Recorded from the CoolProp 8.1.0 DLL.
        MixtureState state = SampleMixtures.MethaneEthane.StateAt(Property.Temperature, 200, Property.MolarDensity, 1000);

        EquilibriumAssert.AreClose(906489.5963700763, state.Pressure, 1e-7);
        EquilibriumAssert.IsEquilibrium(state);
    }

    [TestMethod]
    [DataRow("Methane 0.5 Ethane 0.5", 200.0, 0.5e6)]
    [DataRow("Methane 0.5 Ethane 0.5", 262.0, 6.6e6)]
    [DataRow("Methane 0.5 Ethane 0.5", 320.0, 3e6)]
    [DataRow("Methane 0.5 Ethane 0.5", 160.0, 8e6)]
    [DataRow("Methane 0.9 n-Decane 0.1", 300.0, 5e6)]
    [DataRow("Hydrogen 0.4 Methane 0.6", 140.0, 5e6)]
    [DataRow("R32 0.3 R125 0.2 R134a 0.5", 280.0, 0.75e6)]
    [DataRow("Ethanol 0.5 Water 0.5", 360.0, 1.2e5)]
    [DataRow("Ammonia 0.5 Water 0.5", 380.0, 1e6)]
    [DataRow("Ammonia 0.2 Water 0.8", 300.0, 1e6)]
    [DataRow("Ammonia 0.7 Water 0.3", 550.0, 4e7)]
    [DataRow("Ammonia 0.3 Water 0.6 Argon 0.1", 400.0, 2e6)]
    public void Every_pair_of_properties_leads_back_to_the_same_state(string mixture, double temperature, double pressure)
    {
        MixtureModel model = SampleMixtures.Parse(mixture);
        MixtureState known = model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
        List<(Property, Property)> pairs = [(Property.Temperature, Property.MolarDensity)];
        pairs.Add((Property.Temperature, Property.MolarEntropy));
        pairs.Add((Property.MolarEnthalpy, Property.MolarEntropy));
        pairs.AddRange(s_energies.Select(energy => (Property.Pressure, energy)));
        pairs.AddRange(s_energies.Select(energy => (Property.MolarDensity, energy)));

        foreach ((Property first, Property second) in pairs)
        {
            MixtureState state = model.StateAt(first, known[first], second, known[second]);

            string pair = $"{first} and {second}";
            Assert.AreEqual(temperature, state.Temperature, 1e-6 * temperature, pair);
            Assert.AreEqual(known.Pressure, state.Pressure, 1e-5 * known.Pressure, pair);
            Assert.AreEqual(known.VapourQuality ?? -1, state.VapourQuality ?? -1, 1e-5, pair);
            if (state.VapourQuality is not null)
            {
                EquilibriumAssert.IsEquilibrium(state, 1e-8);
            }
        }
    }

    /// <summary>
    /// The mixtures have the same enthalpy again at 8.84, 19.8, 156, 62.5 and 8.66 MPa. The pressures are recorded from the
    /// CoolProp 8.1.0 DLL, which finds the lowest one here, but the highest one for other mixtures. Methyl linolenate
    /// practically never evaporates, so its mixture has a dew point at a high pressure only.
    /// </summary>
    [TestMethod]
    [DataRow("PR::Toluene[0.586011]&CarbonMonoxide[0.413989]", 299.2209791823119, -2684.7359383987095, 479248.27028092183)]
    [DataRow(
        "SRK::R245ca[0.057412]&R161[0.437673]&OrthoHydrogen[0.314196]&MD2M[0.190719]",
        229.1349168653571, -16456.998722366407, 212635.74217505084)]
    [DataRow(
        "Methane[0.781840]&n-Hexane[0.021645]&n-Nonane[0.002480]&n-Octane[0.061500]&n-Pentane[0.042335]"
        + "&n-Propane[0.023170]&Nitrogen[0.004006]&Oxygen[0.063024]",
        173.94742610056161, 3330.175575266243, 162561.0437396721)]
    [DataRow(
        "SRK::MethylLinolenate[0.175512]&Argon[0.037521]&R14[0.462479]&Nitrogen[0.324488]",
        208.3383440089037, -33312.41090462549, 27618.77841496266)]
    [DataRow(
        "SRK::OrthoDeuterium[0.402171]&R123[0.300724]&n-Butane[0.199276]&EthylBenzene[0.097829]",
        221.26124398821483, 7835.02819155783, 78102.04489165993)]
    public void Of_two_boiling_states_with_the_same_enthalpy_the_one_with_the_lower_pressure_is_returned(
        string mixture, double temperature, double enthalpy, double expected)
    {
        FluidState state = Fluid.Load(mixture)
            .StateAt(Property.Temperature, temperature, Property.MolarEnthalpy, enthalpy);

        EquilibriumAssert.AreClose(expected, state.Pressure, 1e-6);
        EquilibriumAssert.IsEquilibrium((MixtureState)state, 1e-8);
    }

    [TestMethod]
    [DataRow(Property.MolarEnthalpy)]
    [DataRow(Property.MolarInternalEnergy)]
    public void A_boiling_mixture_is_preferred_to_a_liquid_under_high_pressure_with_the_same_energy(Property energy)
    {
        // The enthalpy of the liquid is the same at 184.6 MPa.
        MixtureModel model = SampleMixtures.Parse("Methane 0.6 Ethane 0.4");
        MixtureState known = model.StateAt(Property.Temperature, 172.733, Property.Pressure, 3e5);

        MixtureState state = model.StateAt(Property.Temperature, 172.733, energy, known[energy]);

        EquilibriumAssert.AreClose(3e5, state.Pressure, 1e-6);
        EquilibriumAssert.IsEquilibrium(state, 1e-8);
    }

    [TestMethod]
    [DataRow("n-Decane[0.633350]&Water[0.366650]", 416.4612563990773, -4.228767039668872, 2261805.2046981314)]
    [DataRow("n-Octane[0.661309]&Water[0.338691]", 411.6261081970173, 14.919107732055831, 12677038.846257353)]
    public void Two_liquids_are_preferred_to_their_solution_under_high_pressure_with_the_same_entropy(
        string mixture, double temperature, double entropy, double expected)
    {
        // The solution of decane and water has the same entropy at 119.8 MPa, that of octane and water at 189.8 MPa.
        FluidState state = Fluid.Load(mixture)
            .StateAt(Property.Temperature, temperature, Property.MolarEntropy, entropy);

        EquilibriumAssert.AreClose(expected, state.Pressure, 1e-6);
        EquilibriumAssert.IsEquilibrium((MixtureState)state, 1e-8);
    }

    [TestMethod]
    [DataRow("Methane 0.666921 Water 0.333079", 361.474650094446, 332978.6407743192)]
    [DataRow("Methane 0.79627114 Water 0.20372886", 242.53678848538564, 271103.59430188005)]
    public void States_with_liquid_water_are_found_although_the_equation_has_none_in_the_cold(
        string mixture, double temperature, double pressure)
    {
        // Below about 235 K, a uniform gas with the same entropy seems to be stable.
        MixtureModel model = SampleMixtures.Parse(mixture);
        MixtureState known = model.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
        foreach (Property other in new[] { Property.Pressure, Property.MolarDensity, Property.MolarEnthalpy })
        {
            MixtureState state = model.StateAt(other, known[other], Property.MolarEntropy, known[Property.MolarEntropy]);

            EquilibriumAssert.IsEquilibrium(state, 1e-8);
            EquilibriumAssert.AreClose(temperature, state.Temperature, 1e-7);
        }
    }

    [TestMethod]
    [DataRow(Property.MolarEnthalpy)]
    [DataRow(Property.MolarInternalEnergy)]
    public void Of_several_states_with_the_same_temperature_and_energy_a_stable_one_is_returned(Property energy)
    {
        // The enthalpy of a liquid falls and then rises with pressure, so there can be several correct answers.
        MixtureState known = SampleMixtures.MethaneEthane.StateAt(Property.Temperature, 200, Property.Pressure, 0.5e6);

        MixtureState state = SampleMixtures.MethaneEthane.StateAt(Property.Temperature, 200, energy, known[energy]);

        EquilibriumAssert.AreClose(known[energy], state[energy], 1e-8);
        EquilibriumAssert.IsStable(state);
    }

    [TestMethod]
    public void Mass_based_inputs_in_any_order_give_the_same_state()
    {
        MixtureState expected = SampleMixtures.LightGas.StateAt(Property.Pressure, 2e6, Property.MolarQuality, 0.3);

        MixtureState state = SampleMixtures.LightGas.StateAt(
            Property.MassEnthalpy, expected[Property.MassEnthalpy], Property.Pressure, 2e6);

        EquilibriumAssert.AreClose(expected.Temperature, state.Temperature, 1e-8);
        Assert.AreEqual(0.3, state.VapourQuality!.Value, 1e-7);
    }

    [TestMethod]
    public void An_imposed_phase_is_used_without_a_test_of_its_stability()
    {
        // At 200 K and 0.5 MPa this mixture boils. As a gas it is not stable, but it exists.
        MixtureState gas = SampleMixtures.MethaneEthane.StateAt(
            Property.Temperature, 200, Property.Pressure, 0.5e6, Phase.Gas);

        MixtureState again = SampleMixtures.MethaneEthane.StateAt(
            Property.Pressure, 0.5e6, Property.MolarEnthalpy, gas[Property.MolarEnthalpy], Phase.Gas);

        Assert.AreEqual(Phase.Gas, again.Phase);
        EquilibriumAssert.AreClose(200, again.Temperature, 1e-8);
        Assert.IsTrue(gas.TangentPlaneDistance(new Composition(0.05, 0.95)) < 0);
    }

    [TestMethod]
    [DataRow(Phase.Gas)]
    [DataRow(Phase.Liquid)]
    [DataRow(Phase.Supercritical)]
    [DataRow(Phase.TwoPhase)]
    public void With_a_vapour_quality_an_imposed_phase_changes_nothing(Phase phase)
    {
        MixtureState expected = SampleMixtures.MethaneEthane.StateAt(
            Property.Temperature, 200, Property.MolarQuality, 0.4);

        MixtureState state = SampleMixtures.MethaneEthane.StateAt(
            Property.Temperature, 200, Property.MolarQuality, 0.4, phase);

        Assert.AreEqual(expected.Pressure, state.Pressure);
        Assert.AreEqual(Phase.TwoPhase, state.Phase);
    }

    [TestMethod]
    [DataRow(Property.Temperature, Property.Pressure)]
    [DataRow(Property.Temperature, Property.MolarDensity)]
    [DataRow(Property.Pressure, Property.MolarEnthalpy)]
    [DataRow(Property.MolarDensity, Property.MolarEntropy)]
    public void Two_phases_can_be_imposed_where_the_mixture_boils_and_only_there(Property first, Property second)
    {
        MixtureModel mixture = SampleMixtures.MethaneEthane;
        MixtureState boiling = mixture.StateAt(Property.Temperature, 200, Property.Pressure, 0.5e6);
        MixtureState gas = mixture.StateAt(Property.Temperature, 300, Property.Pressure, 0.5e6);

        MixtureState state = mixture.StateAt(first, boiling[first], second, boiling[second], Phase.TwoPhase);

        EquilibriumAssert.AreClose(boiling.VapourQuality!.Value, state.VapourQuality!.Value, 1e-6);
        Assert.ThrowsException<OutOfRangeException>(
            () => mixture.StateAt(first, gas[first], second, gas[second], Phase.TwoPhase));
    }

    /// <summary>
    /// Between a uniform liquid and three phases, two liquids are stable in a range of 0.02 K only. The original returns a
    /// uniform liquid at 193.079 K, which is not stable.
    /// </summary>
    [TestMethod]
    public void Two_liquids_are_found_in_a_narrow_range_of_temperature()
    {
        MixtureState state = (MixtureState)Fluid.Load("R431A.mix").StateAt(
            Property.MolarDensity, 14496.203537080537, Property.MolarInternalEnergy, 2586.277274945816);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        EquilibriumAssert.AreClose(2586.277274945816, state[Property.MolarInternalEnergy], 1e-7);
        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.IsStable(state);
    }

    /// <summary>
    /// The pressure of almost pure water as a cold gas has its maximum at such a small density that a search once went past
    /// it, and this mixture was refused. The density is recorded from the CoolProp 8.1.0 DLL.
    /// </summary>
    [TestMethod]
    public void A_cold_gas_with_liquid_water_is_found()
    {
        FluidState state = Fluid.Load("Methane[0.620009]&Water[0.379991]")
            .StateAt(Property.Temperature, 267.4525911954234, Property.Pressure, 11690.404209809885);

        EquilibriumAssert.AreClose(8.190971573885083, state[Property.MolarDensity], 1e-8);
        EquilibriumAssert.IsEquilibrium((MixtureState)state, 1e-8);
    }

    /// <summary>Above every critical temperature there is one density for a pressure, and gas and liquid are only names.</summary>
    [TestMethod]
    [DataRow(Phase.Gas, Property.MolarEnthalpy)]
    [DataRow(Phase.Liquid, Property.MolarEnthalpy)]
    [DataRow(Phase.Gas, Property.MolarEntropy)]
    [DataRow(Phase.Liquid, Property.MolarEntropy)]
    public void A_hot_dense_fluid_is_found_as_a_gas_and_as_a_liquid(Phase phase, Property energy)
    {
        MixtureModel mixture = SampleMixtures.MethaneEthane;
        MixtureState known = mixture.StateAt(Property.Temperature, 320, Property.Pressure, 18e6, phase);

        MixtureState state = mixture.StateAt(Property.Temperature, 320, energy, known[energy], phase);

        EquilibriumAssert.AreClose(18e6, state.Pressure, 1e-7);
    }
}
