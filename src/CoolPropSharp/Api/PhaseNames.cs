namespace CoolPropSharp.Api;

/// <summary>Translates between <see cref="Phase"/> and its name in CoolProp, such as "supercritical_gas".</summary>
internal static class PhaseNames
{
    /// <summary>A hint that explicitly leaves the phase open.</summary>
    private const string NotImposed = "not_imposed";

    /// <summary>A hint may carry one of these in front of the name, for example "phase_gas".</summary>
    private static readonly string[] s_optionalPrefixes = ["iphase_", "phase_"];

    private static readonly Dictionary<Phase, string> s_names = new()
    {
        [Phase.Liquid] = "liquid",
        [Phase.Supercritical] = "supercritical",
        [Phase.SupercriticalGas] = "supercritical_gas",
        [Phase.SupercriticalLiquid] = "supercritical_liquid",
        [Phase.CriticalPoint] = "critical_point",
        [Phase.Gas] = "gas",
        [Phase.TwoPhase] = "twophase",
    };

    private static readonly Dictionary<string, Phase> s_phases =
        s_names.ToDictionary(entry => entry.Value, entry => entry.Key, StringComparer.Ordinal);

    public static string NameOf(Phase phase) => s_names[phase];

    /// <summary>
    /// Reads the phase a user wants to impose, for example "liquid", "phase_liquid" or "iphase_liquid".
    /// </summary>
    /// <returns>The phase, or null for "not_imposed".</returns>
    /// <exception cref="UnsupportedInputException">The text is not the name of a phase.</exception>
    public static Phase? ParseHint(string hint)
    {
        string? prefix = Array.Find(s_optionalPrefixes, prefix => hint.StartsWith(prefix, StringComparison.Ordinal));
        string name = prefix is null ? hint : hint[prefix.Length..];

        if (name == NotImposed)
        {
            return null;
        }

        return s_phases.TryGetValue(name, out Phase phase)
            ? phase
            : throw new UnsupportedInputException(
                $"'{hint}' is not a phase that can be imposed. Use one of: {string.Join(", ", s_phases.Keys)}.");
    }
}
