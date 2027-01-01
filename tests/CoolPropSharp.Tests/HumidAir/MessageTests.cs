using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>A message says what is wrong with the values that were given, and not where a search has failed.</summary>
[TestClass]
public class MessageTests
{
    [TestMethod]
    [DataRow("R", "T", 280, "W", 0.0099, 101_325, "supersaturated: at 280 K it can hold 0.006173 kg of water")]
    [DataRow("R", "T", 280, "W", 0.0099, 101_325, "contains 0.0099. Water condenses below the dew point of 286.98 K.")]
    [DataRow("W", "T", 280, "R", 1.5, 101_325, "RelativeHumidity from 0 to 1, but the given value is 1.5.")]
    [DataRow("W", "T", 624, "R", 0.5, 101_325, "from 130 to 623.15 K, but the given value is 624 K.")]
    [DataRow("W", "T", 298.15, "B", 300.15, 101_325, "A wet bulb is never warmer than the air, but 300.15 K is more than 298.15 K.")]
    [DataRow("T", "B", 273.15, "R", 0.01, 89_000, "At 273.16 K the ice on a wet bulb melts.")]
    [DataRow("T", "W", 0, "R", 0, 101_325, "HumidityRatio = 0 and RelativeHumidity = 0 both say that the air is dry.")]
    [DataRow("T", "R", 0, "W", 0, 101_325, "This is possible at every temperature.")]
    [DataRow("H", "R", 0, "psi_w", 0, 101_325, "RelativeHumidity = 0 and WaterMoleFraction = 0 both say")]
    [DataRow("V", "P_w", 0, "R", 0, 101_325, "WaterPartialPressure = 0 and RelativeHumidity = 0 both say")]
    public void The_message_names_the_reason(
        string output, string name1, double value1, string name2, double value2, double pressure, string expected)
    {
        FluidPropertyException? error = null;
        try
        {
            CoolProp.HAPropsSI(output, name1, value1, name2, value2, "P", pressure);
        }
        catch (FluidPropertyException exception)
        {
            error = exception;
        }

        Assert.IsNotNull(error);
        StringAssert.Contains(error.Message, expected);
    }

    /// <summary>
    /// The model accepts a little more water than the air can hold, and so does the original: it returns 0.0216199757 too.
    /// </summary>
    [TestMethod]
    public void A_wet_bulb_a_little_warmer_than_the_air_belongs_to_supersaturated_air()
    {
        HumidAirState air = HumidAirState.At(
            101_325, HumidAirProperty.DryBulbTemperature, 298.15, HumidAirProperty.WetBulbTemperature, 299);

        Assert.AreEqual(0.0216199757, air.HumidityRatio, 1e-10);
        Assert.IsTrue(air.IsSupersaturated);
    }
}
