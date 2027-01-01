using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Excuses for states beside the critical point where no small grid is right, and where a single property can be nearer in either
/// library by luck. They look at the state as a whole, and all findings are marked as unchecked.
/// </summary>
/// <remarks>
/// If the state of the original is nearer, an error of our search is not excused: our own tables must have the given property at our
/// state, or jump over it there. If the original has the same state as we, the state is not the reason for a difference.
/// </remarks>
internal static class GridCriticalStates
{
    private const string NoTableIsRight = "no small table is right so close to the critical point";

    /// <summary>The properties that make up a state.</summary>
    private static readonly string[] s_state = ["T", "P", "Dmolar", "Hmolar", "Smolar"];

    /// <summary>They are tried last.</summary>
    public static readonly TableExcuse[] All =
    [
        new("grid, beside the critical point: our whole state is not worse than that of the original, value right up to 30 %",
            (finding, evidence) => IsNotWorse(finding, evidence) && IsValueRoughlyRight(finding, evidence))
        {
            Note = NoTableIsRight, IsUnchecked = (_, _) => true,
        },
        new("grid, beside the critical point: our T, P and density are right up to 13 %, value up to 30 %",
            (finding, evidence) => IsRoughlyRight(finding, evidence) && IsValueRoughlyRight(finding, evidence))
        {
            Note = NoTableIsRight, IsUnchecked = (_, _) => true,
        },
        new("grid, beside the critical point: such a state, but the derivative is useless",
            (finding, evidence) => GridErrors.MayBeUseless(evidence.Question.Output)
                && IsAsGoodAsPossible(finding, evidence))
        {
            Note = NoTableIsRight, IsUnchecked = (_, _) => true,
        },
        new("grid, beside the critical point: same state, and the derivatives of both libraries have nearly the same error above 10 %",
            (finding, evidence) => GridErrors.MayBeUseless(evidence.Question.Output)
                && GridStates.HasOriginalOurState(evidence)
                && GridErrors.IsNearCriticalPoint(evidence)
                && GridErrors.IsCellMixed(evidence)
                && evidence.ErrorOf(finding.Original) >= GridErrors.LargestError
                && GridSpecialStates.HaveBothSameError(finding, evidence))
        {
            Note = NoTableIsRight, IsUnchecked = (_, _) => true,
        },
        new("grid, beside the critical point: we refuse a derivative, and another one of the original is wrong by 10 %", IsUselessDerivativeRefused)
        {
            Note = "the points of the table are too far apart for derivatives", IsUnchecked = (_, _) => true,
        },
        new("grid: the original is nearer, but its table has the given property and our value only at our state, right up to 10 %",
            (finding, evidence) => !GridStates.IsConsistent(evidence, evidence.Original)
                && GridStates.TablesConfirmOurState(finding, evidence)
                && GridStates.IsOurStateRightUpTo(GridErrors.LargestError, evidence))
        {
            Note = "the original has our value at our state, but the tables of both are wrong there", IsUnchecked = (_, _) => true,
        },
        new("grid: mixed cell, both use others for it, and our whole state is not worse than that of the original",
            (finding, evidence) => finding.Ours.IsValue
                && GridErrors.IsNearCriticalPoint(evidence)
                && GridErrors.IsCellMixed(evidence)
                && !GridStates.HasOriginalOurState(evidence)
                && IsLargestErrorNotWorse(evidence)
                && (IsValueRoughlyRight(finding, evidence)
                    || (evidence.Question.Output != "Phase" && evidence.ErrorOf(finding.Ours) <= evidence.ErrorOf(finding.Original))))
        {
            Note = "the cell of the state has a hole, so both libraries use others", IsUnchecked = (_, _) => true,
        },
    ];

    /// <summary>Whether our state is rough, but small tables cannot have a better one so close to the critical point.</summary>
    public static bool IsAsGoodAsPossible(Finding finding, TableEvidence evidence) =>
        IsNotWorse(finding, evidence) || IsRoughlyRight(finding, evidence);

    /// <summary>Whether our state as a whole is not worse, although a single property of the original may be nearer.</summary>
    private static bool IsNotWorse(Finding finding, TableEvidence evidence) =>
        IsUndecided(finding, evidence) && IsLargestErrorNotWorse(evidence);

    /// <summary>
    /// Whether the largest error among the properties of our state is not above that of the original, nor above what is usual for a small
    /// table beside the critical point.
    /// </summary>
    private static bool IsLargestErrorNotWorse(TableEvidence evidence)
    {
        double ourError = LargestErrorOf(s_state, evidence, evidence.Ours);
        return ourError <= LargestErrorOf(s_state, evidence, evidence.Original)
            && ourError <= GridErrors.LargestCriticalError
            && LargestErrorOf(["T"], evidence, evidence.Ours) <= GridErrors.LargestError;
    }

    /// <summary>Whether our state is as good as small tables are there. The original can be nearer, so our tables must have it.</summary>
    private static bool IsRoughlyRight(Finding finding, TableEvidence evidence)
    {
        const double RoughlyRight = 0.13;
        return IsUndecided(finding, evidence)
            && LargestErrorOf(["T", "P", "Dmolar"], evidence, evidence.Ours) <= RoughlyRight
            && GridStates.HaveOurTablesGivenValueOrJump(evidence);
    }

    /// <summary>Whether the two libraries have found different states for a place where no small table is right.</summary>
    private static bool IsUndecided(Finding finding, TableEvidence evidence) =>
        finding.Ours.IsValue
        && !evidence.Inputs.HasQuality
        && IsBesideCriticalTemperature(evidence)
        && !GridStates.HasOriginalOurState(evidence);

    /// <summary>
    /// Whether the state is so close to the critical temperature that the formula of its cell, or the series of the next point, uses
    /// values from there.
    /// </summary>
    public static bool IsBesideCriticalTemperature(TableEvidence evidence)
    {
        double columns = evidence.Table.Method == TableFluid.TaylorSeries ? 1.5 : 1; // A series reaches half a column farther than a cell.
        double distance = Math.Abs(evidence.Reference("T") / evidence.At(Inputs.None).Right("T_critical") - 1 ?? 1);
        return distance < Math.Min(GridErrors.LargestError, columns * new TableCell(evidence).RelativeStepOfTemperature);
    }

    /// <summary>
    /// Whether we have the state and only refuse its derivatives, because the points of the table are too far apart. That of the
    /// original can be right by luck. Another one shows that they are not reliable there.
    /// </summary>
    private static bool IsUselessDerivativeRefused(Finding finding, TableEvidence evidence)
    {
        string[] derivatives =
            ["Cpmolar", "Cvmolar", "speed_of_sound", "isobaric_expansion_coefficient", "isothermal_compressibility", "Prandtl"];
        return !finding.Ours.IsValue
            && finding.Ours.Message.Contains("points of the table are too far apart for", StringComparison.Ordinal)
            && GridErrors.IsRoughCriticalState(evidence)
            && derivatives.Any(output =>
                evidence.Difference(output, evidence.Right(output), evidence.Original(output)) >= GridErrors.LargestError);
    }

    /// <summary>Whether our answer itself is not useless. The phase must be that of the equations or fit our temperature and pressure.</summary>
    private static bool IsValueRoughlyRight(Finding finding, TableEvidence evidence)
    {
        string output = evidence.Question.Output;
        return output == "Phase"
            ? finding.Ours.Value == evidence.Reference(output) || GridErrors.IsPhaseOfOurState(evidence)
            : evidence.Difference(output, evidence.Reference(output), finding.Ours.Value) <= GridErrors.LargestCriticalError;
    }

    /// <summary>The largest error of some properties. It is infinite if one of them is missing.</summary>
    private static double LargestErrorOf(string[] outputs, TableEvidence evidence, Func<string, double?> found) =>
        outputs.Max(output => found(output) is { } value && evidence.Reference(output) is { } right
            ? evidence.Difference(output, right, value)
            : double.PositiveInfinity);
}
