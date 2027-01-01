using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>
/// Proven errors of CoolProp 8.1.0 with its backend IF97. docs/DIFFERENCES.md lists them under the same references.
/// Results of the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedWaterDefectTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property H = Property.MassEnthalpy;
    private const Property S = Property.MassEntropy;
    private const Property D = Property.MassDensity;
    private const Property Q = Property.MassQuality;

    private static readonly Water97Model s_water = new();

    [TestMethod]
    [DataRow(571.472849231061, 8386245.52, DisplayName = "vapour; the original returns -51.3 kg/m³")]
    [DataRow(407.84907510981384, 310508.81, DisplayName = "liquid; the original returns -1.70 kg/m³")]
    public void Defect_07_B7a_a_single_phase_next_to_saturation_is_found_from_enthalpy_and_entropy(
        double temperature, double pressure)
    {
        Water97State state = s_water.StateAt(T, temperature, P, pressure);

        Water97State again = s_water.StateAt(H, state[H], S, state[S]);

        Assert.AreEqual(state.Phase, again.Phase);
        Assert.IsNull(again.VapourQuality);
        Assert.AreEqual(temperature, again.Temperature, 0.032);
        AssertAreClose(state[D], again[D], 1e-3);
        AssertAreClose(state[Property.MassInternalEnergy], again[Property.MassInternalEnergy], 1e-3);
    }

    [TestMethod]
    public void Defect_07_B7b_a_mixture_at_the_triple_point_has_vapour()
    {
        // For this state the original returns 999.79 kg/m³ and a quality of 0. When the enthalpy is larger by 1 J/kg, it
        // returns 0.00741 kg/m³ and a quality of 0.6553.
        Water97State mixture = s_water.StateAt(T, 273.16, Q, 0.6553);

        Water97State again = s_water.StateAt(H, mixture[H] + 1e-3, S, mixture[S]);

        Assert.AreEqual(0.6553, again.VapourQuality!.Value, 1e-3);
        AssertAreClose(mixture[D], again[D], 1e-2);
    }

    [TestMethod]
    [DataRow(1073.1, 20e6, DisplayName = "hot; the original says 'Enthalpy out of range'")]
    [DataRow(273.16, 1e4, DisplayName = "cold; the original says 'Temperature out of range'")]
    [DataRow(273.155, 100e6, DisplayName = "cold and dense; the original says 'Entropy out of range'")]
    public void Defect_07_B7c_states_at_the_edge_of_the_range_are_found_from_enthalpy_and_entropy(
        double temperature, double pressure)
    {
        Water97State state = s_water.StateAt(T, temperature, P, pressure);

        Water97State again = s_water.StateAt(H, state[H], S, state[S]);

        Assert.AreEqual(temperature, again.Temperature, 0.032);
        AssertAreClose(pressure, again.Pressure, 0.01);
    }

    [TestMethod]
    public void Defect_07_B6_the_coldest_liquid_is_found_from_pressure_and_enthalpy()
    {
        // The original returns 273.12848 K, which it does not accept itself, and no density.
        Water97State state = s_water.StateAt(T, 273.15, P, 1e4);

        Water97State again = s_water.StateAt(P, 1e4, H, state[H]);

        Assert.IsTrue(again.Temperature >= 273.15);
        Assert.AreEqual(273.15, again.Temperature, 0.025);
        AssertAreClose(state[D], again[D], 1e-6);
    }

    [TestMethod]
    public void Defect_07_B6_the_hottest_steam_is_found_from_pressure_and_enthalpy()
    {
        // The original says 'Pressure out of range'.
        Water97State state = s_water.StateAt(T, 1073.15, P, 60e6);

        Water97State again = s_water.StateAt(P, 60e6, H, state[H]);

        Assert.AreEqual(1073.15, again.Temperature, 0.025);
        AssertAreClose(state[D], again[D], 1e-4);
    }

    [TestMethod]
    public void Defect_07_B8_the_phase_next_to_the_saturation_line_is_that_of_the_density()
    {
        // The original returns a density of 1.369 kg/m³ and the phase liquid.
        double saturation = SaturationLine.PressureAt(400);

        Water97State steam = s_water.StateAt(T, 400, P, 0.99999 * saturation);
        Water97State liquid = s_water.StateAt(T, 400, P, 1.00001 * saturation);

        Assert.AreEqual(Phase.Gas, steam.Phase);
        AssertAreClose(1.36924, steam[D], 1e-5);
        Assert.AreEqual(Phase.Liquid, liquid.Phase);
        AssertAreClose(937.486, liquid[D], 1e-5);
    }

    [TestMethod]
    public void The_phase_can_be_imposed_on_the_saturation_line_only()
    {
        double saturation = SaturationLine.PressureAt(400);

        Assert.ThrowsException<AmbiguousStateException>(() => s_water.StateAt(T, 400, P, saturation));
        Water97State steam = s_water.StateAt(T, 400, P, saturation, Phase.Gas);
        Water97State liquid = s_water.StateAt(T, 400, P, saturation, Phase.Liquid);
        Water97State elsewhere = s_water.StateAt(T, 400, P, 1.01 * saturation, Phase.Gas);

        AssertAreClose(s_water.StateAt(T, 400, Q, 1)[D], steam[D], 1e-12);
        AssertAreClose(s_water.StateAt(T, 400, Q, 0)[D], liquid[D], 1e-12);
        Assert.AreEqual(Phase.Liquid, elsewhere.Phase);
    }

    [TestMethod]
    public void A_liquid_that_is_nearly_saturated_counts_as_saturated_with_the_given_enthalpy()
    {
        // Temperature and pressure were recorded from the DLL. The entropy is 5e-5 J/(kg·K) below that of saturation.
        Water97State state = s_water.StateAt(H, 589487.2171406444, S, 1739.981730038895);

        Assert.AreEqual(0, state.VapourQuality!.Value, 1e-12);
        AssertAreClose(413.2168470752484, state.Temperature, 1e-12);
        AssertAreClose(362185.13874924893, state.Pressure, 1e-11);
    }

    [TestMethod]
    [DataRow(4861.0835768223615, 2370706.5614246977)]
    [DataRow(5162.671978516604, 2539360.2409562324)]
    public void Steam_beside_saturation_is_not_taken_for_saturated_steam(double entropy, double enthalpy)
    {
        // At constant enthalpy, hot steam outside of the two-phase region has a lower entropy than saturated steam.
        Water97State state = s_water.StateAt(H, enthalpy, S, entropy);

        Assert.IsNull(state.VapourQuality);
        Assert.AreEqual(Phase.Gas, state.Phase);
    }

    [TestMethod]
    public void Defect_07_B2_saturated_water_exists_at_the_critical_temperature()
    {
        // The original says 'Pressure out of range', because rounding moves the pressure above the critical one.
        Water97State critical = s_water.StateAt(T, 647.096, Q, 0);

        Assert.AreEqual(22.064e6, critical.Pressure);
        AssertAreClose(322, critical[D], 5e-3);
    }

    [TestMethod]
    public void Defect_07_B2_saturated_water_exists_at_the_lowest_temperature()
    {
        // The original says 'Pressure out of range'. It returns the pressure, but does not accept it itself.
        Water97State liquid = s_water.StateAt(T, 273.15, Q, 0);

        AssertAreClose(611.2126774443453, liquid.Pressure, 1e-12);
        AssertAreClose(999.79, liquid[D], 1e-5);
    }

    [TestMethod]
    [DataRow(21.99e6, 0.5)]
    [DataRow(22.06e6, 0.3)]
    [DataRow(22.0635e6, 0.8)]
    public void Defect_07_B10_1_mixtures_close_to_the_critical_pressure_have_sensible_values(
        double pressure, double quality)
    {
        // The original is wrong by up to 1800 J/(kg·K) and 1e9 J/kg here, or says 'Failed to converge!'.
        Water97State mixture = s_water.StateAt(P, pressure, Q, quality);

        AssertAreClose(mixture[S], s_water.StateAt(P, pressure, H, mixture[H])[S], 1e-9);
        AssertAreClose(mixture[H], s_water.StateAt(P, pressure, S, mixture[S])[H], 1e-9);
    }

    [TestMethod]
    [DataRow(1e3, 4540.454755269421)]
    [DataRow(0.1e6, 4330.701082356312)]
    [DataRow(10e6, 4488.161896097162)]
    [DataRow(21.9e6, 4428.786877566934)]
    public void Kept_07_B10_1_entropy_of_a_mixture_from_pressure_and_enthalpy_is_that_of_the_original(
        double pressure, double entropy)
    {
        // Recorded from the DLL. The exact entropy of the first state, for example, is 4540.420 J/(kg·K).
        double enthalpy = s_water.StateAt(P, pressure, Q, 0.5)[H];

        AssertAreClose(entropy, s_water.StateAt(P, pressure, H, enthalpy)[S], 1e-9);
    }

    [TestMethod]
    public void Kept_07_B10_2_the_reported_limit_is_lower_than_the_hottest_state()
    {
        Assert.AreEqual(1073.15, s_water.Constant(Property.MaximumTemperature));
        Assert.AreEqual(2273.15, s_water.StateAt(T, 2273.15, P, 50e6).Temperature);
    }
}
