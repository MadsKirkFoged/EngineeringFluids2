using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>
/// Tests that one of several temperatures or humidity ratios with the same property is chosen as in the original. The
/// expected values were calculated with the original.
/// </summary>
[TestClass]
public class SeveralSolutionsTests
{
    /// <summary>
    /// The conductivity of saturated air has a maximum. The original searches up to 1 K below the boiling point of
    /// liquid water, which is lower than that of ice at such a pressure. The other solution, 258.145 K, is above.
    /// </summary>
    [TestMethod]
    public void The_range_of_saturated_air_ends_below_the_boiling_point_of_liquid_water()
    {
        const double Pressure = 204.03697380129648;
        const double Conductivity = 0.017179448892478223;

        double temperature = CoolProp.HAPropsSI("T", "R", 1, "K", Conductivity, "P", Pressure);

        Assert.AreEqual(185.04010560926676, temperature, 1e-6);
        Assert.AreEqual(
            Conductivity, CoolProp.HAPropsSI("K", "T", temperature, "R", 1, "P", Pressure), 1e-9 * Conductivity);
    }

    /// <summary>
    /// For dry air the original searches from 135 to 1000 K. Air counts as dry up to a humidity ratio of 1e-10, not up
    /// to a mole fraction of 1e-10. The other solution is 188.995 K.
    /// </summary>
    [TestMethod]
    public void The_humidity_ratio_tells_whether_air_is_searched_as_dry_air()
    {
        const double Pressure = 2915384.8222124465;
        const double HumidityRatio = 8.607515029894524E-11;
        const double HeatCapacity = 745.3869107861435;

        double temperature = CoolProp.HAPropsSI("T", "W", HumidityRatio, "CV", HeatCapacity, "P", Pressure);

        Assert.AreEqual(503.4471674617388, temperature, 1e-4);
        Assert.AreEqual(
            HeatCapacity,
            CoolProp.HAPropsSI("CV", "T", temperature, "W", HumidityRatio, "P", Pressure),
            1e-9 * HeatCapacity);
    }

    /// <summary>
    /// The speed of sound has a maximum at a humidity ratio of 0.349, only 0.020 m/s above the given value. The other
    /// solution is 0.3691. The two libraries differ by 6e-9 in the speed of sound, which moves the solution by 1.4e-6.
    /// </summary>
    [TestMethod]
    public void The_drier_air_is_taken_even_if_two_solutions_are_close_together()
    {
        const double Temperature = 483.2011094055902;
        const double Pressure = 5759473.823685757;
        const double SpeedOfSound = 463.7879486575463;

        double humidityRatio = CoolProp.HAPropsSI("W", "T", Temperature, "speed_of_sound", SpeedOfSound, "P", Pressure);

        Assert.AreEqual(0.3282530590497507, humidityRatio, 1e-5);
        Assert.AreEqual(
            SpeedOfSound,
            CoolProp.HAPropsSI("speed_of_sound", "T", Temperature, "W", humidityRatio, "P", Pressure),
            1e-9 * SpeedOfSound);
    }
}
