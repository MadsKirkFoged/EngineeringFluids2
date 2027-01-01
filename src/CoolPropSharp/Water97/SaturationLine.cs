using System.Collections.Immutable;
using static System.Math;

namespace CoolPropSharp.Water97;

/// <summary>Region 4: the line on which liquid and vapour are in equilibrium.</summary>
/// <remarks>
/// IAPWS R7-97(2012), equations 29 to 31. One polynomial, quadratic in a transformed pressure as well as in a
/// transformed temperature, is solved for either of them. So both directions agree to the last digits.
/// </remarks>
internal static class SaturationLine
{
    /// <summary>In Pa.</summary>
    private const double ReferencePressure = 1e6;

    /// <summary>The coefficients n1 to n10 of the publication. Index 0 is not used.</summary>
    private static readonly ImmutableArray<double> s_coefficients =
        [double.NaN, .. WaterCoefficients.Read("saturation-line").Numbers("n")];

    /// <summary>Returns the vapour pressure in Pa.</summary>
    /// <param name="temperature">In K.</param>
    /// <exception cref="OutOfRangeException">The temperature is not between 273.15 K and the critical one.</exception>
    public static double PressureAt(double temperature)
    {
        if (temperature is not (>= WaterConstants.MinimumTemperature and <= WaterConstants.CriticalTemperature))
        {
            throw new OutOfRangeException(
                $"Liquid and vapour of water are in equilibrium from {WaterConstants.MinimumTemperature} K to the "
                + $"critical temperature of {WaterConstants.CriticalTemperature} K, not at {temperature} K.");
        }

        ImmutableArray<double> n = s_coefficients;
        double x = temperature + n[9] / (temperature - n[10]);
        double a = x * x + n[1] * x + n[2];
        double b = n[3] * x * x + n[4] * x + n[5];
        double c = n[6] * x * x + n[7] * x + n[8];
        double fourthRoot = 2 * c / (Sqrt(b * b - 4 * a * c) - b);
        double pressure = ReferencePressure * IntegerPower.Of(fourthRoot, 4);

        // At the critical temperature, rounding makes the result a little larger than the critical pressure.
        return Min(pressure, WaterConstants.CriticalPressure);
    }

    /// <summary>Returns the boiling temperature in K.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">The pressure is not between 611.2126 Pa and the critical one.</exception>
    public static double TemperatureAt(double pressure)
    {
        if (pressure is not (>= WaterConstants.MinimumPressure and <= WaterConstants.CriticalPressure))
        {
            throw new OutOfRangeException(
                $"Liquid and vapour of water are in equilibrium from {WaterConstants.MinimumPressure} Pa to the "
                + $"critical pressure of {WaterConstants.CriticalPressure} Pa, not at {pressure} Pa.");
        }

        ImmutableArray<double> n = s_coefficients;
        double y = Sqrt(Sqrt(pressure / ReferencePressure));
        double e = y * y + n[3] * y + n[6];
        double f = n[1] * y * y + n[4] * y + n[7];
        double g = n[2] * y * y + n[5] * y + n[8];
        double d = 2 * g / (-f - Sqrt(f * f - 4 * e * g));
        double sum = n[10] + d;
        return (sum - Sqrt(sum * sum - 4 * (n[9] + n[10] * d))) / 2;
    }

    /// <summary>Returns the tension of the surface between liquid and vapour in N/m, from IAPWS R1-76(2014).</summary>
    /// <param name="temperature">In K, not above the critical temperature.</param>
    public static double SurfaceTensionAt(double temperature)
    {
        double distance = 1 - temperature / WaterConstants.CriticalTemperature;
        return 0.2358 * Pow(distance, 1.256) * (1 - 0.625 * distance);
    }
}
