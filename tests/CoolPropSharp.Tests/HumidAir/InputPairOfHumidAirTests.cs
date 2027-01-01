using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.HumidAirProperty;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>A state must have the properties it was asked for, for every pair of inputs that defines one.</summary>
[TestClass]
public class InputPairOfHumidAirTests
{
    /// <summary>
    /// One of these must be known. Two of them also define a state, unless both describe the water content.
    /// </summary>
    private static readonly HumidAirProperty[] s_main =
    [
        DryBulbTemperature, HumidityRatio, WaterMoleFraction, WaterPartialPressure, DewPointTemperature,
        RelativeHumidity,
    ];

    private static readonly HumidAirProperty[] s_waterContent =
        [HumidityRatio, WaterMoleFraction, WaterPartialPressure, DewPointTemperature];

    public static IEnumerable<object[]> Pairs =>
        from first in s_main
        from second in Enum.GetValues<HumidAirProperty>()
        where second != Pressure && first != second
        where !(s_waterContent.Contains(first) && s_waterContent.Contains(second))
        select new object[] { first, second };

    [TestMethod]
    [DynamicData(nameof(Pairs))]
    public void The_state_has_the_properties_it_was_asked_for(HumidAirProperty first, HumidAirProperty second)
    {
        (double Temperature, double Pressure, double RelativeHumidity)[] states =
        [
            (298.15, 101_325, 0.5),
            (255, 80_000, 0.8),
            (380, 3e5, 0.2),
            (215, 25_000, 0.3),
            (330, 5e6, 0.6),
            (450, 2e5, 0.05),
            (260, 300, 0.4),
        ];
        foreach ((double temperature, double pressure, double humidity) in states)
        {
            HumidAirState known = HumidAirState.At(
                pressure, DryBulbTemperature, temperature, RelativeHumidity, humidity);

            HumidAirState found = HumidAirState.At(pressure, first, known[first], second, known[second]);

            AssertHasValue(known[first], found, first);
            AssertHasValue(known[second], found, second);
        }
    }

    [TestMethod]
    [DataRow(EnthalpyPerDryAir)]
    [DataRow(EntropyPerDryAir)]
    [DataRow(VolumePerDryAir)]
    [DataRow(WetBulbTemperature)]
    public void Dry_air_is_found_from_a_property_that_changes_with_water(HumidAirProperty property)
    {
        // The solution lies at the very end of the range, where a rounding error must not matter.
        for (double temperature = 280; temperature < 400; temperature += 7.3)
        {
            HumidAirState dry = HumidAirState.At(101_325, DryBulbTemperature, temperature, HumidityRatio, 0);

            HumidAirState found = HumidAirState.At(
                101_325, DryBulbTemperature, temperature, property, dry[property]);

            Assert.AreEqual(0, found.HumidityRatio, 1e-11);
        }
    }

    [TestMethod]
    public void Two_states_with_the_same_value_do_not_hide_each_other()
    {
        // The heat capacity of dry air has a minimum near 250 K. The two temperatures lie close to it.
        HumidAirState known = HumidAirState.At(100_395, DryBulbTemperature, 253.5, HumidityRatio, 0);

        HumidAirState found = HumidAirState.At(
            100_395, HumidityRatio, 0, IsobaricHeatCapacityPerDryAir, known.IsobaricHeatCapacityPerDryAir);

        AssertHasValue(known.IsobaricHeatCapacityPerDryAir, found, IsobaricHeatCapacityPerDryAir);
    }

    [TestMethod]
    public void A_wet_bulb_temperature_with_ice_can_be_an_input()
    {
        HumidAirState air = HumidAirState.At(101_325, WetBulbTemperature, 268, RelativeHumidity, 0.5);

        Assert.AreEqual(268, air.WetBulbTemperature, 1e-7);
    }

    private static void AssertHasValue(double expected, HumidAirState state, HumidAirProperty property)
    {
        double size = property switch
        {
            EnthalpyPerDryAir or EnthalpyPerHumidAir or InternalEnergyPerDryAir or InternalEnergyPerHumidAir => 1e5,
            EntropyPerDryAir or EntropyPerHumidAir => 1e3,
            _ => Math.Abs(expected),
        };
        Assert.AreEqual(expected, state[property], 1e-9 * size, $"{property} at {state.Pressure} Pa");
    }
}
