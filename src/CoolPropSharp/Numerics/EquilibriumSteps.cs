namespace CoolPropSharp.Numerics;

/// <summary>
/// How far Newton's method may go in one step when it searches two phases in equilibrium. Mixtures of all models have the same
/// unknowns, so they also share these limits.
/// </summary>
/// <remarks>
/// The equations are nearly linear within such a step. Beyond it, only the direction can be trusted. The numbers come from
/// experience, and no result depends on them.
/// </remarks>
internal static class EquilibriumSteps
{
    /// <summary>For ln K_i, the logarithm of the ratio of the mole fractions of a component in both phases.</summary>
    public const double LongestOfLogRatio = 3;

    /// <summary>For ln T. Everything else depends strongly on the temperature.</summary>
    public const double LongestOfLogTemperature = 0.1;

    /// <summary>For ln p.</summary>
    public const double LongestOfLogPressure = 1;

    /// <summary>For the vapour quality.</summary>
    public const double LongestOfQuality = 0.5;

    /// <summary>A search that needs more steps goes round in circles.</summary>
    public const int MostSteps = 40;
}
