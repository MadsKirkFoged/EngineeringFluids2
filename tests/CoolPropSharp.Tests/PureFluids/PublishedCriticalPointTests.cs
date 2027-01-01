using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// The saturation curves of water end at 647.0959999999873 K and 22063999.999997754 Pa, a rounding error below the critical point
/// that everybody types.
/// </summary>
[TestClass]
public class PublishedCriticalPointTests
{
    /// <summary>
    /// 647.096 K, 22.064 MPa and 322 kg/m3: IAPWS R2-83(1992), Release on the Values of Temperature, Pressure and Density of Ordinary
    /// and Heavy Water Substances at their Respective Critical Points. The values are also in NISTIR 5078.
    /// </summary>
    [TestMethod]
    [DataRow(0.0)]
    [DataRow(0.5)]
    [DataRow(1.0)]
    public void The_critical_point_of_water_has_every_quality(double quality)
    {
        Assert.AreEqual(322, CoolProp.PropsSI("D", "T", 647.096, "Q", quality, "Water"), 0.5);
        Assert.AreEqual(322, CoolProp.PropsSI("D", "P", 22.064e6, "Q", quality, "Water"), 0.5);
        Assert.AreEqual(22.064e6, CoolProp.PropsSI("P", "T", 647.096, "Q", quality, "Water"), 500);
        Assert.AreEqual(647.096, CoolProp.PropsSI("T", "P", 22.064e6, "Q", quality, "Water"), 0.0005);
    }

    [TestMethod]
    public void Values_that_are_really_above_the_critical_point_are_refused()
    {
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.PropsSI("D", "T", 647.096 * (1 + 1e-11), "Q", 0, "Water"));
        Assert.ThrowsException<OutOfRangeException>(() => CoolProp.PropsSI("D", "P", 22.064e6 * (1 + 1e-11), "Q", 0, "Water"));
    }

    [TestMethod]
    [DataRow("CarbonDioxide")]
    [DataRow("Ammonia")]
    [DataRow("R134a")]
    [DataRow("Argon")]
    public void A_rounding_error_above_the_critical_point_is_accepted_for_other_fluids(string name)
    {
        FluidModel fluid = Fluid.Load(name);
        double temperature = fluid.Constant(Property.CriticalTemperature);
        double pressure = fluid.Constant(Property.CriticalPressure);

        FluidState ofTemperature = fluid.StateAt(Property.Temperature, temperature * (1 + 5e-13), Property.MolarQuality, 0);
        FluidState ofPressure = fluid.StateAt(Property.Pressure, pressure * (1 + 5e-13), Property.MolarQuality, 0);

        Assert.AreEqual(temperature, ofTemperature.Temperature);
        Assert.AreEqual(pressure, ofPressure.Pressure);
    }

    /// <summary>Recorded from CoolProp 8.1.0. The last temperature counts as critical, because it is less than 1e-6 K higher.</summary>
    [TestMethod]
    [DataRow("R407C", 359.345, 5260.000046401775, 4631722.898891335)]
    [DataRow("R407C", 359.34500099, 5260.000046401775, 4631722.985041169)]
    [DataRow("SES36", 450.7, 2800, 2857130.743946025)]
    [DataRow("SES36", 450.70000099, 2800, 2857130.79544032)]
    public void The_critical_point_of_a_blend_has_every_quality(string name, double temperature, double density, double pressure)
    {
        FluidModel blend = Fluid.Load(name);
        foreach (double quality in new[] { 0, 0.3, 1 })
        {
            FluidState state = blend.StateAt(Property.Temperature, temperature, Property.MolarQuality, quality);

            Assert.AreEqual(density, state.MolarDensity, 1e-12 * density);
            Assert.AreEqual(pressure, state.Pressure, 1e-12 * pressure);
        }

        Assert.ThrowsException<OutOfRangeException>(
            () => blend.StateAt(Property.Temperature, temperature + 1.1e-6, Property.MolarQuality, 0));
    }
    /// <summary>
    /// Steam of 1800 and 2025 K. The equation ends at 2000 K, and the search for enthalpy with entropy at 1.01 times this temperature, as
    /// in the original.
    /// </summary>
    [TestMethod]
    public void The_message_about_enthalpy_and_entropy_names_the_highest_temperature()
    {
        FluidModel water = Fluid.Load("Water");
        FluidState StateAt(double temperature) => water.StateAt(Property.Temperature, temperature, Property.Pressure, 1e4, Phase.Gas);
        FluidState warm = StateAt(2015);
        FluidState hot = StateAt(2025);

        FluidState found = water.StateAt(
            Property.MolarEnthalpy, warm[Property.MolarEnthalpy], Property.MolarEntropy, warm[Property.MolarEntropy]);
        var error = Assert.ThrowsException<OutOfRangeException>(() => water.StateAt(
            Property.MolarEnthalpy, hot[Property.MolarEnthalpy], Property.MolarEntropy, hot[Property.MolarEntropy]));

        Assert.AreEqual(2015, found.Temperature, 1e-6);
        StringAssert.Contains(error.Message, "The search ends at 2020 K.");
    }
}
