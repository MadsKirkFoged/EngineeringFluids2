using CoolPropSharp.HumidAir;
using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>
/// The tables of ASHRAE RP-1485. The numbers were taken from the unit tests of CoolProp 8.1.0 (src/HumidAirProp.cpp),
/// which name the tables. The report itself was not at hand.
/// </summary>
[TestClass]
public class PublishedHumidAirTests
{
    private const double ZeroCelsius = 273.15;

    /// <summary>The tables of virial coefficients have four or five digits.</summary>
    private const double TableDigits = 1e-3;

    [TestMethod]
    [DataRow(-60, -33.065, -11174, -68.306)]
    [DataRow(0, -13.562, -2025.6, -38.074)]
    [DataRow(200, 11.905, -200.52, -2.0472)]
    [DataRow(350, 18.949, -89.888, 7.5200)]
    public void Second_virial_coefficients_agree_with_table_A2(
        double celsius, double air, double water, double airWater)
    {
        const double CubicCentimetre = 1e-6;
        Conditions conditions = At(celsius, 101_325);

        AssertAreClose(air * CubicCentimetre, conditions.Air.SecondVirial.Value, TableDigits);
        AssertAreClose(water * CubicCentimetre, conditions.Water.SecondVirial.Value, TableDigits);
        AssertAreClose(airWater * CubicCentimetre, conditions.CrossVirials.AirWater.Value, TableDigits);
    }

    [TestMethod]
    [DataRow(-60, 2177.9, 1027.3, -1_821_432)]
    [DataRow(0, 1893.1, 861.02, -224_234)]
    [DataRow(200, 1551.2, 627.15, -8436.5)]
    [DataRow(350, 1464.7, 583.79, -2486.9)]
    public void Third_virial_coefficients_agree_with_table_A2(
        double celsius, double air, double airAirWater, double airWaterWater)
    {
        const double CubicCentimetreSquared = 1e-12;
        Conditions conditions = At(celsius, 101_325);

        AssertAreClose(air * CubicCentimetreSquared, conditions.Air.ThirdVirial.Value, TableDigits);
        AssertAreClose(airAirWater * CubicCentimetreSquared, conditions.CrossVirials.AirAirWater.Value, TableDigits);
        AssertAreClose(airWaterWater * CubicCentimetreSquared, conditions.CrossVirials.AirWaterWater.Value, TableDigits);
    }

    [TestMethod]
    [DataRow(-60, 101_325, 1.00708)]
    [DataRow(80, 101_325, 1.00573)]
    [DataRow(-60, 1e7, 2.23918)]
    [DataRow(300, 1e7, 1.04804)]
    public void Enhancement_factors_agree_with_table_A3(double celsius, double pressure, double expected) =>
        AssertAreClose(expected, EnhancementFactor.At(At(celsius, pressure)), TableDigits);

    [TestMethod]
    [DataRow(-60, 101_325, 0.10771e-9, 1e-3)]
    [DataRow(-60, 1e7, 0.10701e-9, 1e-3)]
    [DataRow(80, 101_325, 0.46009e-9, 5e-3)]
    [DataRow(300, 1e7, 3.05896e-9, 1e-3)]
    public void The_compressibility_of_condensed_water_agrees_with_table_A5(
        double celsius, double pressure, double expected, double tolerance)
    {
        CondensedPhase phase = HumidAirEquations.Shared.CondensedWater.PhaseAt(celsius + ZeroCelsius, pressure);

        AssertAreClose(expected, phase.Compressibility, tolerance);
    }

    [TestMethod]
    [DataRow(0.010001, 0.22600e-9)]
    [DataRow(300, 0.58389e-9)]
    public void The_solubility_of_air_in_water_agrees_with_table_A6(double celsius, double expected)
    {
        double temperature = celsius + ZeroCelsius;
        double saturationPressure = SaturationLine.PressureAt(temperature);

        AssertAreClose(expected, AirSolubility.At(temperature, saturationPressure), TableDigits);
    }

    [TestMethod]
    [DataRow(101_325, 0.0, 45.07, 1.341, 202_520, 555.8, DisplayName = "table A.11, dry")]
    [DataRow(101_325, 0.5, 81.12, 2.416, 1_641_400, 4829.5, DisplayName = "table A.11, wet")]
    [DataRow(101_325, 1.0, 88.15, 3.489, 3_079_550, 8889.0, DisplayName = "table A.11, very wet")]
    [DataRow(1e6, 0.5, 148.49, 0.243, 1_630_140, 3630.2, DisplayName = "table A.12, wet")]
    [DataRow(1e6, 1.0, 159.92, 0.347, 3_050_210, 7141.3, DisplayName = "table A.12, very wet")]
    [DataRow(1e7, 0.1, 188.92, 0.016, 473_920, -90.1, DisplayName = "table A.15")]
    public void Humid_air_of_200_degrees_agrees_with_the_tables(
        double pressure, double humidityRatio, double wetBulb, double volume, double enthalpy, double entropy)
    {
        HumidAirState air = HumidAirState.At(
            pressure,
            HumidAirProperty.DryBulbTemperature, 200 + ZeroCelsius,
            HumidAirProperty.HumidityRatio, humidityRatio);

        Assert.AreEqual(wetBulb + ZeroCelsius, air.WetBulbTemperature, 0.02);
        Assert.AreEqual(volume, air.VolumePerDryAir, 0.0006);
        AssertAreClose(enthalpy, air.EnthalpyPerDryAir, 1e-4);
        Assert.AreEqual(entropy, air.EntropyPerDryAir, 0.2);
    }

    [TestMethod]
    public void Hot_humid_air_of_high_pressure_has_the_relative_humidity_of_table_A15()
    {
        HumidAirState air = HumidAirState.At(
            1e7, HumidAirProperty.DryBulbTemperature, 473.15, HumidAirProperty.HumidityRatio, 0.1);

        AssertAreClose(0.734594, air.RelativeHumidity, 1e-3);
    }

    private static Conditions At(double celsius, double pressure) =>
        HumidAirEquations.Shared.At(celsius + ZeroCelsius, pressure);
}
