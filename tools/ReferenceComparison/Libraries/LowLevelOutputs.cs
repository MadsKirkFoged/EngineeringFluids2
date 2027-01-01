namespace ReferenceComparison.Libraries;

/// <summary>
/// Outputs that both libraries offer only for a state object, not in <c>PropsSI</c>. A question can ask for them like
/// for any other output.
/// </summary>
internal static class LowLevelOutputs
{
    /// <summary>Every name below starts with this, and no output of <c>PropsSI</c> does.</summary>
    private const string Prefix = "state.";

    public const string Fugacity = Prefix + "fugacity";
    public const string FugacityCoefficient = Prefix + "fugacity_coefficient";
    public const string ChemicalPotential = Prefix + "chemical_potential";

    public const string TwoPhaseDensityPerEnthalpy = Prefix + "d(Dmolar)/d(Hmolar)|P";
    public const string TwoPhaseDensityPerPressure = Prefix + "d(Dmolar)/d(P)|Hmolar";
    public const string TwoPhaseSecondDerivative = Prefix + "d(d(Dmolar)/d(Hmolar)|P)/d(P)|Hmolar";

    public const string SplinedDensity = Prefix + "splined Dmolar";
    public const string SplinedDensityPerEnthalpy = Prefix + "splined d(Dmolar)/d(Hmolar)|P";
    public const string SplinedDensityPerPressure = Prefix + "splined d(Dmolar)/d(P)|Hmolar";

    /// <summary>The approximate saturation curves. The inputs are a quality of 0 or 1 and one more property.</summary>
    public const string AncillaryPressure = Prefix + "ancillary P";
    public const string AncillaryTemperature = Prefix + "ancillary T";
    public const string AncillaryDensity = Prefix + "ancillary Dmolar";

    /// <summary>The vapour quality at which the splined density ends.</summary>
    public const double EndOfSpline = 0.3;

    public static readonly string[] OfUniformFluid = [Fugacity, FugacityCoefficient, ChemicalPotential];

    public static readonly string[] OfMixture =
    [
        TwoPhaseDensityPerEnthalpy, TwoPhaseDensityPerPressure, TwoPhaseSecondDerivative,
        SplinedDensity, SplinedDensityPerEnthalpy, SplinedDensityPerPressure,
    ];

    public static bool Contain(string output) => output.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>Whether the output is an approximate saturation curve, which needs no state.</summary>
    public static bool IsAncillary(string output) =>
        output is AncillaryPressure or AncillaryTemperature or AncillaryDensity;

    /// <summary>For example "P" for <see cref="AncillaryPressure"/>.</summary>
    public static string PropertyOfAncillary(string output) => output[(output.IndexOf(' ') + 1)..];
}
