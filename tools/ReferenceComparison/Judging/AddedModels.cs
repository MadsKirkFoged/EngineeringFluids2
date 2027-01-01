using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Recognises questions about viscosity, conductivity and surface tension for which only our library has a model. Chapter 6 of
/// docs/DIFFERENCES.md names the sources. The tests of the library compare these models with published values.
/// </summary>
internal static class AddedModels
{
    /// <summary>What the original says when a fluid has no such model. A search that failed has other messages.</summary>
    private static readonly string[] s_messages =
    [
        "Viscosity model is not available for this fluid",
        "Thermal conductivity model is not available for this fluid",
        "surface tension curve not provided",
    ];

    /// <summary>Whether the original refuses to answer because it has no model.</summary>
    public static bool IsMissingIn(Answer original) =>
        !original.IsValue && s_messages.Any(text => original.Message.Contains(text, StringComparison.Ordinal));
}
