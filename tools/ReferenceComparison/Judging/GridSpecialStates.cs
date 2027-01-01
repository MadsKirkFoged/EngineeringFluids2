using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Excuses for states of a small grid where the usual witnesses fail: the original is nearer to the right value by chance, or
/// our own tables have no answer of their own at our state. Each of them checks the reason and not only the size of the error.
/// </summary>
internal static class GridSpecialStates
{
    /// <summary>In a cell with points of both phases, two formulas for the same derivative differ by up to this.</summary>
    private const double LargestErrorOfDerivative = 0.5;

    /// <summary>
    /// Where the state of the original is right according to the equations, and ours is not. Usually nothing excuses that.
    /// </summary>
    public static readonly TableExcuse[] OriginalIsNearer =
    [
        new("grid: mixed cell next to the critical point, error up to 10 %, or 30 % for derivatives, halved by a three times finer grid",
            (finding, evidence) => GridErrors.IsCellMixed(evidence)
                && GridErrors.IsRoughCriticalState(evidence)
                && GridErrors.ErrorAtOurState(finding.Ours, evidence)
                    <= (GridErrors.IsPrecise(evidence.Question.Output) ? GridErrors.LargestError : GridErrors.LargestCriticalError)
                && GridErrors.ShrinksWithFinerGrid(finding, evidence))
        {
            Note = "both libraries extrapolate from different cells, and a finer grid removes our error",
            IsUnchecked = (_, _) => true,
        },
    ];

    /// <summary>Where nobody has a right value, because the fluid is frozen.</summary>
    public static readonly TableExcuse[] Frozen =
    [
        new("grid: frozen according to the equations, and both libraries continue the liquid, up to 0.2 % the same", IsSameFrozenLiquid)
        {
            Note = "the melting curve passes through this place of the table, and the libraries use different points beside it",
            IsUnchecked = (_, _) => true,
        },
    ];

    /// <summary>
    /// Where the state of the original is wrong, and our tables of temperature and enthalpy have different answers at ours, or none.
    /// </summary>
    public static readonly TableExcuse[] OurTablesDiffer =
    [
        new("grid, wrong state: the right pressure is outside of the table, and we are right up to 1 %",
            (finding, evidence) => GridStates.DoBothRefuseWithoutSearch(evidence)
                && GridStates.IsOurStateRightUpTo(GridErrors.UselessValue, evidence)
                && evidence.ErrorOf(finding.Ours) <= GridErrors.UselessValue),
        new("grid, wrong state: negative pressure of a cold liquid, ours is right up to 0.2 %, or 10 % for derivatives",
            IsRightInsteadOfNegativePressure),
        new("grid, wrong state: derivative in a mixed cell, state right up to 0.2 %, error not above that of the original",
            (finding, evidence) => !GridErrors.IsPrecise(evidence.Question.Output)
                && GridErrors.IsCellMixed(evidence)
                && GridStates.DoOurTablesHaveGivenValue(evidence)
                && GridStates.IsOurStateRightUpTo(GridErrors.UsualError, evidence)
                && evidence.ErrorOf(finding.Ours) is var ourError
                && ourError <= LargestErrorOfDerivative
                && ourError <= evidence.ErrorOf(finding.Original)),
    ];

    /// <summary>
    /// Whether the original comes near the right state only by chance. At the state that it returns, its own tables have clearly
    /// another value than the given one. At ours they have the given one.
    /// </summary>
    public static bool IsOriginalRightByChance(TableEvidence evidence)
    {
        (string name, double wanted) = GridStates.SearchedProperty(evidence.Inputs);
        return GridStates.DirectInputs(evidence, evidence.Original) is { } direct
            && evidence.Difference(name, wanted, evidence.At(direct).Original(name)) >= GridErrors.UselessValue
            && GridStates.IsConsistent(evidence, evidence.Ours)
            && GridErrors.IsRoughCriticalState(evidence);
    }

    /// <summary>
    /// Whether the density of the original is wrong by more than 1 %, and ours is nearer. Next to the critical point the pressure
    /// hardly depends on the density, so the original can have a good pressure although its state is wrong.
    /// </summary>
    public static bool HasOriginalWrongDensity(TableEvidence evidence)
    {
        double? right = evidence.Right("Dmolar");
        double originalError = evidence.Difference("Dmolar", right, evidence.Original("Dmolar"));
        return originalError >= GridErrors.UselessValue
            && evidence.Difference("Dmolar", right, evidence.Ours("Dmolar")) <= originalError;
    }

    /// <summary>
    /// Whether both libraries return nearly the same state next to the critical point, so that neither of them can be blamed for
    /// the error of the table.
    /// </summary>
    public static bool HaveBothSameError(Finding finding, TableEvidence evidence)
    {
        const double SmallPart = 0.2;
        double originalError = evidence.ErrorOf(finding.Original);
        return finding.Original.IsValue && finding.Ours.IsValue
            && originalError >= GridErrors.UsualError
            && evidence.Difference(evidence.Question.Output, finding.Original.Value, finding.Ours.Value)
                <= SmallPart * originalError;
    }

    /// <summary>
    /// Whether the original refuses a state that it has in its own table of temperature and pressure, with the given property and
    /// our answer. For some cubic equations the table of enthalpy ends at a much colder state.
    /// </summary>
    public static bool HasOriginalOurStateInOtherTable(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-6;
        if (finding.Original.IsValue || !finding.Ours.IsValue || !evidence.Inputs.Has("P")
            || evidence.Ours("T") is not { } temperature)
        {
            return false;
        }

        string output = evidence.Question.Output;
        (string name, double wanted) = GridStates.SearchedProperty(evidence.Inputs);
        TableEvidence state = evidence.At(new Inputs("T", temperature, "P", evidence.Inputs.ValueOf("P")));
        return evidence.Difference(name, wanted, state.Original(name)) <= SameValue
            && evidence.Difference(output, finding.Ours.Value, state.Original(output)) <= SameValue;
    }

    /// <summary>
    /// Whether both libraries have the same state in a cell with points of both phases, and only a derivative differs. We correct
    /// the slopes of such a cell with the saturation curve, and next to the critical point this can be worse in a single place.
    /// </summary>
    public static bool IsCorrectedSlope(Finding finding, TableEvidence evidence)
    {
        const double SlightlyWrong = 0.02;
        bool isOriginalWrong = GridErrors.ErrorAtOurState(finding.Original, evidence) >= GridErrors.UselessValue;
        double largestError = isOriginalWrong ? GridErrors.LargestError : SlightlyWrong;
        return !GridErrors.IsPrecise(evidence.Question.Output)
            && (isOriginalWrong || DoSeveralSlopesDiffer(evidence))
            && GridStates.HasOriginalOurState(evidence)
            && GridErrors.IsCellMixed(evidence)
            && GridErrors.IsNearCriticalPoint(evidence)
            && GridErrors.ErrorAtOurState(finding.Ours, evidence) <= largestError;
    }

    /// <summary>The correction of a cell changes all its slopes. If only one derivative differs, the reason is another one.</summary>
    private static bool DoSeveralSlopesDiffer(TableEvidence evidence)
    {
        const double SameValue = 1e-6;
        string[] derivatives =
            ["Cpmolar", "Cvmolar", "speed_of_sound", "isothermal_compressibility", "isobaric_expansion_coefficient"];
        return derivatives.Count(output =>
            evidence.Difference(output, evidence.Original(output), evidence.Ours(output)) > SameValue) > 1;
    }

    /// <summary>
    /// Whether the equations of both libraries refuse the state because it is below the melting temperature, and the tables of both
    /// continue the liquid with nearly the same result. Tables do not know the melting curve.
    /// </summary>
    private static bool IsSameFrozenLiquid(Finding finding, TableEvidence evidence)
    {
        string output = evidence.Question.Output;
        return finding.Original.IsValue && finding.Ours.IsValue
            && evidence.RightFromUs(output) is null
            && evidence.OriginalLibrary.Ask(new Question(evidence.Table.WithoutTables, output, evidence.Inputs))
                is { IsValue: false } refusal
            && refusal.Message.Contains("below Tmelt", StringComparison.Ordinal)
            && evidence.Difference(output, finding.Original.Value, finding.Ours.Value) <= GridErrors.UsualError;
    }

    /// <summary>
    /// A cold liquid cannot have a negative pressure. Its density says so little about the pressure that ours may be wrong as well,
    /// but nothing else changes with it.
    /// </summary>
    private static bool IsRightInsteadOfNegativePressure(Finding finding, TableEvidence evidence)
    {
        string output = evidence.Question.Output;
        double largestError = GridErrors.IsPrecise(output) ? GridErrors.UsualError : GridErrors.LargestError;
        return evidence.Original("P") <= 0
            && evidence.Ours("P") > 0
            && evidence.Ours("Phase") == Phases.Liquid
            && GridStates.DoOurTablesHaveGivenValue(evidence)
            && GridErrors.IsRightExceptForPressure(evidence)
            && evidence.ErrorOf(finding.Ours) <= largestError;
    }
}
