using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>Laws of thermodynamics and round trips, which need no published numbers.</summary>
[TestClass]
public class ConsistencyTests
{
    /// <summary>
    /// In K. The published equations for the temperature agree with the equations of the regions within 25 mK. For
    /// enthalpy with entropy the error of the pressure comes on top.
    /// </summary>
    private const double ErrorOfTemperature = 0.032;

    private static readonly Water97Model s_water = new();

    [TestMethod]
    [DataRow(300, 5e6, DisplayName = "region 1")]
    [DataRow(600, 80e6, DisplayName = "region 1 at high pressure")]
    [DataRow(300, 2000, DisplayName = "region 2")]
    [DataRow(1000, 60e6, DisplayName = "region 2 at high pressure")]
    [DataRow(660, 30e6, DisplayName = "region 3")]
    [DataRow(645, 21e6, DisplayName = "region 3, vapour")]
    [DataRow(1800, 20e6, DisplayName = "region 5")]
    public void The_properties_are_derivatives_of_each_other(double temperature, double pressure)
    {
        double dT = 1e-5 * temperature;
        double dp = 1e-5 * pressure;
        UniformWater water = IndustrialFormulation.At(temperature, pressure);
        double SlopeOverTemperature(Func<UniformWater, double> property) =>
            (property(IndustrialFormulation.At(temperature + dT, pressure))
                - property(IndustrialFormulation.At(temperature - dT, pressure))) / (2 * dT);
        double SlopeOverPressure(Func<UniformWater, double> property) =>
            (property(IndustrialFormulation.At(temperature, pressure + dp))
                - property(IndustrialFormulation.At(temperature, pressure - dp))) / (2 * dp);

        double volume = 1 / water.Density;
        double expansion = SlopeOverTemperature(w => 1 / w.Density);
        double compression = SlopeOverPressure(w => 1 / w.Density);
        double cp = SlopeOverTemperature(w => w.Enthalpy);
        double cv = cp + temperature * expansion * expansion / compression;

        const double Tolerance = 1e-4;
        AssertAreClose(cp, water.IsobaricHeatCapacity, Tolerance, "cp");
        AssertAreClose(cp, temperature * SlopeOverTemperature(w => w.Entropy), Tolerance, "T ds/dT");
        AssertAreClose(cv, water.IsochoricHeatCapacity, 10 * Tolerance, "cv");
        AssertAreClose(-compression / volume, water.IsothermalCompressibility, Tolerance, "compressibility");
        AssertAreClose(-expansion, SlopeOverPressure(w => w.Entropy), Tolerance, "ds/dp");
        AssertAreClose(volume * Math.Sqrt(-cp / cv / compression), water.SpeedOfSound, 10 * Tolerance, "w");
        AssertAreClose(water.Enthalpy - pressure * volume, water.InternalEnergy, 1e-12, "u");
    }

    [TestMethod]
    [DataRow(280)]
    [DataRow(450)]
    [DataRow(620)]
    [DataRow(630)]
    [DataRow(646)]
    public void Liquid_and_vapour_in_equilibrium_have_the_same_Gibbs_energy(double temperature)
    {
        double pressure = SaturationLine.PressureAt(temperature);
        UniformWater liquid = IndustrialFormulation.SaturatedAt(pressure, Side.Liquid);
        UniformWater vapour = IndustrialFormulation.SaturatedAt(pressure, Side.Vapour);

        double difference = vapour.Enthalpy - liquid.Enthalpy - temperature * (vapour.Entropy - liquid.Entropy);
        Assert.AreEqual(0, difference / (WaterConstants.GasConstant * temperature), 3e-4);
    }

    [TestMethod]
    public void The_two_directions_of_the_saturation_line_agree()
    {
        for (double temperature = 273.15; temperature < 647.096; temperature += 0.77)
        {
            AssertAreClose(
                temperature, SaturationLine.TemperatureAt(SaturationLine.PressureAt(temperature)), 1e-11);
        }
    }

    [TestMethod]
    public void A_single_phase_is_found_again_from_every_pair_of_inputs()
    {
        foreach ((double temperature, double pressure) in SinglePhases())
        {
            Water97State state = s_water.StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
            double h = state[Property.MassEnthalpy];
            double s = state[Property.MassEntropy];

            string condition = $"{temperature} K, {pressure} Pa";
            AssertIsSame(state, s_water.StateAt(Property.Pressure, pressure, Property.MassEnthalpy, h), condition);
            AssertIsSame(state, s_water.StateAt(Property.Pressure, pressure, Property.MassEntropy, s), condition);
            AssertIsSame(state, s_water.StateAt(Property.MassEnthalpy, h, Property.MassEntropy, s), condition);
        }
    }

    [TestMethod]
    public void A_mixture_is_found_again_from_every_pair_of_inputs()
    {
        for (double temperature = 273.5; temperature < 646.5; temperature += 6.3)
        {
            for (double quality = 0.01; quality < 1; quality += 0.049)
            {
                Water97State state = s_water.StateAt(
                    Property.Temperature, temperature, Property.MassQuality, quality);
                double p = state.Pressure;
                double h = state[Property.MassEnthalpy];
                double s = state[Property.MassEntropy];

                string condition = $"{temperature} K, quality {quality}";
                Water97State fromEnthalpy = s_water.StateAt(Property.Pressure, p, Property.MassEnthalpy, h);
                Water97State fromEntropy = s_water.StateAt(Property.Pressure, p, Property.MassEntropy, s);
                Water97State fromBoth = s_water.StateAt(Property.MassEnthalpy, h, Property.MassEntropy, s);
                Assert.AreEqual(quality, fromEnthalpy.VapourQuality!.Value, 1e-9, condition);
                Assert.AreEqual(quality, fromEntropy.VapourQuality!.Value, 1e-9, condition);
                Assert.AreEqual(quality, fromBoth.VapourQuality!.Value, 1e-5, condition);
                Assert.AreEqual(temperature, fromBoth.Temperature, 1e-3, condition);
            }
        }
    }

    /// <summary>States in regions 1, 2 and 3, also at the ends of the range.</summary>
    private static IEnumerable<(double Temperature, double Pressure)> SinglePhases()
    {
        const double Steps = 60;
        for (int i = 0; i <= Steps; i++)
        {
            double temperature = 273.15 + 800 * i / Steps;
            for (int j = 0; j <= Steps; j++)
            {
                yield return (temperature, 612 * Math.Pow(100e6 / 612, j / Steps));
            }
        }
    }

    /// <summary>
    /// Compares temperature, pressure and phase. The density follows from them, except next to the critical point.
    /// </summary>
    private static void AssertIsSame(Water97State expected, Water97State actual, string condition)
    {
        Assert.AreEqual(expected.Temperature, actual.Temperature, ErrorOfTemperature, condition);
        AssertAreClose(expected.Pressure, actual.Pressure, 0.04, condition);
        AssertAreClose(expected.MolarDensity, actual.MolarDensity, 0.01, condition);
        Assert.AreEqual(expected.Phase, actual.Phase, condition);
    }
}
