using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Explains differences between the tables BICUBIC and TTSE of both libraries with the known errors of the original.
/// </summary>
/// <remarks>
/// <para>
/// The tables of the original contain the right values almost everywhere, but it often chooses the wrong cell. So its own
/// answers from pressure with temperature or enthalpy, where nothing has to be searched for, are the best witnesses. Next to
/// the saturation curve these are wrong as well, and only the equations are left.
/// </para>
/// <para>
/// If the original has the right state according to the equations and we do not, nothing excuses us, except for the few cases in
/// <see cref="GridSpecialStates"/> and <see cref="GridCriticalStates"/>. Otherwise the state of the original must be shown to be
/// wrong, and then our answer is checked. Close to the critical point small tables have such large errors that nobody can tell for
/// some properties; these findings are marked as unchecked.
/// </para>
/// </remarks>
internal static class GridTablesJudge
{
    /// <summary>
    /// How many times smaller our error must be than that of the original, where only the equations can decide.
    /// </summary>
    public const double ClearlySmaller = 3;

    /// <summary>Where the state of the original is wrong, and we refuse.</summary>
    private static readonly TableExcuse[] s_refusals =
    [
        new("grid, wrong state: we refuse it, and the original itself if it need not search", IsStateRefusedByOriginal),
        new("grid, wrong state: we refuse it, and the original is wrong by 1 %", IsStateFarFromRight),
        new("grid, wrong state: we refuse it, and neither library has the right one", IsRightStateMissing),
        new("grid, wrong state: we refuse a property that a boiling fluid does not have",
            (_, evidence) => GridStates.IsUniformOnlyForOriginal(evidence)),
    ];

    private static readonly TableExcuse s_muchBetter =
        new("grid, wrong state: our error is up to 10 %, and a third of that of the original", IsMuchBetter);

    /// <summary>Where the state of the original is wrong, and ours is shown to be right.</summary>
    private static readonly TableExcuse[] s_rightAnswers =
    [
        s_muchBetter,
        new("grid, wrong state: the original has our value at our state", GridStates.TablesConfirmOurState)
        {
            IsUnchecked = IsFarFromEquations,
        },
        new("grid, wrong state: the original has our state in its table of temperature", GridSpecialStates.HasOriginalOurStateInOtherTable),
        new("grid, wrong state: the equations have our value at our state", EquationsConfirmOurState),
    ];

    /// <summary>
    /// Where the state of the original is wrong, and ours is only shown to be as good as small tables are. These findings are marked
    /// as unchecked.
    /// </summary>
    private static readonly TableExcuse[] s_plausibleAnswers =
    [
        .. GridErrorLimits.All.Select(limit => limit with
        {
            Applies = (finding, evidence) => limit.Applies(finding, evidence) && GridStates.DoOurTablesAgree(finding, evidence),
        }),
        new("grid, wrong state: ours is right up to 0.2 %, and the value up to 2 %", GridErrors.IsRightState),
        new("grid, wrong state: only noise is left of the property, ours is right in all others",
            (_, evidence) => GridErrors.IsOnlyNoise(evidence)),
        new("grid, wrong state: less than a column from the critical temperature, state right up to 10 %, density and value 30 %",
            (finding, evidence) => GridErrors.IsRoughCriticalState(evidence)
                && !(GridErrors.ErrorAtOurState(finding.Ours, evidence) > GridErrors.LargestCriticalError)),
        new("grid, wrong state: stiffness of a liquid right up to 20 %, but not its pressure", GridErrors.IsRightForOurPressure),
        new("grid, wrong state: error up to 10 %, or 30 % for derivatives, not above that of the original", GridErrors.IsBetterThanUseless),
    ];

    private static readonly TableExcuse[] s_nextToCriticalPoint =
    [
        new("grid: we refuse less than a column from the critical temperature", GridErrors.IsRefusedNextToCriticalPoint)
        {
            Note = "less than one column from the critical temperature we refuse, and the original has guessed well",
            IsUnchecked = (_, _) => true,
        },
    ];

    /// <summary>The last resort: our table shows itself that it is only too small.</summary>
    private static readonly TableExcuse[] s_finerGrid =
    [
        new("grid: our error is halved by a grid that is three times finer", GridErrors.ShrinksWithFinerGrid)
        {
            Note = "our error is usual for a small table, and disappears with a finer one",
            IsUnchecked = (_, _) => true,
        },
    ];

    /// <summary>
    /// So close to the critical point even a finer grid has no usable derivatives, viscosity or conductivity. Only our state can be
    /// checked. The report shows how many such values we return.
    /// </summary>
    private static readonly TableExcuse[] s_uselessValues =
    [
        new("grid, wrong state: less than a column from the critical temperature, state right up to 10 %, but the value is useless",
            (_, evidence) => !IsPartOfState(evidence.Question.Output) && GridErrors.IsRoughCriticalState(evidence)),
        new("grid, wrong state: less than a column from the critical temperature, T and P right up to 10 %, others 30 %, not worse or right up to 0.2 %",
            (finding, evidence) => IsPartOfState(evidence.Question.Output)
                && GridErrors.IsRoughCriticalState(evidence)
                && IsWithinLimitsOfState(finding, evidence)),
        new("grid, wrong state: less than a column from the critical temperature, and both libraries have nearly the same error",
            (finding, evidence) => IsPartOfState(evidence.Question.Output)
                && GridErrors.IsRoughCriticalState(evidence)
                && GridSpecialStates.HaveBothSameError(finding, evidence)),
    ];

    private static readonly TableExcuse[] s_singleProperties =
    [
        new("grid: a known defect of a single property", (finding, evidence) => GridPropertyDefects.Find(finding, evidence) is not null),
    ];

    /// <summary>All excuses in the order in which they are tried.</summary>
    public static IEnumerable<TableExcuse> AllExcuses =>
    [
        .. s_singleProperties, .. GridImpossibleStates.All, .. GridSpecialStates.OriginalIsNearer, .. GridSpecialStates.Frozen,
        .. s_nextToCriticalPoint, .. s_refusals, .. s_rightAnswers, .. GridSpecialStates.OurTablesDiffer, .. GridSameState.All,
        .. s_plausibleAnswers, .. s_finerGrid, .. s_uselessValues, .. GridCriticalStates.All,
    ];

    /// <summary>Returns the difference with its reason, or null if there is no excuse for it.</summary>
    public static Finding? Explain(Finding finding, TableEvidence evidence)
    {
        if (GridPropertyDefects.Find(finding, evidence) is { } defect)
        {
            return Explain(s_singleProperties, defect, NoteFor(finding), finding, evidence);
        }

        return TableExcuse.Explain(GridImpossibleStates.All, finding, evidence)
            ?? (finding.Ours.IsValue && GridStates.IsOnlyOriginalRight(evidence) && !GridSpecialStates.IsOriginalRightByChance(evidence)
                ? TableExcuse.Explain(GridSpecialStates.OriginalIsNearer, finding, evidence)
                : ExplainByState(finding, evidence))
            ?? (AddedModelsInTables.IsAddition(evidence) // These have rules of their own.
                ? null
                : TableExcuse.Explain(GridCriticalStates.All, finding, evidence));
    }

    private static Finding? ExplainByState(Finding finding, TableEvidence evidence)
    {
        KnownDefect? wrongState = GridStateDefects.Find(evidence);
        return TableExcuse.Explain([.. s_nextToCriticalPoint, .. GridSpecialStates.Frozen], finding, evidence)
            ?? (wrongState is not null
                ? ExplainWrongState(finding, evidence, wrongState)
                : TableExcuse.Explain(GridSameState.All, finding, evidence))
            ?? TableExcuse.Explain(s_finerGrid, finding, evidence)
            ?? (wrongState is not null && finding.Ours.IsValue && !GridStates.HasOriginalOurState(evidence)
                ? ExplainUnchecked(s_uselessValues, wrongState, finding, evidence)
                : null);
    }

    private static Finding? ExplainWrongState(Finding finding, TableEvidence evidence, KnownDefect defect)
    {
        if (!finding.Ours.IsValue)
        {
            // If we do find the state, only the property is missing, and a wrong state of the original is no reason for that.
            return Explain(s_refusals, defect, NoteFor(finding), finding, evidence)
                ?? TableExcuse.Explain([GridSameState.UselessDerivative], finding, evidence);
        }

        if (!GridStates.DoOurTablesAgree(finding, evidence))
        {
            // Beside the saturation curve our tables of temperature and enthalpy differ. Then only the equations can confirm our state.
            bool isStateRight = GridStates.IsOurStateExact(evidence)
                || (GridStates.DoOurTablesHaveGivenValue(evidence) && GridStates.IsOurStateRightUpTo(GridErrors.UsualError, evidence));
            return (isStateRight
                    ? Explain([s_muchBetter], defect, NoteFor(finding), finding, evidence)
                    : null)
                ?? ExplainUnchecked(GridSpecialStates.OurTablesDiffer, defect, finding, evidence);
        }

        if (Explain(s_rightAnswers, defect, NoteFor(finding), finding, evidence) is { } right)
        {
            return right.IsUnchecked
                ? right with { Note = "the original has our value at our state, but the tables of both are wrong there" }
                : right;
        }

        return GridStates.HasOriginalOurState(evidence)
            ? TableExcuse.Explain(GridSameState.All, finding, evidence) // Then the state is not the reason.
            : ExplainUnchecked(s_plausibleAnswers, defect, finding, evidence);
    }

    private static Finding? ExplainUnchecked(
        TableExcuse[] excuses, KnownDefect defect, Finding finding, TableEvidence evidence) =>
        Explain(excuses, defect, "the state of the original is wrong", finding, evidence) is { } explained
            ? explained with { IsUnchecked = true }
            : null;

    private static Finding? Explain(
        TableExcuse[] excuses, KnownDefect defect, string note, Finding finding, TableEvidence evidence) =>
        TableExcuse.Explain(excuses.Select(excuse => excuse with { Defect = _ => defect, Note = note }), finding, evidence);

    private static string NoteFor(Finding finding) =>
        finding.Ours.IsValue ? "our value is right" : "we refuse, which is right";

    // ---- We refuse, and the state of the original is wrong. ----

    private static bool IsStateRefusedByOriginal(Finding finding, TableEvidence evidence) =>
        GridStates.DoWeRefuseState(evidence) && GridStates.IsNoState(evidence) && !GridStates.HasOriginalRightState(evidence);

    private static bool IsStateFarFromRight(Finding finding, TableEvidence evidence) =>
        GridStates.DoWeRefuseState(evidence) && GridStates.IsFarFromRight(evidence);

    private static bool IsRightStateMissing(Finding finding, TableEvidence evidence) =>
        GridStates.DoWeRefuseState(evidence) && GridStates.DoBothRefuseWithoutSearch(evidence)
        && !GridStates.HasOriginalRightState(evidence);

    // ---- Checks of our answer. ----

    /// <summary>
    /// Whether our value is clearly wrong according to the equations. If the original has the same one, that only shows that
    /// both tables have the same error.
    /// </summary>
    private static bool IsFarFromEquations(Finding finding, TableEvidence evidence) =>
        evidence.ErrorOf(finding.Ours) > GridErrors.UselessValue;

    /// <summary>Whether a property of our state is as good as small tables are there, and not clearly worse than that of the original.</summary>
    private static bool IsWithinLimitsOfState(Finding finding, TableEvidence evidence)
    {
        double largestError = evidence.Question.Output is "T" or "P" ? GridErrors.LargestError : GridErrors.LargestCriticalError;
        double ourError = evidence.ErrorOf(finding.Ours);
        return ourError <= GridErrors.UsualError
            || (ourError <= largestError
                && (!(ourError > evidence.ErrorOf(finding.Original)) // The original may have no answer.
                    || GridSpecialStates.HasOriginalWrongDensity(evidence)));
    }

    /// <summary>Whether a property is one of those that make up a state. Unlike a derivative, none of them may ever be useless.</summary>
    private static bool IsPartOfState(string output) =>
        TableTolerance.IsStored(output) && output is not ("viscosity" or "conductivity");

    /// <summary>
    /// Whether the equations have the wanted property and our answer at the temperature and pressure of our state. This does
    /// not blame us if the pressure of a cold liquid cannot be known better, since its density hardly depends on it.
    /// </summary>
    private static bool EquationsConfirmOurState(Finding finding, TableEvidence evidence)
    {
        if (GridStates.DirectInputs(evidence, evidence.Ours) is not { } direct)
        {
            return false;
        }

        string output = evidence.Question.Output;
        (string name, double wanted) = GridStates.SearchedProperty(evidence.Inputs);
        double allowed = AllowedError(finding, evidence);

        // The pressure can be a little lower than that at which the liquid boils. Then the phase must be named.
        TableEvidence unnamed = evidence.At(direct);
        TableEvidence named = evidence.At(direct with { ImposedPhase = Phases.NameOf(evidence.Ours("Phase")) });
        return new[] { unnamed, named }.Any(state =>
            evidence.Difference(name, wanted, state.Right(name)) <= allowed
            && evidence.Difference(output, finding.Ours.Value, state.Right(output)) <= allowed);
    }

    private static bool IsMuchBetter(Finding finding, TableEvidence evidence) =>
        evidence.ErrorOf(finding.Ours) <= AllowedError(finding, evidence);

    private static double AllowedError(Finding finding, TableEvidence evidence) => finding.Original.IsValue
        ? Math.Min(GridErrors.LargestError, evidence.ErrorOf(finding.Original) / ClearlySmaller)
        : GridErrors.LargestError;
}
