using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.HumidAirProperty;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>Laws that the properties of humid air must fulfil, whatever the numbers are.</summary>
[TestClass]
public class HumidAirStateTests
{
    private const double Atmosphere = 101_325;

    [TestMethod]
    [DataRow(250, Atmosphere, 3e-4)]
    [DataRow(300, Atmosphere, 0.01)]
    [DataRow(450, 1e6, 0.3)]
    [DataRow(280, 8e6, 1e-5)]
    public void Heat_capacities_are_slopes_of_enthalpy_and_internal_energy(
        double temperature, double pressure, double humidityRatio)
    {
        const double Step = 0.01;
        HumidAirState Air(double t, double p) => At(p, DryBulbTemperature, t, HumidityRatio, humidityRatio);
        HumidAirState air = Air(temperature, pressure);

        double enthalpySlope = (Air(temperature + Step, pressure).EnthalpyPerDryAir
            - Air(temperature - Step, pressure).EnthalpyPerDryAir) / (2 * Step);
        AssertAreClose(enthalpySlope, air.IsobaricHeatCapacityPerDryAir, 1e-7);

        // At constant volume: the pressure changes with the temperature so that the volume stays the same.
        const double PressureStep = 1e-5;
        double VolumeSlope(Func<double, HumidAirState> along, double step) =>
            (along(step).VolumePerDryAir - along(-step).VolumePerDryAir) / (2 * step);
        double volumePerTemperature = VolumeSlope(d => Air(temperature + d, pressure), Step);
        double volumePerPressure = VolumeSlope(d => Air(temperature, pressure + d), PressureStep * pressure);
        double pressurePerTemperature = -volumePerTemperature / volumePerPressure;
        double EnergyAt(double d) =>
            Air(temperature + d, pressure + d * pressurePerTemperature)[InternalEnergyPerDryAir];
        AssertAreClose(
            (EnergyAt(Step) - EnergyAt(-Step)) / (2 * Step), air[IsochoricHeatCapacityPerDryAir], 1e-6);
    }

    [TestMethod]
    [DataRow(300, Atmosphere, 0.01)]
    [DataRow(450, 1e6, 0.3)]
    public void The_speed_of_sound_follows_from_the_isentropic_exponent(
        double temperature, double pressure, double humidityRatio)
    {
        // a² = (dp/drho) at constant entropy, and the exponent is -(v/p)·(dp/dv) at constant entropy. With the slope at
        // constant temperature, (dp/dv) at constant entropy is cp/cv times as large.
        HumidAirState Air(double p) => At(p, DryBulbTemperature, temperature, HumidityRatio, humidityRatio);
        HumidAirState air = Air(pressure);
        double step = 1e-4 * pressure;
        double volumePerPressure =
            (Air(pressure + step)[VolumePerHumidAir] - Air(pressure - step)[VolumePerHumidAir]) / (2 * step);
        double volume = air[VolumePerHumidAir];
        double isentropicSlope =
            air[IsobaricHeatCapacityPerHumidAir] / air[IsochoricHeatCapacityPerHumidAir] / volumePerPressure;

        AssertAreClose(-isentropicSlope * volume / pressure, air[IsentropicExponent], 1e-7);
        AssertAreClose(Math.Sqrt(-isentropicSlope) * volume, air[SpeedOfSound], 1e-7);
    }

    [TestMethod]
    public void The_entropy_of_dry_air_fulfils_the_second_law()
    {
        // T·ds = dh - v·dp. For wet air this does not hold: see 06-BUG-1 in docs/DIFFERENCES.md.
        const double Temperature = 473.15;
        HumidAirState Air(double p) => At(p, DryBulbTemperature, Temperature, HumidityRatio, 0);
        double Slope(HumidAirProperty property) => (Air(1.0001e6)[property] - Air(0.9999e6)[property]) / 200;

        double volume = Slope(EnthalpyPerDryAir) - Temperature * Slope(EntropyPerDryAir);

        AssertAreClose(Air(1e6).VolumePerDryAir, volume, 1e-5);
    }

    [TestMethod]
    public void Amounts_per_kilogram_of_dry_air_and_of_humid_air_differ_by_the_water()
    {
        HumidAirState air = At(Atmosphere, DryBulbTemperature, 320, HumidityRatio, 0.05);

        (HumidAirProperty DryAir, HumidAirProperty HumidAir)[] pairs =
        [
            (VolumePerDryAir, VolumePerHumidAir),
            (EnthalpyPerDryAir, EnthalpyPerHumidAir),
            (InternalEnergyPerDryAir, InternalEnergyPerHumidAir),
            (EntropyPerDryAir, EntropyPerHumidAir),
            (IsobaricHeatCapacityPerDryAir, IsobaricHeatCapacityPerHumidAir),
            (IsochoricHeatCapacityPerDryAir, IsochoricHeatCapacityPerHumidAir),
        ];
        foreach ((HumidAirProperty perDryAir, HumidAirProperty perHumidAir) in pairs)
        {
            AssertAreClose(1.05 * air[perHumidAir], air[perDryAir], 1e-14, $"{perDryAir}");
        }
    }

    [TestMethod]
    public void Enthalpy_is_internal_energy_plus_pressure_times_volume()
    {
        HumidAirState air = At(Atmosphere, DryBulbTemperature, 320, HumidityRatio, 0.05);

        AssertAreClose(
            air[InternalEnergyPerDryAir] + Atmosphere * air.VolumePerDryAir, air.EnthalpyPerDryAir, 1e-14);
    }

    [TestMethod]
    [DataRow(250)]
    [DataRow(300)]
    [DataRow(360)]
    public void Saturated_air_has_only_one_temperature(double temperature)
    {
        HumidAirState air = At(Atmosphere, DryBulbTemperature, temperature, RelativeHumidity, 1);

        Assert.AreEqual(temperature, air.WetBulbTemperature, 1e-7);
        Assert.AreEqual(temperature, air.DewPointTemperature, 1e-7);
    }

    [TestMethod]
    public void The_wet_bulb_lies_between_dew_point_and_dry_bulb()
    {
        HumidAirState air = At(Atmosphere, DryBulbTemperature, 300, RelativeHumidity, 0.5);

        Assert.IsTrue(air.DewPointTemperature < air.WetBulbTemperature);
        Assert.IsTrue(air.WetBulbTemperature < air.DryBulbTemperature);
    }

    [TestMethod]
    public void Water_content_can_be_expressed_in_three_ways()
    {
        HumidAirState air = At(2e5, DryBulbTemperature, 300, WaterMoleFraction, 0.01);

        AssertAreClose(0.01, air.WaterMoleFraction, 1e-15);
        AssertAreClose(2000, air.WaterPartialPressure, 1e-15);
        AssertAreClose(0.621945 * 0.01 / 0.99, air.HumidityRatio, 1e-14);
    }

    [TestMethod]
    [DataRow(9.0)]
    [DataRow(1e7 + 1)]
    [DataRow(double.NaN)]
    public void A_pressure_outside_of_the_range_is_refused(double pressure) =>
        Assert.ThrowsException<OutOfRangeException>(
            () => At(pressure, DryBulbTemperature, 300, HumidityRatio, 0.01));

    [TestMethod]
    [DataRow(DryBulbTemperature, 129)]
    [DataRow(DryBulbTemperature, 624)]
    [DataRow(HumidityRatio, -1e-9)]
    [DataRow(HumidityRatio, 10.1)]
    [DataRow(RelativeHumidity, 1.01)]
    [DataRow(WaterMoleFraction, 0.95)]
    [DataRow(DewPointTemperature, 120)]
    [DataRow(EnthalpyPerDryAir, double.PositiveInfinity)]
    public void An_input_outside_of_the_range_is_refused(HumidAirProperty property, double value)
    {
        (HumidAirProperty, double) other = property == DryBulbTemperature ? (HumidityRatio, 0) : (DryBulbTemperature, 300);

        Assert.ThrowsException<OutOfRangeException>(() => At(Atmosphere, property, value, other.Item1, other.Item2));
    }

    [TestMethod]
    public void The_check_of_the_range_can_be_switched_off()
    {
        HumidAirState air = HumidAirState.At(
            Atmosphere, DryBulbTemperature, 700, HumidityRatio, 0.01, checkLimits: false);

        // Hot air of low pressure is nearly an ideal gas.
        Assert.AreEqual(1, air[CompressibilityFactor], 1e-3);
    }

    [TestMethod]
    [DataRow(-300, Atmosphere)]
    [DataRow(0, Atmosphere)]
    [DataRow(300, -1)]
    [DataRow(double.NaN, Atmosphere)]
    public void Impossible_conditions_are_refused_even_without_the_check_of_the_range(double temperature, double pressure) =>
        Assert.ThrowsException<OutOfRangeException>(() => HumidAirState.At(
            pressure, DryBulbTemperature, temperature, RelativeHumidity, 0.5, checkLimits: false).VolumePerDryAir);

    [TestMethod]
    [DataRow(EntropyPerDryAir, double.NegativeInfinity)]
    [DataRow(EnthalpyPerDryAir, double.NaN)]
    [DataRow(HumidityRatio, double.PositiveInfinity)]
    public void A_value_that_is_no_number_is_refused_even_without_the_check_of_the_range(
        HumidAirProperty property, double value) =>
        Assert.ThrowsException<OutOfRangeException>(
            () => At(Atmosphere, DryBulbTemperature, 300, property, value, check: false));

    [TestMethod]
    [DataRow(HumidityRatio, DewPointTemperature, DisplayName = "twice the water content")]
    [DataRow(EnthalpyPerDryAir, EntropyPerDryAir, DisplayName = "neither temperature nor humidity")]
    [DataRow(WetBulbTemperature, VolumePerDryAir, DisplayName = "wet bulb and volume")]
    [DataRow(DryBulbTemperature, DryBulbTemperature, DisplayName = "the same property twice")]
    [DataRow(Pressure, DryBulbTemperature, DisplayName = "the pressure twice")]
    public void Pairs_that_do_not_define_a_state_are_refused(HumidAirProperty first, HumidAirProperty second) =>
        Assert.ThrowsException<UnsupportedInputException>(() => At(Atmosphere, first, 0.5, second, 300, check: false));

    [TestMethod]
    public void Supersaturated_air_has_properties_but_no_relative_humidity()
    {
        HumidAirState fog = At(Atmosphere, DryBulbTemperature, 300, HumidityRatio, 0.03);

        Assert.IsTrue(fog.IsSupersaturated);
        Assert.IsTrue(fog.DewPointTemperature > 300);
        Assert.ThrowsException<OutOfRangeException>(() => fog.RelativeHumidity);
    }

    [TestMethod]
    public void Saturated_and_ordinary_air_are_not_supersaturated()
    {
        Assert.IsFalse(At(Atmosphere, DryBulbTemperature, 300, RelativeHumidity, 1).IsSupersaturated);
        Assert.IsFalse(At(Atmosphere, DryBulbTemperature, 300, HumidityRatio, 0).IsSupersaturated);
        Assert.IsFalse(At(Atmosphere, DryBulbTemperature, 400, HumidityRatio, 1).IsSupersaturated);
    }

    [TestMethod]
    public void Everyday_properties_have_members_of_their_own()
    {
        HumidAirState room = At(Atmosphere, DryBulbTemperature, 298.15, RelativeHumidity, 0.5);

        Assert.AreEqual(1 / room[VolumePerHumidAir], room.MassDensity);
        Assert.AreEqual(room[HumidAirProperty.SpeedOfSound], room.SpeedOfSound);
        Assert.AreEqual(room[HumidAirProperty.InternalEnergyPerDryAir], room.InternalEnergyPerDryAir);
        Assert.AreEqual("Humid air, 298.15 K, 101325 Pa, 0.009926 kg/kg", room.ToString());
    }

    private static HumidAirState At(
        double pressure, HumidAirProperty first, double value1, HumidAirProperty second, double value2,
        bool check = true) =>
        HumidAirState.At(pressure, first, value1, second, value2, check);
}
