using CoolPropSharp.Water97;

namespace CoolPropSharp.HumidAir;

/// <summary>Constants of the model RP-1485.</summary>
/// <remarks>
/// The model joins several publications, each with its own value of the molar gas constant. Its tables are only
/// reproduced when each value is used in its own place, although one value for all would be more consistent.
/// </remarks>
internal static class HumidAirConstants
{
    /// <summary>Molar gas constant in J/(mol·K) for the mixture and for the enthalpy of water vapour.</summary>
    public const double GasConstant = 8.314472;

    /// <summary>
    /// Molar gas constant in J/(mol·K) for the entropy of water vapour and for the enhancement factor.
    /// </summary>
    public const double GasConstantOfWater = 8.314371;

    /// <summary>Molar gas constant in J/(mol·K) for enthalpy, entropy and volume of dry air.</summary>
    public const double GasConstantOfAir = 8.314510;

    /// <summary>In kg/mol.</summary>
    public const double MolarMassOfAir = 0.028966;

    /// <summary>In kg/mol.</summary>
    public const double MolarMassOfWater = WaterConstants.MolarMass;

    /// <summary>Molar mass of water divided by that of air, rounded as in the model.</summary>
    public const double MolarMassRatio = 0.621945;

    /// <summary>
    /// In K. Water condenses as ice up to this temperature, the triple point, and as liquid above it.
    /// </summary>
    public const double TriplePointTemperature = WaterConstants.TripleTemperature;

    /// <summary>
    /// In K. This close to the boiling temperature, saturated air consists nearly only of water. A small error of a simple model is
    /// then a large one of the water content, so quick searches stay away.
    /// </summary>
    public const double WidthOfBoiling = 5;

    /// <summary>
    /// In 1/K, for the error of a step along a secant. The water content of saturated air grows like the vapour pressure, by up to
    /// 10 % per K, and this is half of it. Close to boiling it is more, about 0.2 at a distance of <see cref="WidthOfBoiling"/>, and
    /// the error is that much larger.
    /// </summary>
    public const double CurvatureOfSaturation = 0.05;

    /// <summary>In Pa.</summary>
    public const double AtmosphericPressure = 101_325;

    /// <summary>Mass of water per mass of dry air for a mole fraction of water.</summary>
    public static double HumidityRatioOf(double waterMoleFraction) =>
        MolarMassRatio * waterMoleFraction / (1 - waterMoleFraction);

    /// <summary>Mole fraction of water for a mass of water per mass of dry air.</summary>
    public static double WaterMoleFractionOf(double humidityRatio) =>
        humidityRatio / (MolarMassRatio + humidityRatio);
}
