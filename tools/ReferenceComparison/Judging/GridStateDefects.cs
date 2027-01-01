namespace ReferenceComparison.Judging;

/// <summary>Shows that the original has found a wrong state in the tables BICUBIC or TTSE, and why.</summary>
internal static class GridStateDefects
{
    private static readonly KnownDefect s_mixedCell = new(
        "09-B1", "Tables are interpolated between points of different phases, or refuse next to the saturation curve");

    private static readonly KnownDefect s_searchAtPressure = new(
        "09-T1", "Tables: the search from pressure with density, entropy or energy looks in the wrong cells");

    private static readonly KnownDefect s_searchAtTemperature = new(
        "09-T2", "Tables: the search from temperature with density or entropy looks in the wrong cells");

    /// <summary>
    /// Returns why the state of the original is wrong, or null if nothing speaks against it. If a search was needed, it must
    /// have failed, or the tables of the original must have another value than the wanted one, or than the answer, at the state
    /// that was found. Otherwise the state must lie in a cell with points of both phases, or have the density of the wrong one.
    /// </summary>
    public static KnownDefect? Find(TableEvidence evidence)
    {
        Inputs inputs = evidence.Inputs;
        if (inputs.HasQuality || inputs == Inputs.None)
        {
            return null;
        }

        bool isDirect = inputs.Are("P", "T") || inputs.Are("P", "Hmolar") || inputs.Are("P", "Hmass");
        if (!isDirect && !(GridStates.IsConsistent(evidence, evidence.Original) && GridStates.HasSameAnswerWithoutSearch(evidence)))
        {
            return inputs.Has("P") ? s_searchAtPressure : s_searchAtTemperature;
        }

        Inputs? state = isDirect ? inputs : GridStates.DirectInputs(evidence, evidence.Original);
        return state is not null && (new TableCell(evidence.At(state)).IsMixed()
                || HasDensityOfOtherPhase(evidence) || IsBeyondSaturation(evidence))
            ? s_mixedCell
            : !isDirect && IsOtherSolution(evidence)
                ? inputs.Has("P") ? s_searchAtPressure : s_searchAtTemperature
            : null;
    }

    /// <summary>
    /// Whether the state of the original has the wanted property only because its tables are extrapolated, or far beyond the
    /// range of the equation. According to the equations it is another state, and ours is the right one.
    /// </summary>
    private static bool IsOtherSolution(TableEvidence evidence)
    {
        double? right = evidence.Right("Dmolar");
        double originalError = evidence.Difference("Dmolar", right, evidence.Original("Dmolar"));
        double ourError = evidence.Difference("Dmolar", right, evidence.Ours("Dmolar"));
        return originalError >= GridErrors.UselessValue
            && ourError <= Math.Min(GridErrors.LargestError, originalError / GridTablesJudge.ClearlySmaller);
    }

    /// <summary>
    /// Whether the original has found a liquid below the pressure at which it boils, or a gas above it. Nobody asked for such an
    /// unstable state.
    /// </summary>
    private static bool IsBeyondSaturation(TableEvidence evidence)
    {
        const double ErrorOfPressure = 0.01;
        bool isLiquid = evidence.Original("Dmolar") > evidence.At(Inputs.None).Right("rhomolar_critical");
        double? boiling = evidence
            .At(new Inputs("T", evidence.Original("T") ?? double.NaN, "Q", isLiquid ? 0 : 1))
            .Right("P");
        double excess = evidence.Original("P") / boiling - 1 ?? double.NaN;
        return isLiquid ? excess < -ErrorOfPressure : excess > ErrorOfPressure;
    }

    /// <summary>
    /// Whether the original returns a density below the critical one for a liquid, or above it for a gas. Close to the critical
    /// point a formula leads there from a point of the right phase.
    /// </summary>
    private static bool HasDensityOfOtherPhase(TableEvidence evidence)
    {
        double? critical = evidence.At(Inputs.None).Right("rhomolar_critical");
        return evidence.Original("Dmolar") <= 0 || (evidence.Right("P") < evidence.At(Inputs.None).Right("p_critical")
            && (evidence.Original("Dmolar") - critical) * (evidence.Right("Dmolar") - critical) < 0);
    }
}
