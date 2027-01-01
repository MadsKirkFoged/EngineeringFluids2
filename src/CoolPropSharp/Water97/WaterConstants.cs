namespace CoolPropSharp.Water97;

/// <summary>
/// Constants of water, and limits of the industrial formulation, IAPWS R7-97(2012), in SI units. Humid air, ice and the
/// high-pressure model of water use the same constants.
/// </summary>
internal static class WaterConstants
{
    /// <summary>Specific gas constant in J/(kg·K).</summary>
    public const double GasConstant = 461.526;

    /// <summary>In kg/mol.</summary>
    public const double MolarMass = 0.018015268;

    public const double CriticalTemperature = 647.096;
    public const double CriticalPressure = 22.064e6;
    public const double CriticalDensity = 322;

    /// <summary>
    /// The entropy of the critical point in J/(kg·K). It separates subregions 3a and 3b.
    /// </summary>
    public const double CriticalEntropy = 4412.02148223476;

    public const double TripleTemperature = 273.16;
    public const double TriplePressure = 611.657;

    public const double MinimumTemperature = 273.15;

    /// <summary>
    /// The pressure of saturation at the lowest temperature is 611.21268 Pa. IAPWS rounds it to 611.213 Pa, which is a
    /// little too much. See 07-B2 in docs/DIFFERENCES.md.
    /// </summary>
    public const double MinimumPressure = 611.2126;

    /// <summary>The highest temperature of regions 1 to 3. Only region 5 is hotter.</summary>
    public const double MaximumTemperature = 1073.15;

    public const double MaximumPressure = 100e6;

    /// <summary>The highest temperature of region 5.</summary>
    public const double MaximumTemperatureOfHotGas = 2273.15;

    /// <summary>The highest pressure of region 5.</summary>
    public const double MaximumPressureOfHotGas = 50e6;

    /// <summary>Region 3 lies above this temperature, regions 1 and 4 with their simple equations below it.</summary>
    public const double MinimumTemperatureOfNearCritical = 623.15;

    /// <summary>The pressure of saturation at 623.15 K, the lowest of region 3.</summary>
    public const double MinimumPressureOfNearCritical = 16.529164252605e6;
}
