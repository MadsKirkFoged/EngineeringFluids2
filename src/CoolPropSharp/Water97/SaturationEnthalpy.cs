namespace CoolPropSharp.Water97;

/// <summary>
/// Enthalpies on the borders of the regions as a function of entropy: that of the saturated liquid and vapour, and that
/// between regions 1 and 3.
/// </summary>
/// <remarks>
/// IAPWS SR4-04(2014), equations 3 to 7. They agree with the equations of the regions within 10 J/kg to 15 J/kg.
/// </remarks>
internal static class SaturationEnthalpy
{
    /// <summary>The entropy of the saturated liquid at 623.15 K in J/(kg·K).</summary>
    public const double EntropyOfLiquidAtRegion3 = 3778.281340;

    private static readonly Dictionary<string, PowerSum> s_curves = WaterCoefficients.ReadNamed(
        "enthalpy-at-boundaries", "curves", node => PowerSum.Read(node, "terms"));

    private static readonly PowerSum s_liquidOf1 = s_curves["saturated liquid of region 1"];
    private static readonly PowerSum s_liquidOf3 = s_curves["saturated liquid of region 3a"];
    private static readonly PowerSum s_vapourOf2 = s_curves["saturated vapour of regions 2a and 2b"];
    private static readonly PowerSum s_vapourOf3 = s_curves["saturated vapour of regions 2c and 3b"];
    private static readonly PowerSum s_between1And3 = s_curves["boundary between regions 1 and 3"];

    /// <summary>
    /// Returns the enthalpy in J/kg of the saturated phase with this entropy. Up to the critical entropy it is a
    /// liquid, above it a vapour.
    /// </summary>
    /// <param name="entropy">In J/(kg·K).</param>
    public static double At(double entropy)
    {
        double s = entropy / 1e3;
        return 1e3 * (entropy switch
        {
            <= EntropyOfLiquidAtRegion3 => 1700 * s_liquidOf1.At(s / 3.8 - 1.09, s / 3.8 + 0.0000366),
            <= WaterConstants.CriticalEntropy => 1700 * s_liquidOf3.At(s / 3.8 - 1.09, s / 3.8 + 0.0000366),
            <= RegionBoundaries.EntropyBetween2bAnd2c =>
                2800 * IntegerPower.Of(s_vapourOf3.At(s / 5.9 - 1.02, s / 5.9 - 0.726), 4),
            _ => 2800 * Math.Exp(s_vapourOf2.At(5.21 / s - 0.513, s / 9.2 - 0.524)),
        });
    }

    /// <summary>Returns the enthalpy in J/kg on the border between regions 1 and 3.</summary>
    /// <param name="entropy">In J/(kg·K).</param>
    public static double Between1And3At(double entropy)
    {
        double s = entropy / 1e3 / 3.8;
        return 1e3 * 1700 * s_between1And3.At(s - 0.884, s - 0.864);
    }
}
