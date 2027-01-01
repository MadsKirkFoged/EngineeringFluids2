namespace ReferenceComparison.Judging;

/// <summary>
/// Checks the original with itself: does the state that it returned have the properties that it was asked for?
/// </summary>
internal static class ReturnedState
{
    /// <summary>Relative. Ordinary solutions fit at least a hundred times better.</summary>
    private const double LargestMismatch = 1e-6;

    /// <summary>
    /// Whether the original gives other properties for the temperature and density, or for the quality, of its answer.
    /// </summary>
    public static bool ContradictsInputs(Evidence evidence)
    {
        Inputs given = evidence.Inputs;
        if (!evidence.Original.IsValue || Describe(evidence) is not { } state)
        {
            return false;
        }

        double? density = evidence.Ask("Dmolar");
        return IsOtherThan(given.Name1, given.Value1) || IsOtherThan(given.Name2, given.Value2);

        bool IsOtherThan(string name, double value) =>
            !state.Has(name)
            && evidence.For(name).AskAt(state) is { } found
            && Math.Abs(found - value) > LargestMismatch * Math.Max(Math.Abs(value), SizeOf(name));

        // The zero of energy and entropy is arbitrary. The pressure of a cold liquid is a difference of large terms.
        double SizeOf(string name)
        {
            double energy = evidence.Fluid.GasConstant * evidence.Fluid.CriticalTemperature;
            return name switch
            {
                "P" => density * energy ?? 0,
                "Hmolar" or "Umolar" => energy,
                "Hmass" or "Umass" => energy / evidence.Fluid.MolarMass,
                "Smolar" => evidence.Fluid.GasConstant,
                "Smass" => evidence.Fluid.GasConstant / evidence.Fluid.MolarMass,
                _ => 0,
            };
        }
    }

    /// <summary>
    /// The state in variables for which the original needs no search. Blends boil at a pressure and quality, see
    /// 03-17.7 in docs/DIFFERENCES.md.
    /// </summary>
    private static Inputs? Describe(Evidence evidence)
    {
        if (evidence.Ask("T") is not { } temperature || evidence.Ask("Dmolar") is not { } density)
        {
            return null;
        }

        if (evidence.Ask("Q") is not (>= 0 and <= 1 and var quality))
        {
            string phase = density > evidence.Fluid.CriticalMolarDensity ? "liquid" : "gas";
            return new Inputs("T", temperature, "Dmolar", density, phase);
        }

        return !evidence.Fluid.IsPseudoPure ? new Inputs("T", temperature, "Q", quality)
            : evidence.Ask("P") is { } pressure ? new Inputs("P", pressure, "Q", quality)
            : null;
    }
}
