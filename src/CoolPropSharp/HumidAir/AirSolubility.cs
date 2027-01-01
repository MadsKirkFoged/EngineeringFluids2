using CoolPropSharp.Water97;

namespace CoolPropSharp.HumidAir;

/// <summary>Solubility of air in liquid water.</summary>
/// <remarks>
/// The correlation for the single gases is that of IAPWS G7-04, with mole fractions of 0.7812 for nitrogen, 0.2095 for
/// oxygen and 0.0093 for argon.
/// </remarks>
internal static class AirSolubility
{
    /// <summary>
    /// This factor has no apparent reason, but the published table of RP-1485 is only reproduced with it. See 06-OPEN-1
    /// in docs/DIFFERENCES.md.
    /// </summary>
    private const double UnexplainedFactor = 1.01325;

    /// <summary>Returns the solubility of air in 1/Pa.</summary>
    /// <param name="temperature">In K, from the triple point to the critical point of water.</param>
    /// <param name="saturationPressure">Of pure water at this temperature, in Pa.</param>
    public static double At(double temperature, double saturationPressure)
    {
        double reduced = temperature / WaterConstants.CriticalTemperature;

        // The pressure in Pa that a gas needs per mole fraction in the liquid.
        double HenryConstantOf(double a, double b, double c) => saturationPressure * Math.Exp(
            (a + b * Math.Pow(1 - reduced, 0.355)) / reduced
            + c * Math.Pow(reduced, -0.41) * Math.Exp(1 - reduced));

        double nitrogen = HenryConstantOf(-9.67578, 4.72162, 11.70585);
        double oxygen = HenryConstantOf(-9.44833, 4.43822, 11.42005);
        double argon = HenryConstantOf(-8.40954, 4.29587, 10.52779);
        return (0.7812 / nitrogen + 0.2095 / oxygen + 0.0093 / argon) / UnexplainedFactor;
    }
}
