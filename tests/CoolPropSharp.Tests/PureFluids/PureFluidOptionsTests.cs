using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// Tests what each of the four options changes. Expected values were recorded from the DLL of CoolProp 8.1.0 with the
/// same settings.
/// </summary>
[TestClass]
public class PureFluidOptionsTests
{
    private static readonly PureFluidOptions s_withoutLimits = new() { CheckLimits = false };

    [TestMethod]
    [DataRow("1-Butene", 61.46, Property.MolarDensity, 0.00424, Property.Pressure, 2.164341621231)]
    [DataRow("1-Butene", 83.41, Property.MolarQuality, 0, Property.Pressure, 8.292851146817e-8)]
    [DataRow("Argon", 58.6642, Property.Pressure, 7294500.8, Property.MolarDensity, 39579.623203394)]
    [DataRow("R410A", 180.33666449450186, Property.MolarQuality, 1, Property.Pressure, 6868.500830099)]
    public void Below_the_range_the_equations_are_evaluated_only_without_limits(
        string fluid, double temperature, Property second, double value, Property output, double expected)
    {
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(T, temperature, second, value));

        PureFluidState state = Fluid.LoadPure(fluid, s_withoutLimits).StateAt(T, temperature, second, value);
        AssertAreClose(expected, state[output], 1e-10);
    }

    [TestMethod]
    [DataRow("Dichloroethane", 561.5967592, 5227359.18)]
    [DataRow("D6", 645.7762442, 961679.52)]
    public void Without_superancillary_functions_the_saturation_curve_ends_at_the_published_critical_temperature(
        string fluid, double temperature, double pressure)
    {
        // The equation of state itself has a critical temperature that is 0.02 K lower. In between there is no exact
        // equilibrium, so the pressures of the two libraries differ by up to 3e-6.
        var options = new PureFluidOptions { UseSuperancillaries = false, UseCriticalSplines = false };

        PureFluidState liquid = Fluid.LoadPure(fluid, options).StateAt(T, temperature, Q, 0);

        AssertAreClose(pressure, liquid.Pressure, 5e-6);
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(T, temperature, Q, 0));
    }

    [TestMethod]
    [DataRow("Water", 647.0)]
    [DataRow("n-Propane", 369.85)]
    [DataRow("Cyclopentane", 511.71495807572677)]
    public void Critical_splines_only_save_time(string fluid, double temperature)
    {
        double PressureWith(PureFluidOptions options) =>
            Fluid.LoadPure(fluid, options).StateAt(T, temperature, Q, 0).Pressure;

        double exact = PressureWith(PureFluidOptions.Default);
        double withSplines = PressureWith(new() { UseSuperancillaries = false });
        double withoutSplines = PressureWith(new() { UseSuperancillaries = false, UseCriticalSplines = false });

        AssertAreClose(exact, withSplines, 1e-8);
        AssertAreClose(exact, withoutSplines, 1e-8);
    }

    [TestMethod]
    public void A_temperature_within_a_microkelvin_of_the_critical_one_counts_as_critical_if_wanted()
    {
        const double Temperature = 359.3449992;
        double PressureWith(bool isCritical) => Fluid
            .LoadPure("R407C", new PureFluidOptions { TreatNearlyCriticalAsCritical = isCritical })
            .StateAt(T, Temperature, Q, 1).Pressure;

        AssertAreClose(4631722.8292753, PressureWith(isCritical: true), 1e-11);
        AssertAreClose(4631561.9345744, PressureWith(isCritical: false), 1e-11);
    }
}
