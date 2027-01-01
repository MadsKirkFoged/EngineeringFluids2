using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.HumidAirProperty;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>
/// The states of humid air that docs/DIFFERENCES.md mentions as examples, so that the document stays true. The results of
/// the original in the comments were recorded from the DLL of CoolProp 8.1.0.
/// </summary>
[TestClass]
public class DocumentedStateTests
{
    [TestMethod]
    [DataRow(DewPointTemperature, 146.0419, IsobaricHeatCapacityPerHumidAir, 1041.830436, 387815.72, 149.8866, DisplayName = "06-BUG-4, original 553.38 K")]
    [DataRow(DewPointTemperature, 138.2295, IsochoricHeatCapacityPerDryAir, 769.200411, 1981847.49, 618.0157, DisplayName = "06-BUG-4, original 148.46 K")]
    [DataRow(RelativeHumidity, 1.0, IsobaricHeatCapacityPerDryAir, 1475.38665, 3386096.7, 158.5214, DisplayName = "06-BUG-10, original 436.29 K")]
    [DataRow(RelativeHumidity, 1.0, Viscosity, 1.916063e-5, 180926.155, 347.3082, DisplayName = "06-10.4, original 347.7416 K")]
    [DataRow(RelativeHumidity, 1.0, Viscosity, 1.0670706e-5, 11.084619, 227.2190, DisplayName = "03-17.5, original 155.0549 K")]
    [DataRow(DewPointTemperature, 197.47314623507103, IsobaricHeatCapacityPerDryAir, 1006.102144, 83135.16, 197.4732, DisplayName = "end of the range, original 300.8332 K")]
    [DataRow(HumidityRatio, 0.0099, EnthalpyPerDryAir, 20_000, 101_325, 268.5216, DisplayName = "supersaturated, as in the original")]
    [DataRow(HumidityRatio, 0.0145, VolumePerDryAir, 0.79, 101_325, 272.7061, DisplayName = "supersaturated, as in the original")]
    public void The_temperature_of_an_example_is_that_of_the_document(
        HumidAirProperty water, double waterValue, HumidAirProperty other, double otherValue, double pressure,
        double expected)
    {
        HumidAirState air = HumidAirState.At(pressure, water, waterValue, other, otherValue);

        Assert.AreEqual(expected, air.DryBulbTemperature, 1e-4);
        AssertAreClose(otherValue, air[other], 1e-7);
        AssertAreClose(waterValue, air[water], 1e-9);
    }

    /// <summary>
    /// 06-BUG-10: the original returns 4.172e-3 m³/kg and a negative heat capacity, which belong to an unstable state.
    /// </summary>
    [TestMethod]
    public void The_volume_next_to_the_densest_gas_is_that_of_a_stable_state()
    {
        HumidAirState air = HumidAirState.At(3490540.7, DryBulbTemperature, 130.7231, RelativeHumidity, 0.864);

        AssertAreClose(4.27045e-3, air.VolumePerDryAir, 1e-6);
        AssertAreClose(223_524.5, air.IsobaricHeatCapacityPerDryAir, 1e-6);
    }

    /// <summary>06-BUG-10: the original returns 2.9e-4 m³/kg and a wet bulb that is 2.2 K warmer than the air.</summary>
    [TestMethod]
    public void A_state_that_is_no_gas_has_neither_a_volume_nor_a_wet_bulb()
    {
        HumidAirState air = HumidAirState.At(4278686.4, DryBulbTemperature, 130.628, RelativeHumidity, 0.844);

        Assert.ThrowsException<SolutionNotFoundException>(() => air.VolumePerDryAir);
        Assert.ThrowsException<SolutionNotFoundException>(() => air.WetBulbTemperature);
    }

    /// <summary>06-BUG-10: the original has a compressibility factor of -0.0030 and no wet bulb.</summary>
    [TestMethod]
    public void Cold_compressed_air_has_a_wet_bulb_next_to_its_own_temperature()
    {
        HumidAirState air = HumidAirState.At(6741951.83, DryBulbTemperature, 145.16365, RelativeHumidity, 0.168);

        Assert.AreEqual(0.43680, air[CompressibilityFactor], 1e-5);
        Assert.AreEqual(0, 145.16365 - air.WetBulbTemperature, 1e-8);
        Assert.IsTrue(air.WetBulbTemperature < 145.16365);
    }

    /// <summary>
    /// 06-10.4: the original returns a humidity ratio of 1.83e-4, three million times as much as the air can hold.
    /// </summary>
    [TestMethod]
    public void Of_two_humidity_ratios_the_one_of_dry_air_is_returned()
    {
        HumidAirState air = HumidAirState.At(
            1090030.88, DryBulbTemperature, 160.602, InternalEnergyPerHumidAir, -164287.79);

        Assert.IsTrue(air.HumidityRatio < 2e-8);
        AssertAreClose(-164287.79, air[InternalEnergyPerHumidAir], 1e-10);
    }
}
