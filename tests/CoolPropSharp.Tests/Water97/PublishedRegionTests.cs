using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>
/// The check tables of IAPWS R7-97(2012) for the equations of the five regions. The numbers were taken from IF97.h, a
/// part of CoolProp 8.1.0 that quotes these tables.
/// </summary>
[TestClass]
public class PublishedRegionTests
{
    /// <summary>One unit of the ninth digit, the last one that is printed.</summary>
    private const double PrintedDigits = 1e-8;

    /// <summary>
    /// Tables 5, 15 and 42 for regions 1, 2 and 5. Pressure in MPa, energies in kJ/kg.
    /// </summary>
    [TestMethod]
    [DataRow(300, 3, 0.00100215168, 115.331273, 112.324818, 0.392294792, 4.17301218, 1507.73921)]
    [DataRow(300, 80, 0.000971180894, 184.142828, 106.448356, 0.368563852, 4.01008987, 1634.69054)]
    [DataRow(500, 3, 0.001202418, 975.542239, 971.934985, 2.58041912, 4.65580682, 1240.71337)]
    [DataRow(300, 0.0035, 39.4913866, 2549.91145, 2411.6916, 8.52238967, 1.91300162, 427.920172)]
    [DataRow(700, 0.0035, 92.3015898, 3335.68375, 3012.62819, 10.1749996, 2.08141274, 644.289068)]
    [DataRow(700, 30, 0.00542946619, 2631.49474, 2468.61076, 5.17540298, 10.3505092, 480.386523)]
    [DataRow(1500, 0.5, 1.3845509, 5219.76855, 4527.4931, 9.65408875, 2.61609445, 917.06869)]
    [DataRow(1500, 30, 0.0230761299, 5167.23514, 4474.95124, 7.72970133, 2.72724317, 928.548002)]
    [DataRow(2000, 30, 0.0311385219, 6571.22604, 5637.07038, 8.53640523, 2.88569882, 1067.36948)]
    public void Properties_agree_with_the_published_check_values(
        double temperature,
        double pressure,
        double volume,
        double enthalpy,
        double internalEnergy,
        double entropy,
        double cp,
        double speedOfSound)
    {
        Water97State water = new Water97Model().StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure * 1e6);

        AssertAreClose(1 / volume, water[Property.MassDensity], PrintedDigits, "rho");
        AssertAreClose(enthalpy * 1e3, water[Property.MassEnthalpy], PrintedDigits, "h");
        AssertAreClose(internalEnergy * 1e3, water[Property.MassInternalEnergy], PrintedDigits, "u");
        AssertAreClose(entropy * 1e3, water[Property.MassEntropy], PrintedDigits, "s");
        AssertAreClose(cp * 1e3, water[Property.MassIsobaricHeatCapacity], PrintedDigits, "cp");
        AssertAreClose(speedOfSound, water[Property.SpeedOfSound], PrintedDigits, "w");
    }

    /// <summary>Table 33 for region 3, whose equation depends on density. Pressure in MPa, energies in kJ/kg.</summary>
    [TestMethod]
    [DataRow(650, 500, 25.5837018, 1863.43019, 1812.26279, 4.05427273, 13.8935717, 502.005554)]
    [DataRow(650, 200, 22.2930643, 2375.12401, 2263.65868, 4.85438792, 44.6579342, 383.444594)]
    [DataRow(750, 500, 78.3095639, 2258.68845, 2102.06932, 4.46971906, 6.34165359, 760.696041)]
    public void Properties_near_the_critical_point_agree_with_the_published_check_values(
        double temperature,
        double density,
        double pressure,
        double enthalpy,
        double internalEnergy,
        double entropy,
        double cp,
        double speedOfSound)
    {
        UniformWater water = NearCriticalEquation.AtDensity(temperature, density);

        AssertAreClose(pressure * 1e6, water.Pressure, PrintedDigits, "p");
        AssertAreClose(enthalpy * 1e3, water.Enthalpy, PrintedDigits, "h");
        AssertAreClose(internalEnergy * 1e3, water.InternalEnergy, PrintedDigits, "u");
        AssertAreClose(entropy * 1e3, water.Entropy, PrintedDigits, "s");
        AssertAreClose(cp * 1e3, water.IsobaricHeatCapacity, PrintedDigits, "cp");
        AssertAreClose(speedOfSound, water.SpeedOfSound, PrintedDigits, "w");
    }

    /// <summary>Table 35, in MPa.</summary>
    [TestMethod]
    [DataRow(300, 0.353658941e-2)]
    [DataRow(500, 0.263889776e1)]
    [DataRow(600, 0.123443146e2)]
    public void The_vapour_pressure_agrees_with_the_published_check_values(double temperature, double pressure) =>
        AssertAreClose(pressure * 1e6, SaturationLine.PressureAt(temperature), PrintedDigits);

    /// <summary>Table 36, in MPa and K.</summary>
    [TestMethod]
    [DataRow(0.1, 372.755919)]
    [DataRow(1, 453.035632)]
    [DataRow(10, 584.149488)]
    public void The_boiling_temperature_agrees_with_the_published_check_values(double pressure, double temperature) =>
        AssertAreClose(temperature, SaturationLine.TemperatureAt(pressure * 1e6), PrintedDigits);

    /// <summary>The point on the boundary that R7-97(2012) gives below its equation 5.</summary>
    [TestMethod]
    public void The_boundary_between_regions_2_and_3_passes_through_the_published_point()
    {
        AssertAreClose(16.5291643e6, RegionBoundaries.PressureBetween2And3(623.15), PrintedDigits);
        AssertAreClose(623.15, RegionBoundaries.TemperatureBetween2And3(16.5291643e6), PrintedDigits);
    }
}
