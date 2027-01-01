using ReferenceComparison.Sampling;

namespace ReferenceComparison.Judging;

/// <summary>
/// The proven errors of the original that may explain a difference. Every entry needs its proof in docs/DIFFERENCES.md.
/// Where we decide to follow the original in spite of an error, the entry must not be here.
/// </summary>
internal static class KnownDefects
{
    /// <summary>
    /// The original gives up its search for a state. It is an excuse only when our answer is the state that the inputs
    /// were taken from, or when the equations of the original confirm our state.
    /// </summary>
    public static readonly DefectRule StateNotFound = new(
        "03-20", "Some states are not found although they exist", e => e.OnlyWeAnswer);

    /// <summary>
    /// The errors in the model of a fluid. The first entry that explains a difference counts, so the more specific ones
    /// come first.
    /// </summary>
    public static DefectRule[] Of(FluidUnderTest fluid) =>
        FluidCatalog.IsLiquid(fluid.Name) ? IncompressibleDefects.All : s_ofOrdinaryFluids;

    private static readonly DefectRule[] s_ofOrdinaryFluids =
    [
        SaturationDefects.WrongTemperature,
        .. ImposedPhaseDefects.All,
        .. OutputDefects.All,
        HeliumViscosity.WithoutAverage,
        .. BlendDefects.All,
        .. SaturationDefects.All,
        .. SearchDefects.All,
    ];

    /// <summary>Whether the original did not find a state, instead of declaring the inputs impossible.</summary>
    public static bool IsFailureOfSearch(string message) =>
        IsWithoutReason(message) || s_searchFailures.Any(text => message.Contains(text, StringComparison.Ordinal));

    /// <summary>
    /// Whether the original only repeats the question, as it does for n-decane from entropy with temperature. The reason would come
    /// before the colon.
    /// </summary>
    private static bool IsWithoutReason(string message) =>
        message.TrimStart().StartsWith(": PropsSI(", StringComparison.Ordinal);

    private static readonly string[] s_searchFailures =
    [
        "unable to find a solution",
        "could not find a",
        "not able to bound input",
        "do not bracket the root",
        "reached maximum number of",
        "could not bracket",
        "p is not a valid number",
        "p is not valid in saturation_T",
        "The molar density of -",
        "is not in range",
        "options.T is not valid",
        "options.rhoL is not valid",
        "options.rhoV is not valid",
        "options.p is not valid",
        "Saturation pressure [",
        "Maxwell solver did not converge",
        "solution found for critical spline",
    ];
}
