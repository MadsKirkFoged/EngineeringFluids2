using CoolPropSharp.Numerics;

namespace CoolPropSharp.Water97;

/// <summary>The borders between regions and subregions that are short polynomials.</summary>
/// <remarks>The publications count in MPa, kJ/kg and kJ/(kg·K). Arguments and results are in SI units here.</remarks>
internal static class RegionBoundaries
{
    /// <summary>Up to this pressure in Pa, region 2 consists of subregion 2a alone.</summary>
    public const double MaximumPressureOf2a = 4e6;

    /// <summary>Above this pressure in Pa, there is a subregion 2c next to 2b.</summary>
    public const double MinimumPressureOf2c = 6.54670e6;

    /// <summary>The entropy between subregions 2b and 2c in J/(kg·K).</summary>
    public const double EntropyBetween2bAnd2c = 5850;

    /// <summary>The pressure in Pa between regions 2 and 3, from IAPWS R7-97(2012), equation 5 and table 1.</summary>
    public static double PressureBetween2And3(double temperature) =>
        1e6 * Polynomial.At(temperature, 348.05185628969, -1.1671859879975, 1.0192970039326e-3);

    /// <summary>
    /// The temperature in K between regions 2 and 3, from IAPWS R7-97(2012), equation 6 and table 1.
    /// </summary>
    public static double TemperatureBetween2And3(double pressure) =>
        572.54459862746 + Math.Sqrt((pressure / 1e6 - 13.918839778870) / 1.0192970039326e-3);

    /// <summary>
    /// The enthalpy in J/kg between subregions 2b and 2c, from IAPWS R7-97(2012), equation 21 and table 19.
    /// </summary>
    public static double EnthalpyBetween2bAnd2c(double pressure) =>
        1e3 * (2652.6571908428 + Math.Sqrt((pressure / 1e6 - 4.5257578905948) / 1.2809002730136e-4));

    /// <summary>The enthalpy in J/kg between subregions 3a and 3b, from IAPWS SR3-03(2014), equation 1.</summary>
    public static double EnthalpyBetween3aAnd3b(double pressure) => 1e3 * Polynomial.At(
        pressure / 1e6, 2014.64004206875, 3.74696550136983, -2.19921901054187e-2, 8.7513168600995e-5);

    /// <summary>The enthalpy in J/kg between subregions 2a and 2b, from IAPWS SR2-01(2014), equation 2.</summary>
    public static double EnthalpyBetween2aAnd2b(double entropy) => 1e3 * Polynomial.At(
        entropy / 1e3, -3498.98083432139, 2575.60716905876, -421.073558227969, 27.6349063799944);
}
