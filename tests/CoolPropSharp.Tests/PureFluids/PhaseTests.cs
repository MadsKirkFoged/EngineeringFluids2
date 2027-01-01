using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Tests how phases are named, which states are refused, and what an imposed phase does. Expected phases were recorded
/// from the original DLL, version 8.1.0: docs/behaviour/03-pure-flash.md, 19.
/// </summary>
[TestClass]
public class PhaseTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;

    [TestMethod]
    [DataRow(300, 1e5, Phase.Liquid)]
    [DataRow(280, 100, Phase.Gas)]
    [DataRow(265, 1e8, Phase.SupercriticalLiquid)]
    [DataRow(700, 3e7, Phase.Supercritical)]
    [DataRow(700, 1e5, Phase.SupercriticalGas)]
    public void The_phase_of_water_depends_on_temperature_and_pressure(
        double temperature, double pressure, Phase expected)
    {
        Assert.AreEqual(expected, Fluid.LoadPure("Water").StateAt(T, temperature, P, pressure).Phase);
    }

    [TestMethod]
    public void At_the_critical_temperature_and_pressure_the_fluid_is_critical()
    {
        PureFluidModel water = Fluid.LoadPure("Water");

        PureFluidState state = water.StateAt(
            T, water.Constant(Property.CriticalTemperature), P, water.Constant(Property.CriticalPressure));

        Assert.AreEqual(Phase.CriticalPoint, state.Phase);
        AssertAreClose(water.Constant(Property.CriticalMolarDensity), state.MolarDensity, 1e-9);
    }

    [TestMethod]
    [DataRow(272, 101_325, DisplayName = "ice")]
    [DataRow(260, 100, DisplayName = "below the triple point")]
    [DataRow(-1, 1e5, DisplayName = "negative temperature")]
    [DataRow(300, -1, DisplayName = "negative pressure")]
    [DataRow(300, double.NaN, DisplayName = "not a number")]
    public void States_that_are_not_fluid_are_refused(double temperature, double pressure)
    {
        PureFluidModel water = Fluid.LoadPure("Water");

        Assert.ThrowsException<OutOfRangeException>(() => water.StateAt(T, temperature, P, pressure));
    }

    [TestMethod]
    public void The_message_about_an_infinite_value_says_that_it_must_be_finite()
    {
        var error = Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.LoadPure("Water").StateAt(T, 300, P, double.PositiveInfinity));

        StringAssert.Contains(error.Message, "finite");
    }

    /// <summary>The powers of the temperature are too large for a double. The gas is not too dense.</summary>
    [TestMethod]
    public void The_message_about_a_missing_pressure_does_not_blame_the_density_of_a_thin_gas()
    {
        var error = Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.LoadPure("Water").StateAt(T, 1e300, Property.MolarDensity, 1));

        StringAssert.Contains(error.Message, "outside of the range of the equation");
        Assert.IsFalse(error.Message.Contains("too high"), error.Message);
    }

    [TestMethod]
    public void The_check_for_ice_can_be_switched_off()
    {
        PureFluidModel water = Fluid.LoadPure("Water", new PureFluidOptions { CheckLimits = false });

        PureFluidState supercooled = water.StateAt(T, 270, P, 101_325);

        Assert.AreEqual(Phase.Liquid, supercooled.Phase);
        Assert.IsTrue(supercooled.MassDensity is > 999 and < 1000);
    }

    [TestMethod]
    public void An_imposed_phase_gives_a_superheated_liquid_or_a_subcooled_vapour()
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        double boiling = water.StateAt(T, 400, Property.MolarQuality, 0).Pressure;

        PureFluidState liquid = water.StateAt(T, 400, P, 0.9 * boiling, Phase.Liquid);
        PureFluidState vapour = water.StateAt(T, 400, P, 1.1 * boiling, Phase.Gas);

        Assert.AreEqual(Phase.Liquid, liquid.Phase);
        Assert.IsTrue(liquid.MassDensity > 900);
        Assert.AreEqual(Phase.Gas, vapour.Phase);
        Assert.IsTrue(vapour.MassDensity < 2);
    }

    [TestMethod]
    public void A_boiling_fluid_is_not_determined_by_temperature_and_pressure()
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        double boiling = water.StateAt(T, 400, Property.MolarQuality, 0).Pressure;

        var error = Assert.ThrowsException<AmbiguousStateException>(() => water.StateAt(T, 400, P, boiling));

        StringAssert.Contains(error.Message, "vapour quality");
    }

    [TestMethod]
    public void A_blend_between_dew_and_bubble_pressure_is_not_determined_by_temperature_and_pressure()
    {
        PureFluidModel blend = Fluid.LoadPure("R407C");
        double bubble = blend.StateAt(T, 280, Property.MolarQuality, 0).Pressure;
        double dew = blend.StateAt(T, 280, Property.MolarQuality, 1).Pressure;

        Assert.IsTrue(dew < bubble);
        Assert.ThrowsException<AmbiguousStateException>(() => blend.StateAt(T, 280, P, (dew + bubble) / 2));
    }

    /// <summary>
    /// The bubble curve ends below the critical pressure, 2849000 Pa for SES36. The densities were recorded from the
    /// original DLL, version 8.1.0. In between, the pressure falls with rising density.
    /// </summary>
    [TestMethod]
    [DataRow("SES36", 450.542790466718, 2848999, Phase.Liquid, 2578.612373)]
    [DataRow("SES36", 450.542790466718, 2849001, Phase.SupercriticalLiquid, 3023.280724)]
    [DataRow("Air", 132.4, 3785999, Phase.Liquid, 13394.4421477)]
    [DataRow("Air", 132.4, 3786001, Phase.SupercriticalLiquid, 13394.5268616)]
    [DataRow("Air", 132.55, 3785999, Phase.SupercriticalGas, 11602.1946717)]
    [DataRow("Air", 132.55, 3786001, Phase.Supercritical, 11602.3694589)]
    public void A_blend_is_supercritical_only_above_its_critical_pressure(
        string fluid, double temperature, double pressure, Phase phase, double molarDensity)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, P, pressure);

        Assert.AreEqual(phase, state.Phase);
        AssertAreClose(molarDensity, state.MolarDensity, 1e-9);
    }

    /// <summary>
    /// The pressure is far below that of boiling, 2540517 Pa. The density was recorded from the original DLL, version 8.1.0.
    /// </summary>
    [TestMethod]
    [DataRow(Phase.Liquid)]
    [DataRow(Phase.SupercriticalLiquid)]
    public void A_superheated_liquid_can_be_imposed_under_both_names(Phase phase) => AssertAreClose(
        7621.829861850419,
        Fluid.LoadPure("R12").StateAt(T, 358.3599852292833, P, 1035249.7322611264, phase).MolarDensity,
        1e-9);

    /// <summary>
    /// A little above the critical pressure that is given for SES36, its equation still has two densities for some temperatures.
    /// With rising temperature the density jumps from 2831 to 2776 mol/m³. A state in between is stable near both ends only.
    /// </summary>
    [TestMethod]
    public void A_state_within_a_jump_of_the_density_is_found_from_pressure_and_enthalpy()
    {
        const double Pressure = 2856813.2255362784;
        PureFluidModel blend = Fluid.LoadPure("SES36");

        PureFluidState state = blend.StateAt(P, Pressure, Property.MassEnthalpy, 456381.94814397057);
        PureFluidState same = blend.StateAt(T, state.Temperature, Property.MolarDensity, state.MolarDensity);

        AssertAreClose(2823.8229, state.MolarDensity, 1e-7);
        AssertAreClose(Pressure, same.Pressure, 1e-12);
        AssertAreClose(456381.94814397057, same[Property.MassEnthalpy], 1e-10);
        Assert.ThrowsException<SolutionNotFoundException>(
            () => blend.StateAt(P, Pressure, Property.MassEnthalpy, 456_800));
    }
}
