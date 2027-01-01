using CoolPropSharp.HumidAir;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.HumidAirProperty;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>
/// Proven errors of CoolProp 8.1.0 in humid air. docs/DIFFERENCES.md lists them under the same references. Results of
/// the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedHumidAirDefectTests
{
    private const double Atmosphere = 101_325;

    [TestMethod]
    public void Defect_06_BUG_2_hot_air_of_very_low_pressure_is_calculated()
    {
        // The original refuses all pressures below 611.213 Pa when the air is warmer than 273.16 K. Without real-gas
        // effects the mole fraction is R·p_sat / p. At 300 K, p_sat is 3536.8 Pa.
        HumidAirState air = HumidAirState.At(300, DryBulbTemperature, 300, RelativeHumidity, 0.01);

        double saturationPressure = Fluid.LoadPure("Water")
            .StateAt(Property.Temperature, 300, Property.MolarQuality, 1).Pressure;
        AssertAreClose(0.01 * saturationPressure / 300, air.WaterMoleFraction, 1e-3);
        AssertHasWetBulb(air);
    }

    [TestMethod]
    [DataRow(230, 1e7)]
    [DataRow(230, 9e6)]
    [DataRow(200, 7e6)]
    [DataRow(240, 1e7)]
    public void Defect_06_BUG_3_cold_compressed_air_has_an_entropy(double temperature, double pressure)
    {
        // The original returns no entropy, although it returns volume and enthalpy. The check: T·ds = dh - v·dp.
        HumidAirState Air(double p) => HumidAirState.At(p, DryBulbTemperature, temperature, HumidityRatio, 0);
        double step = 1e-4 * pressure;
        HumidAirState lower = Air(pressure - step);
        HumidAirState upper = Air(pressure - step / 2);

        double volume = (upper.EnthalpyPerDryAir - lower.EnthalpyPerDryAir
            - temperature * (upper.EntropyPerDryAir - lower.EntropyPerDryAir)) / (step / 2);

        AssertAreClose(Air(pressure - 0.75 * step).VolumePerDryAir, volume, 1e-4);
    }

    [TestMethod]
    [DataRow(300, 0)]
    [DataRow(300, 1e-15)]
    public void Defect_06_BUG_4_dry_air_has_no_dew_point(double temperature, double humidityRatio)
    {
        // The original returns 149.395 K for dry air of 101325 Pa and 137.54 K at 10 MPa: the start of its search.
        HumidAirState air = HumidAirState.At(Atmosphere, DryBulbTemperature, temperature, HumidityRatio, humidityRatio);

        Assert.ThrowsException<OutOfRangeException>(() => air.DewPointTemperature);
    }

    [TestMethod]
    [DataRow(132)]
    [DataRow(150)]
    [DataRow(180)]
    public void Defect_06_BUG_4_very_dry_air_has_an_exact_dew_point(double dewPoint)
    {
        // The original stops where the partial pressure is right within 1e-5 Pa: saturated air of 131.95 K and 7898 Pa
        // has a dew point of 149.46 K there.
        HumidAirState air = HumidAirState.At(7898, DryBulbTemperature, dewPoint, RelativeHumidity, 1);

        Assert.AreEqual(dewPoint, air.DewPointTemperature, 1e-8);
    }

    [TestMethod]
    [DataRow(300, 1e7, 0, 299.422117)]
    [DataRow(300, 1e7, 0.5, 299.711385)]
    [DataRow(260, 2e6, 0, 259.825341)]
    [DataRow(400, 2e6, 1, 400)]
    [DataRow(340, 1e7, 1, 340)]
    public void Defect_06_BUG_6_air_of_high_pressure_has_a_wet_bulb_temperature(
        double temperature, double pressure, double humidity, double expected)
    {
        // The original returns no value. The expected ones are roots of the original equation found by bisection.
        HumidAirState air = HumidAirState.At(pressure, DryBulbTemperature, temperature, RelativeHumidity, humidity);

        Assert.AreEqual(expected, air.WetBulbTemperature, 2e-6);
    }

    [TestMethod]
    public void Defect_06_BUG_8_the_reference_state_of_water_has_no_influence()
    {
        // In the original, B changes from 292.555 to 292.191 K if the zero of the enthalpy of water was moved before.
        CoolProp.SetReferenceState("Water", "NBP");
        try
        {
            // New equations, as in a program that has not used humid air before.
            Conditions conditions = new HumidAirEquations().At(300, Atmosphere);
            var air = new MoistAir(conditions, 0.5 * conditions.SaturatedWaterFraction);

            Assert.AreEqual(292.5550341878306, air[WetBulbTemperature], 1e-7);
            Assert.AreEqual(292.5550341878306, CoolProp.HAPropsSI("B", "T", 300, "P", Atmosphere, "R", 0.5), 1e-7);
        }
        finally
        {
            CoolProp.SetReferenceState("Water", "RESET");
        }
    }

    [TestMethod]
    public void Defect_06_BUG_9_saturated_air_has_a_relative_humidity_of_one()
    {
        // The original refuses 43 of these 200 states, because a rounding error makes the result larger than 1.
        for (int i = 0; i < 200; i++)
        {
            double temperature = 250 + 0.5 * i;
            HumidAirState saturated = HumidAirState.At(
                Atmosphere, DryBulbTemperature, temperature, RelativeHumidity, 1);

            HumidAirState same = HumidAirState.At(
                Atmosphere, DryBulbTemperature, temperature, HumidityRatio, saturated.HumidityRatio);
            HumidAirState fromDewPoint = HumidAirState.At(
                Atmosphere, DryBulbTemperature, temperature, DewPointTemperature, temperature);

            Assert.IsTrue(same.RelativeHumidity is > 1 - 1e-9 and <= 1);
            Assert.IsTrue(fromDewPoint.RelativeHumidity is > 1 - 1e-9 and <= 1);
        }
    }

    [TestMethod]
    public void Defect_06_BUG_10_a_state_without_a_gas_like_volume_is_refused()
    {
        // The original returns a volume of 9.77e-4 m³/kg and an enthalpy of -212 MJ/kg: a second solution of an
        // equation that is made for gases.
        HumidAirState air = HumidAirState.At(1e7, DryBulbTemperature, 473.15, HumidityRatio, 1);

        Assert.ThrowsException<SolutionNotFoundException>(() => air.VolumePerDryAir);
        Assert.ThrowsException<SolutionNotFoundException>(() => air.EnthalpyPerDryAir);
    }

    [TestMethod]
    [DataRow(135)]
    [DataRow(142)]
    public void Defect_06_BUG_10_the_volume_of_very_cold_air_falls_steadily_with_pressure(double temperature)
    {
        // The original returns -4.7e-4 m³/kg at 135 K and 5 MPa, 1.9e-4 at 142 K and 6 MPa, and nothing above that.
        double previous = double.PositiveInfinity;
        for (double pressure = 1e6; pressure <= 1e7; pressure += 5e5)
        {
            double volume = HumidAirState.At(pressure, DryBulbTemperature, temperature, HumidityRatio, 0).VolumePerDryAir;

            Assert.IsTrue(volume > 0 && volume < previous);
            previous = volume;
        }
    }

    [TestMethod]
    [DataRow(Viscosity)]
    [DataRow(CompressibilityFactor)]
    [DataRow(IsentropicExponent)]
    [DataRow(IsobaricHeatCapacityPerHumidAir)]
    public void Defect_06_10_a_temperature_that_was_found_has_the_property_exactly(HumidAirProperty property)
    {
        // The original accepts a viscosity that is wrong by 1e-6 Pa·s, which is 5 %. For saturated air of 180926.155 Pa
        // with a viscosity of 1.916063e-5 Pa·s it returns 347.741 K; the correct temperature is 347.308 K.
        const double Pressure = 180_926.15494372117;
        HumidAirState known = HumidAirState.At(Pressure, DryBulbTemperature, 320.920051, RelativeHumidity, 1);

        HumidAirState found = HumidAirState.At(Pressure, RelativeHumidity, 1, property, known[property]);

        AssertAreClose(known[property], found[property], 1e-10);
    }

    [TestMethod]
    [DataRow(400)]
    [DataRow(580)]
    public void Defect_06_10_the_search_for_dry_air_ends(double temperature)
    {
        // From the temperature and entropy of warm dry air, the search of the original for W runs forever.
        double entropy = HumidAirState.At(Atmosphere, DryBulbTemperature, temperature, HumidityRatio, 0).EntropyPerDryAir;

        HumidAirState air = HumidAirState.At(Atmosphere, DryBulbTemperature, temperature, EntropyPerDryAir, entropy);

        Assert.AreEqual(0, air.HumidityRatio, 1e-12);
    }

    [TestMethod]
    [DataRow(0.09878742117212846, EnthalpyPerDryAir, -259152.16047222016, 5946248.867587438)]
    [DataRow(0.05903312078277034, IsobaricHeatCapacityPerDryAir, 19851.571258518896, 4260565.82417487)]
    public void Air_next_to_the_coldest_possible_gas_is_found(
        double humidity, HumidAirProperty property, double value, double pressure)
    {
        // Between 130 K and about 140 K there is no gas of this pressure, and the properties change very quickly above.
        HumidAirState air = HumidAirState.At(pressure, RelativeHumidity, humidity, property, value);

        AssertAreClose(value, air[property], 1e-8);
        Assert.IsTrue(air.DryBulbTemperature is > 130 and < 145);
    }

    [TestMethod]
    [DataRow(4061808.4349164534)]
    [DataRow(2e6)]
    public void Cold_saturated_air_is_found_from_its_humidity_ratio(double pressure)
    {
        // The temperature is the dew point, which is the very end of the range.
        HumidAirState known = HumidAirState.At(pressure, DryBulbTemperature, 134, RelativeHumidity, 1);

        HumidAirState found = HumidAirState.At(
            pressure, HumidityRatio, known.HumidityRatio, EnthalpyPerDryAir, known.EnthalpyPerDryAir);

        Assert.AreEqual(134, found.DryBulbTemperature, 1e-7);
    }

    private static void AssertHasWetBulb(HumidAirState air)
    {
        // The air and water that evaporates at the wet-bulb temperature become saturated air of the same enthalpy.
        double wetBulb = air.WetBulbTemperature;
        HumidAirState saturated = HumidAirState.At(air.Pressure, DryBulbTemperature, wetBulb, RelativeHumidity, 1);
        double enthalpyOfWater = wetBulb > 273.16
            ? Fluid.LoadPure("Water").StateAt(Property.Temperature, wetBulb, Property.Pressure, air.Pressure).MassEnthalpy
            : IceState.At(wetBulb, air.Pressure).MassEnthalpy;

        AssertAreClose(
            saturated.EnthalpyPerDryAir,
            air.EnthalpyPerDryAir + (saturated.HumidityRatio - air.HumidityRatio) * enthalpyOfWater, 1e-9);
    }
}
