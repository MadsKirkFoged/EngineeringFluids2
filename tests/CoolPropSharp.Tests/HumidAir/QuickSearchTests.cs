using CoolPropSharp.HumidAir;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>
/// Tests that the searches with a good start find the same as the thorough ones, and that they leave the decision to them where a
/// second solution is possible.
/// </summary>
[TestClass]
public class QuickSearchTests
{
    private const double Atmosphere = 101_325;

    private static readonly HumidAirEquations s_equations = HumidAirEquations.Shared;

    /// <summary>States that the quick searches have to find.</summary>
    private static IEnumerable<object[]> States =>
        from pressure in new[] { 50.0, 1e4, Atmosphere, 1e6 }
        from temperature in new[] { 160.0, 220, 262, 295, 330, 420, 600 }
        from relativeHumidity in new[] { 1e-6, 0.02, 0.5, 0.97 }
        where temperature < s_equations.CondensedWater.SaturationTemperatureAt(pressure) - 6
        select new object[] { temperature, pressure, relativeHumidity };

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Both_searches_give_the_same_dew_point(double temperature, double pressure, double relativeHumidity)
    {
        double fraction = AirOf(temperature, pressure, relativeHumidity).WaterFraction;

        if (DewPoint.FindNearEstimate(s_equations, pressure, fraction) is { } found)
        {
            Assert.AreEqual(DewPoint.SearchBetweenLimits(s_equations, pressure, fraction), found, 3e-8);
        }
        else
        {
            Assert.ThrowsException<OutOfRangeException>(
                () => DewPoint.SearchBetweenLimits(s_equations, pressure, fraction));
        }
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Both_searches_give_the_same_wet_bulb_temperature(double temperature, double pressure, double relativeHumidity)
    {
        MoistAir air = AirOf(temperature, pressure, relativeHumidity);

        double found = WetBulb.FindNearEstimate(air)!.Value;

        Assert.AreEqual(WetBulb.SearchAsInOriginal(air), found, 3e-8);
    }

    [TestMethod]
    [DynamicData(nameof(States))]
    public void Air_is_found_from_its_enthalpy_or_wet_bulb_temperature(
        double temperature, double pressure, double relativeHumidity)
    {
        MoistAir air = AirOf(temperature, pressure, relativeHumidity);
        var finder = new QuickStateFinder(s_equations, pressure);
        foreach (HumidAirProperty property in new[] { HumidAirProperty.EnthalpyPerDryAir, HumidAirProperty.WetBulbTemperature })
        {
            var wanted = new KnownValue(property, air[property]);

            Assert.AreEqual(temperature, finder.WithWater(() => air.WaterFraction, wanted)!.Temperature, 1e-7);
            Assert.AreEqual(temperature, finder.WithRelativeHumidity(relativeHumidity, wanted)!.Temperature, 1e-7);
            if (air.HumidityRatio > 1e-6)
            {
                MoistAir found = finder.AtTemperature(air.Conditions, wanted)!;
                Assert.AreEqual(1, found.HumidityRatio / air.HumidityRatio, 1e-5);
            }
        }
    }

    /// <summary>
    /// At these pressures the start is not always good enough. Then a quick search may give up, but it must not find anything else.
    /// </summary>
    [TestMethod]
    [DataRow(3e6)]
    [DataRow(1e7)]
    public void At_high_pressure_a_quick_search_is_right_or_finds_nothing(double pressure)
    {
        var finder = new QuickStateFinder(s_equations, pressure);
        foreach (double temperature in new[] { 160.0, 220, 262, 295, 330, 420 })
        {
            foreach (double relativeHumidity in new[] { 1e-6, 0.02, 0.5, 0.97 })
            {
                MoistAir air = AirOf(temperature, pressure, relativeHumidity);
                double bulb = WetBulb.SearchAsInOriginal(air);
                var enthalpy = new KnownValue(HumidAirProperty.EnthalpyPerDryAir, air.EnthalpyPerDryAir);

                Assert.AreEqual(bulb, WetBulb.FindNearEstimate(air) ?? bulb, 3e-8);
                Assert.AreEqual(
                    temperature, finder.WithWater(() => air.WaterFraction, enthalpy)?.Temperature ?? temperature, 1e-7);
                Assert.AreEqual(
                    temperature, finder.WithRelativeHumidity(relativeHumidity, enthalpy)?.Temperature ?? temperature, 1e-7);
            }
        }
    }

    /// <summary>
    /// With this enthalpy and water content the air is supersaturated. The original returns it, so the quick search must not
    /// say that there is no such air.
    /// </summary>
    [TestMethod]
    public void Supersaturated_air_is_left_to_the_thorough_search()
    {
        const double Fraction = 0.03;
        var air = new MoistAir(s_equations.At(290, Atmosphere), Fraction);
        var enthalpy = new KnownValue(HumidAirProperty.EnthalpyPerDryAir, air.EnthalpyPerDryAir);
        var finder = new QuickStateFinder(s_equations, Atmosphere);

        Assert.IsTrue(air.IsSupersaturated);
        Assert.IsNull(finder.WithWater(() => Fraction, enthalpy));
        Assert.IsNull(finder.AtTemperature(air.Conditions, enthalpy));
    }

    /// <summary>A bulb with ice and one with liquid water can both be in equilibrium with the same air.</summary>
    [TestMethod]
    public void Two_wet_bulb_temperatures_are_left_to_the_thorough_search()
    {
        const double Melting = HumidAirConstants.TriplePointTemperature;
        double liquid = Math.BitIncrement(Melting);

        // The surplus is negative with ice at the triple point and positive with liquid water of the same temperature.
        MoistAir air = Enumerable.Range(0, 400)
            .Select(i => new MoistAir(s_equations.At(274 + 0.01 * i, Atmosphere), 0.0055))
            .First(candidate => SurplusAt(Melting, candidate) < -10 && SurplusAt(liquid, candidate) > 10);

        Assert.IsNull(WetBulb.FindNearEstimate(air));
        Assert.IsFalse(WetBulb.IsCertainlyThatOf(air, Melting - 0.1));
        Assert.IsFalse(WetBulb.IsCertainlyThatOf(air, Melting + 0.1));
        Assert.AreEqual(0, SurplusAt(WetBulb.TemperatureOf(air), air), 1e-2);
    }

    [TestMethod]
    public void The_dew_point_next_to_melting_ice_is_left_to_the_thorough_search()
    {
        const double Pressure = 1e7;
        const double Temperature = 273.4;
        double fraction = s_equations.At(Temperature, Pressure).SaturatedWaterFraction;

        Assert.IsNull(DewPoint.FindNearEstimate(s_equations, Pressure, fraction));
        Assert.AreEqual(Temperature, DewPoint.TemperatureAt(s_equations, Pressure, fraction), 1e-8);
    }

    /// <summary>For some of these the search starts with liquid water, while the dew point is that of ice.</summary>
    [TestMethod]
    [DataRow(273.1, 1e6)]
    [DataRow(273.05, 101_325.0)]
    [DataRow(273.17, 101_325.0)]
    [DataRow(272.0, 1e7)]
    [DataRow(273.159873878519, 743.8747594119807)] // The error was 1.5e-5 K.
    public void The_step_at_melting_ice_does_not_spoil_a_dew_point_beside_it(double temperature, double pressure)
    {
        double fraction = s_equations.At(temperature, pressure).SaturatedWaterFraction;

        Assert.AreEqual(temperature, DewPoint.FindNearEstimate(s_equations, pressure, fraction)!.Value, 1e-8);
    }

    [TestMethod]
    [DataRow(0.001)]
    [DataRow(10.0)]
    [DataRow(300.0)]
    [DataRow(611.0)]
    public void The_temperature_of_ice_belongs_to_its_vapour_pressure(double pressure)
    {
        double temperature = s_equations.CondensedWater.SaturationTemperatureAt(pressure);

        Assert.AreEqual(pressure, IceState.SublimationPressureAt(temperature), 1e-12 * pressure);
    }

    private static MoistAir AirOf(double temperature, double pressure, double relativeHumidity)
    {
        Conditions conditions = s_equations.At(temperature, pressure);
        return new MoistAir(conditions, relativeHumidity * conditions.SaturatedWaterFraction);
    }

    private static double SurplusAt(double bulb, MoistAir air) =>
        new WetBulb(s_equations.At(bulb, air.Pressure)).SurplusOf(air);


    /// <summary>
    /// At 20 MPa, cold air can have two dew points. The quick search once returned the warmer one, and the state between them was
    /// refused.
    /// </summary>
    [TestMethod]
    public void Quick_searches_leave_high_pressures_to_the_thorough_ones()
    {
        const double Pressure = 2e7;
        MoistAir air = AirOf(134, Pressure, 0.7);

        Assert.IsNull(DewPoint.FindNearEstimate(s_equations, Pressure, air.WaterFraction));
        Assert.IsNull(WetBulb.FindNearEstimate(air));
        var wanted = new KnownValue(HumidAirProperty.EnthalpyPerDryAir, air.EnthalpyPerDryAir);
        Assert.IsNull(new QuickStateFinder(s_equations, Pressure).WithWater(() => air.WaterFraction, wanted));
    }
}
