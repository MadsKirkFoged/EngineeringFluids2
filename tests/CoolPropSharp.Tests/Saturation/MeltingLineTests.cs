using CoolPropSharp.Saturation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Saturation;

[TestClass]
public sealed class MeltingLineTests
{
    /// <summary>
    /// The melting line of water as published: IAPWS, Revised Release on the Pressure along the Melting and Sublimation
    /// Curves of Ordinary Water Substance (2011). The data file has 623.4 MPa instead of 632.4 MPa in the last part.
    /// </summary>
    private static readonly MeltingLine s_publishedWater = new(
    [
        IcePart(273.16, 611.657, [-1195393.37, -80818.3159, -3338.2686], [3, 25.75, 103.75], 251.165),
        IcePart(251.165, 208.566e6, [0.299948], [60], 256.164),
        IcePart(256.164, 350.1e6, [1.18721], [8], 273.31),
        IcePart(273.31, 632.4e6, [1.07476], [4.6], 355),
    ]);

    [TestMethod]
    [DataRow(138.268e6, 260)]
    [DataRow(268.685e6, 254)]
    [DataRow(479.640e6, 265)]
    [DataRow(1356.76e6, 320)]
    public void Water_agrees_with_the_check_values_of_the_IAPWS_release(double pressure, double temperature)
    {
        Assert.AreEqual(temperature, s_publishedWater.TemperatureAt(pressure), 1e-3);
    }

    [TestMethod]
    public void Below_the_triple_point_the_melting_pressure_of_water_is_that_of_the_denser_ice()
    {
        Assert.AreEqual(268.685e6, s_publishedWater.PressureAt(254), 1e3);
        Assert.AreEqual(479.640e6, s_publishedWater.PressureAt(265), 1e3);
        Assert.AreEqual(1356.76e6, s_publishedWater.PressureAt(320), 1e4);
    }

    [TestMethod]
    public void Water_can_be_liquid_down_to_251_kelvin()
    {
        Assert.AreEqual(251.165, s_publishedWater.LowestTemperature);
        Assert.AreEqual(273.16, s_publishedWater.Start.Temperature);
        Assert.AreEqual(611.657, s_publishedWater.Start.Pressure, 1e-9);
        Assert.AreEqual(355, s_publishedWater.End.Temperature);
    }

    [TestMethod]
    public void No_solid_exists_above_the_highest_temperature_up_to_a_pressure()
    {
        // Ordinary ice melts at lower temperatures when it is compressed, so the triple point is the warmest at first.
        Assert.AreEqual(273.16, s_publishedWater.HighestTemperatureUpTo(1e3));
        Assert.AreEqual(273.16, s_publishedWater.HighestTemperatureUpTo(220e6));
        Assert.AreEqual(320, s_publishedWater.HighestTemperatureUpTo(1356.76e6), 1e-3);
        Assert.AreEqual(355, s_publishedWater.HighestTemperatureUpTo(1e12));
    }

    [TestMethod]
    [DataRow("Air", 1e8, 75.920)]
    [DataRow("Air", 1e9, 167.875)]
    [DataRow("Neon", 1e8, 37.083)]
    [DataRow("Neon", 1e9, 109.769)]
    public void Melting_temperatures_agree_with_the_reference_values_of_the_original_test_suite(
        string fluid, double pressure, double temperature)
    {
        Assert.AreEqual(temperature, FluidDataFiles.MeltingLine(fluid).TemperatureAt(pressure), 1e-4 * temperature);
    }

    [TestMethod]
    public void Pressure_and_temperature_are_inverse_to_each_other_for_every_fluid()
    {
        // The two parts of water that overlap because of the error in its data file are left out.
        foreach (string fluid in FluidDataFiles.FluidsWithMeltingLine.Where(name => name != "Water"))
        {
            MeltingLine line = FluidDataFiles.MeltingLine(fluid);
            double lowest = fluid == "HeavyWater" ? line.LowestTemperature : line.Start.Temperature;
            foreach (double temperature in Spaced.Evenly(lowest, line.End.Temperature, steps: 50))
            {
                double found = line.TemperatureAt(line.PressureAt(temperature));

                // A joint between two parts belongs to both, and their coefficients are rounded to six digits.
                Assert.AreEqual(temperature, found, 1e-9 * temperature, $"{fluid} at {temperature} K");
            }
        }
    }

    [TestMethod]
    public void The_melting_line_has_no_gaps_between_its_ends()
    {
        // The parts for heavy water miss each other by up to 21 kPa, and the original fails in between.
        MeltingLine heavyWater = FluidDataFiles.MeltingLine("HeavyWater");
        Assert.AreEqual(254.415, heavyWater.TemperatureAt(222.404e6), 1e-9);

        foreach (string fluid in FluidDataFiles.FluidsWithMeltingLine)
        {
            MeltingLine line = FluidDataFiles.MeltingLine(fluid);
            foreach (double pressure in Spaced.Evenly(line.Start.Pressure, line.End.Pressure, steps: 200))
            {
                double temperature = line.TemperatureAt(pressure);

                // Many Simon equations subtract two large numbers at the triple point, which costs a few digits.
                double rounding = 1e-11 * temperature;
                Assert.IsTrue(temperature > line.LowestTemperature - rounding, fluid);
                Assert.IsTrue(temperature < line.End.Temperature + rounding, fluid);
            }
        }
    }

    [TestMethod]
    public void Conditions_beyond_the_ends_are_refused()
    {
        var pressureError = Assert.ThrowsException<OutOfRangeException>(() => s_publishedWater.TemperatureAt(3e9));
        StringAssert.Contains(pressureError.Message, "3000000000 Pa");
        StringAssert.Contains(pressureError.Message, "611.657");

        var temperatureError = Assert.ThrowsException<OutOfRangeException>(() => s_publishedWater.PressureAt(250));
        StringAssert.Contains(temperatureError.Message, "251.165 K to 355 K");

        Assert.ThrowsException<OutOfRangeException>(() => s_publishedWater.TemperatureAt(100));
        Assert.ThrowsException<OutOfRangeException>(() => s_publishedWater.TemperatureAt(double.NaN));
    }

    private static PolynomialMeltingPart IcePart(
        double startTemperature,
        double startPressure,
        double[] coefficients,
        double[] exponents,
        double endTemperature) =>
        new(MeltingVariable.ReducedTemperature, startTemperature, startPressure, coefficients, exponents,
            startTemperature, endTemperature);
}
