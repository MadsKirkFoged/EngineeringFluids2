using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// States that a search can easily miss: no density for the pressure, phases without one of the components, more than two
/// phases, and equations without the liquid of a component.
/// </summary>
[TestClass]
public sealed class DifficultStatesTests
{
    /// <summary>
    /// At 307.732 K, the pressure of a uniform mixture of methane and butane jumps from 3.597 MPa for the gas to a higher one
    /// for the liquid. At the given pressure the mixture has no density at all, but its two phases have one. The densities are
    /// recorded from the CoolProp 8.1.0 DLL.
    /// </summary>
    [TestMethod]
    [DataRow("HEOS::Methane[0.5]&n-Butane[0.5]", 307.732, 3597302.757, 2837.648)]
    [DataRow(
        "HEOS::Ethane[0.095665]&CarbonDioxide[0.275583]&Methane[0.242883]&n-Butane[0.385869]", 306.7287, 3650000, 2896.2565)]
    public void Two_phases_are_found_where_the_uniform_mixture_has_no_density(
        string fluid, double temperature, double pressure, double density)
    {
        MixtureState state = StateAt(fluid, temperature, pressure);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.AreClose(density, state.MolarDensity, 1e-7);
    }

    /// <summary>Every boiling state, however it was found, is also the one for its temperature and pressure.</summary>
    [TestMethod]
    [DataRow("HEOS::Methane[0.5]&n-Butane[0.5]", 307.732)]
    [DataRow("HEOS::Methane[0.5]&Ethane[0.5]", 245)]
    [DataRow("SRK::Methane[0.5]&n-Butane[0.5]", 310)]
    [DataRow("GERG2008::Oxygen[0.272018]&Ethane[0.727982]", 200)]
    public void Temperature_and_pressure_lead_back_to_every_state_with_a_vapour_quality(string fluid, double temperature)
    {
        MixtureModel mixture = Load(fluid);
        for (double quality = 0.05; quality < 1; quality += 0.1)
        {
            MixtureState boiling = mixture.StateAt(Property.Temperature, temperature, Property.MolarQuality, quality);

            MixtureState state = mixture.StateAt(Property.Temperature, temperature, Property.Pressure, boiling.Pressure);

            Assert.AreEqual(quality, state.VapourQuality!.Value, 1e-6, $"at {boiling.Pressure} Pa");
        }
    }

    /// <summary>
    /// The states are known from their temperature and pressure. In the first one, a gap in the isotherm once hid it from the
    /// search. The others consist of two liquids. With their entropy, a mixture exists only within a range of about 20 K,
    /// between a pressure of zero and the highest one, and the search once stepped over it.
    /// </summary>
    [TestMethod]
    [DataRow("GERG2008::Oxygen[0.272018]&Ethane[0.727982]", 148.245, 3273540)]
    [DataRow("GERG2008::IsoButane[0.487879]&Isopentane[0.142161]&n-Octane[0.36996]", 101.34335, 859000)]
    [DataRow("PR::n-Nonane[0.36866]&HydrogenSulfide[0.63134]", 120.83592, 13272.62)]
    public void Enthalpy_and_entropy_lead_back_to_a_state_that_is_hard_to_find(
        string fluid, double temperature, double pressure)
    {
        MixtureModel mixture = Load(fluid);
        MixtureState known = mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        MixtureState state = mixture.StateAt(
            Property.MolarEnthalpy, known[Property.MolarEnthalpy], Property.MolarEntropy, known[Property.MolarEntropy]);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.AreClose(temperature, state.Temperature, 1e-7);
        EquilibriumAssert.AreClose(pressure, state.Pressure, 1e-4);
    }

    /// <summary>
    /// Liquid isopentane separates from helium and hydrogen. So far below its freezing point it dissolves only 5e-65 of helium.
    /// A search that stops at smaller fractions than 1e-60 once refused this mixture.
    /// </summary>
    [TestMethod]
    public void A_phase_can_almost_lack_a_component()
    {
        MixtureState state = StateAt(
            "GERG2004::Isopentane[0.058025]&Helium[0.532064]&Hydrogen[0.409911]", 61, 8421202);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.AreClose(14611.17433187132, state.MolarDensity, 1e-7); // From the CoolProp 8.1.0 DLL.
        Assert.AreEqual(4.8e-65, state.Liquid!.Model.Composition[1], 0.1e-65);
    }

    /// <summary>
    /// These mixtures separate a liquid of nearly pure decane. It was once overlooked, because it is more than 4 times as dense
    /// as at the critical point, and the mixture without it was returned.
    /// </summary>
    [TestMethod]
    [DataRow("GERG2008::Ethane[0.687967]&IsoButane[0.246215]&n-Decane[0.065818]", 64.2621, 78083.55)]
    [DataRow("GERG2008::Helium[0.849951]&n-Decane[0.043869]&n-Hexane[0.061915]&n-Nonane[0.044265]", 66.94991, 295066.79)]
    public void A_very_dense_liquid_is_not_overlooked(string fluid, double temperature, double pressure)
    {
        var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => StateAt(fluid, temperature, pressure));

        StringAssert.Contains(refusal.Message, "more than two phases");
    }

    /// <summary>
    /// The equation has no liquid of almost pure water here, but one with much carbon dioxide. Its tangent plane distance shows
    /// that neither this liquid nor two phases without water are stable. They were returned once, because the gas of water
    /// becomes unstable at such a low density that the end of the gas was missed.
    /// </summary>
    [TestMethod]
    [DataRow(135, 4600)]
    [DataRow(135.986087, 4585.899769461785)]
    [DataRow(137, 4600)]
    public void A_liquid_with_much_water_is_not_overlooked_in_the_cold(double temperature, double pressure)
    {
        MixtureModel mixture = Load("GERG2008::CarbonDioxide[0.955453]&Water[0.019381]&n-Decane[0.025166]");
        MixtureState uniform = mixture.StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure, Phase.Liquid);

        double distance = uniform.TangentPlaneDistance(new Composition(0.2866, 0.7058, 0.0076));

        Assert.IsTrue(distance < -5);
        Assert.ThrowsException<SolutionNotFoundException>(
            () => mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure));
    }

    /// <summary>
    /// On the way to the phases of these cold mixtures, the search meets phases with less than 1e-300 of a component. That once
    /// ended the whole search with a message about its internal numbers.
    /// </summary>
    [TestMethod]
    [DataRow(
        "GERG2008::Methane[0.9836879]&IsoButane[0.0012953]&Water[0.0011244]&Argon[0.0138924]",
        Property.MolarQuality, 146.062, 0.5, "third phase")]
    [DataRow(
        "GERG2008::n-Decane[0.166436]&n-Pentane[0.363728]&n-Octane[0.453263]&Water[0.016573]",
        Property.Pressure, 128.7742, 661026, "no liquid of these pure components at this temperature: water")]
    public void A_cold_mixture_with_water_is_refused_with_a_reason(
        string fluid, Property known, double temperature, double value, string reason)
    {
        var refusal = Assert.ThrowsException<SolutionNotFoundException>(
            () => Load(fluid).StateAt(Property.Temperature, temperature, known, value));

        StringAssert.Contains(refusal.Message, reason);
    }

    /// <summary>
    /// The states are known from their temperature and pressure. The first one was lost with the error of the test above. In
    /// the second one, cold water expands when it is cooled. So its entropy rises with pressure, and the mixture has this
    /// entropy again at 1.8 GPa.
    /// </summary>
    [TestMethod]
    [DataRow("GERG2008::n-Nonane[0.23102]&n-Decane[0.294382]&Water[0.474598]", 203.83360380485357, 26941356.926767904)]
    [DataRow("GERG2008::n-Pentane[0.157265]&Water[0.842735]", 234.02240062785447, 611906.4885747171)]
    public void Temperature_and_entropy_lead_back_to_a_state_with_two_cold_liquids(
        string fluid, double temperature, double pressure)
    {
        MixtureModel mixture = Load(fluid);
        MixtureState known = mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        MixtureState state = mixture.StateAt(
            Property.Temperature, temperature, Property.MolarEntropy, known[Property.MolarEntropy]);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.AreClose(pressure, state.Pressure, 1e-6);
    }

    /// <summary>
    /// Far below the freezing point of carbon dioxide, this mixture loses entropy when it is heated from 27 to 40 K, because the
    /// equation has an impossible liquid there. Such a state was once returned, for example 27.96 K for the first entropy.
    /// The temperatures are those of the CoolProp 8.1.0 DLL. The first one is also the one from which its entropy was calculated.
    /// </summary>
    [TestMethod]
    [DataRow(64.25028677725926, 61)]
    [DataRow(66, 66.08696268355826)]
    public void A_state_that_would_cool_down_when_it_is_heated_is_not_returned(double entropy, double temperature)
    {
        MixtureState state = Load("HEOS::CarbonDioxide[0.074691]&Hydrogen[0.925309]")
            .StateAt(Property.Pressure, 41765.453223663426, Property.MolarEntropy, entropy);

        EquilibriumAssert.AreClose(temperature, state.Temperature, 1e-8);
    }

    private const string NineComponentsWithWater =
        "HEOS::Methane[0.7]&Nitrogen[0.05]&Oxygen[0.05]&Water[0.05]&Argon[0.03]&CarbonDioxide[0.05]"
        + "&CarbonMonoxide[0.02]&Ethane[0.03]&Helium[0.02]";

    /// <summary>The start values once missed the middle one of these temperatures, although its neighbours were found.</summary>
    [TestMethod]
    [DataRow(199)]
    [DataRow(200)]
    [DataRow(201)]
    public void A_state_is_found_at_neighbouring_temperatures(double temperature)
    {
        MixtureState state = StateAt(NineComponentsWithWater, temperature, 31715.88);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        EquilibriumAssert.IsEquilibrium(state, 1e-8);
    }

    /// <summary>
    /// The liquid from which the search starts is about to become unstable, so its pressure hardly changes with density. Rounding
    /// errors of the pressure once decided whether this liquid was found again: three of ten such temperatures were refused.
    /// </summary>
    [TestMethod]
    public void The_last_digits_of_the_temperature_do_not_decide_whether_a_state_is_found()
    {
        for (int i = -10; i <= 10; i++)
        {
            MixtureState state = StateAt(NineComponentsWithWater, 201 * (1 + i * 1e-15), 31715.88);

            Assert.AreEqual(Phase.TwoPhase, state.Phase);
        }
    }

    /// <summary>With another reason for every temperature, nobody could tell what is wrong.</summary>
    [TestMethod]
    [DataRow(125)]
    [DataRow(130)]
    [DataRow(220)]
    [DataRow(230)]
    public void The_reason_for_a_refusal_is_the_same_at_every_temperature_without_liquid_water(double temperature)
    {
        var refusal = Assert.ThrowsException<SolutionNotFoundException>(
            () => StateAt(NineComponentsWithWater, temperature, 31715.88));

        Assert.AreEqual(
            InvariantText.Of($"No stable state with one or two phases was found at {temperature} K and 31715.88 Pa. The ")
            + "equations have no liquid of these pure components at this temperature: Water. So it is not known which phases "
            + "the mixture forms.",
            refusal.Message);
    }

    [TestMethod]
    public void A_mixture_that_is_colder_than_the_search_goes_is_refused_with_the_lowest_temperature()
    {
        MixtureModel mixture = Load("HEOS::n-Octane[0.94427]&n-Butane[0.006956]&n-Decane[0.048774]");
        MixtureState known = mixture.StateAt(Property.Temperature, 150.646, Property.Pressure, 324083.84);

        var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => mixture.StateAt(
            Property.Pressure, known.Pressure, Property.MolarEnthalpy, known[Property.MolarEnthalpy]));

        StringAssert.Contains(refusal.Message, "colder than 151.99 K");
    }

    [TestMethod]
    public void A_mixture_is_refused_with_the_name_of_the_component_whose_liquid_does_not_exist()
    {
        // The original returns two phases, but a liquid with 63 % of water would have a lower Gibbs energy.
        var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => StateAt(
            "HEOS::Methane[0.9346636]&n-Decane[0.0089124]&Argon[0.0123967]&n-Pentane[0.0154424]&Water[0.0285849]",
            135.3386,
            1239517));

        StringAssert.Contains(refusal.Message, "Water");
    }

    /// <summary>
    /// Two liquids can form from these mixtures, and one of them is nearly pure carbon dioxide. But a gas is more stable. The
    /// search for it once started with the composition of the carbon dioxide only, from which there is no gas in the cold.
    /// </summary>
    [TestMethod]
    public void A_gas_beside_two_liquids_is_not_overlooked()
    {
        MixtureState state = StateAt("GERG2008::Methane[0.691713]&CarbonDioxide[0.308287]", 158.9, 1361400);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.IsStable(state.Liquid!);
        Assert.IsTrue(state.Vapour!.MolarDensity < 1500);
        Assert.ThrowsException<SolutionNotFoundException>(() => StateAt(
            "GERG2004::Methane[0.857427]&Nitrogen[0.039961]&CarbonDioxide[0.018943]&Ethane[0.083669]",
            100.52065453274173,
            74005.47557648936));
    }

    /// <summary>The search beside a gap in the isotherm must not lead to another gap, and so on without end.</summary>
    [TestMethod]
    [DataRow("HEOS")]
    [DataRow("GERG2008")]
    public void An_impossible_temperature_is_refused(string equation) =>
        Assert.ThrowsException<SolutionNotFoundException>(
            () => StateAt($"{equation}::Methane[0.5]&Ethane[0.5]", 0.25, 101325));

    /// <summary>
    /// Argon and ethane form two liquids at a pressure at which gas and liquid would not be stable. The pressures have no
    /// other source, so the laws of equilibrium are the test.
    /// </summary>
    [TestMethod]
    public void A_vapour_quality_can_belong_to_two_liquids()
    {
        const double Temperature = 124.688;
        const double Pressure = 1998790;
        MixtureModel mixture = Load("GERG2008::Ethane[0.277829]&Argon[0.722171]");
        MixtureState known = mixture.StateAt(Property.Temperature, Temperature, Property.Pressure, Pressure);

        MixtureState atTemperature = mixture.StateAt(
            Property.Temperature, Temperature, Property.MolarQuality, known.VapourQuality!.Value);
        MixtureState atPressure = mixture.StateAt(
            Property.Pressure, Pressure, Property.MolarQuality, known.VapourQuality!.Value);

        EquilibriumAssert.IsEquilibrium(atTemperature, 1e-8);
        EquilibriumAssert.IsStable(atTemperature.Liquid!);
        EquilibriumAssert.AreClose(Pressure, atTemperature.Pressure, 1e-5);
        EquilibriumAssert.IsEquilibrium(atPressure, 1e-8);
        EquilibriumAssert.AreClose(Temperature, atPressure.Temperature, 1e-6);
    }

    /// <summary>
    /// In the first mixture, three phases are stable from 78 to 101 kPa, and two liquids above 115 kPa. In the second one, there
    /// would be liquid and vapour with this quality at 9.4 MPa, but water separates from them. Above that range, a compressed
    /// gas is in equilibrium with a liquid.
    /// </summary>
    [TestMethod]
    [DataRow("SRK::Water[0.866684]&Toluene[0.071324]&Methanol[0.061992]", 347.7318964189533, 124948.71029929223)]
    [DataRow(
        "GERG2008::CarbonMonoxide[0.062929]&Nitrogen[0.209169]&Helium[0.132832]&IsoButane[0.402208]&Water[0.192862]",
        200.35872899012583,
        29302400.397754982)]
    public void Two_phases_are_found_beyond_a_range_with_three(string fluid, double temperature, double pressure)
    {
        MixtureModel mixture = Load(fluid);
        MixtureState known = mixture.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        MixtureState state = mixture.StateAt(
            Property.Temperature, temperature, Property.MolarQuality, known.VapourQuality!.Value);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.AreClose(pressure, state.Pressure, 1e-6);
    }

    /// <summary>
    /// At 171 K the first liquid that forms is rich in carbon dioxide, at 172.5 K it is rich in ethane and methane. In between,
    /// the dew point of the wrong one was found first, where the other one is more stable.
    /// </summary>
    [TestMethod]
    public void The_dew_point_belongs_to_the_liquid_that_forms_first()
    {
        MixtureState state = Load("GERG2004::Methane[0.895679]&Nitrogen[0.056729]&CarbonDioxide[0.034774]&Ethane[0.012818]")
            .StateAt(Property.Temperature, 171.73406318961761, Property.MolarQuality, 1);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.AreClose(1562423.125328617, state.Pressure, 1e-7); // From the CoolProp 8.1.0 DLL.
        Assert.AreEqual(0.891, state.Liquid!.Model.Composition[2], 0.001);
    }

    /// <summary>
    /// With the equation of the original, a thin gas has an infinitely low Gibbs energy there. So nothing can be tested.
    /// </summary>
    [TestMethod]
    public void A_mixture_that_boils_only_where_nothing_can_be_tested_is_refused_with_the_temperature()
    {
        var refusal = Assert.ThrowsException<SolutionNotFoundException>(() => Load("HEOS::n-Propane[0.778376]&Helium[0.221624]")
            .StateAt(Property.Pressure, 315213.21017526917, Property.MolarQuality, 0));

        StringAssert.Contains(refusal.Message, "the temperature below 16.76 K");
    }

    /// <summary>The lowest temperature of the equations is 206 K for this mixture. But it still boils at 94 K.</summary>
    [TestMethod]
    public void A_bubble_point_far_below_the_range_of_the_equations_is_found()
    {
        const double Temperature = 94.27905;
        MixtureModel mixture = Load("HEOS::n-Octane-SRK[0.917782]&Methane[0.082218]");
        MixtureState known = mixture.StateAt(Property.Temperature, Temperature, Property.MolarQuality, 0);

        MixtureState state = mixture.StateAt(Property.Pressure, known.Pressure, Property.MolarQuality, 0);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        EquilibriumAssert.IsStable(state.Liquid!);
        EquilibriumAssert.AreClose(Temperature, state.Temperature, 1e-8);
    }

    [TestMethod]
    [DataRow("PR::CarbonDioxide[0.5]&Methane[0.5]")]
    [DataRow("SRK::CarbonDioxide[0.5]&Methane[0.5]")]
    public void A_density_beyond_close_packing_is_refused_with_the_highest_one(string fluid)
    {
        var refusal = Assert.ThrowsException<OutOfRangeException>(
            () => Load(fluid).StateAt(Property.Temperature, 300, Property.MolarDensity, 40000));

        StringAssert.Contains(refusal.Message, "too high");
    }

    private static MixtureModel Load(string fluid) => (MixtureModel)Fluid.Load(fluid);

    private static MixtureState StateAt(string fluid, double temperature, double pressure) =>
        Load(fluid).StateAt(Property.Temperature, temperature, Property.Pressure, pressure);


    /// <summary>
    /// Cold ammonia with 5 % water separates into a gas and a liquid that lies at the very end of its branch. The stability test once
    /// went beyond this end, found nothing, and took the unstable gas for the answer.
    /// </summary>
    [TestMethod]
    [DataRow(Property.Temperature, 210.605, 210.605, 0.9352454)]
    [DataRow(Property.MolarEntropy, 160.20965173085747, 230.77706662, 0.98899)]
    [DataRow(Property.MolarEnthalpy, 26910, 230.895946, null)]
    [DataRow(Property.MolarDensity, 0.15943, 225.672152, null)]
    public void Cold_ammonia_does_not_stay_a_gas_when_its_water_condenses(
        Property property, double value, double temperature, double? quality)
    {
        MixtureState state = Load("Ammonia[0.95]&Water[0.05]").StateAt(
            Property.Pressure, 288.8451814647039, property, value);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        Assert.AreEqual(temperature, state.Temperature, 1e-5);
        if (quality is { } expected)
        {
            Assert.AreEqual(expected, state.VapourQuality!.Value, 1e-5);
        }
    }

    /// <summary>The equation has no liquid of cold water. A gas with much of it is refused, because it is not stable.</summary>
    [TestMethod]
    public void Cold_nitrogen_with_much_water_is_refused() => Assert.ThrowsException<SolutionNotFoundException>(
        () => StateAt("Nitrogen[0.9]&Water[0.1]", 229.66854906159853, 7601.838579512314));

    /// <summary>The first better phase does not lead to the two phases here. Only the thorough split finds them.</summary>
    [TestMethod]
    public void A_mixture_is_split_from_another_phase_if_the_first_one_leads_nowhere()
    {
        MixtureState state = StateAt(
            "Water[0.5049484860994159]&Helium[0.2679684335263522]&n-Propane[0.22708308037423183]",
            447.2138228207891,
            16410700.980958343);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        Assert.AreEqual(0.52874843395, state.VapourQuality!.Value, 1e-9);
    }

    /// <summary>
    /// With so little of the second phase, the Gibbs energy falls by less than its rounding error. Such a state was once found or
    /// refused by chance.
    /// </summary>
    [TestMethod]
    [DataRow(25445.58022470163, 197.91203813736007, 1.2885e-6)]
    [DataRow(1223338.7450240317, 287.1493178900702, 1.2446e-6)]
    public void A_trace_of_a_second_phase_is_found(double pressure, double temperature, double quality)
    {
        MixtureState state = StateAt("R32[0.7007131738429243]&R125[0.2992868261570757]", temperature, pressure);

        EquilibriumAssert.IsEquilibrium(state, 1e-8);
        Assert.AreEqual(quality, state.VapourQuality!.Value, 1e-9);
    }
}
