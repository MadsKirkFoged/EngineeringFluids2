namespace ReferenceComparison.Judging;

/// <summary>
/// Excuses for differences in a grid where nothing is wrong with the state of the original: another answer is as good there, or
/// better.
/// </summary>
internal static class GridSameState
{
    private const double NotNoticeablyLarger = 1.02;

    private const string EqualForOriginal = "the tables of the original have the given property at our state, too";
    private const string BothExtrapolate =
        "the saturation curve passes through the cell of the state, so both libraries extrapolate from others";

    /// <summary>Where we refuse a derivative. This can also happen where the state of the original is wrong.</summary>
    public static readonly TableExcuse UselessDerivative =
        new("grid: we refuse a derivative, and that of the original is wrong by 10 %", IsUselessWhereWeRefuse)
        {
            Verdict = Verdict.OriginalLessExact,
        };

    public static readonly TableExcuse[] All =
    [
        new("grid: between two Taylor series, and the original has our value beside it", GridStates.IsBetweenSeries)
        {
            Note = "the state is between two Taylor series",
        },
        new("grid: the original has the given property and our value at our state", IsEquallyGoodSolution)
        {
            Note = EqualForOriginal,
        },
        new("grid: the original refuses a state that its table of temperature has", GridSpecialStates.HasOriginalOurStateInOtherTable)
        {
            Note = "for the temperature of our state, the original has the given property and our value",
        },
        new("grid: same state in a mixed cell next to the critical point, and only the corrected slope differs",
            GridSpecialStates.IsCorrectedSlope)
        {
            Note = BothExtrapolate, IsUnchecked = (_, _) => true,
        },
        new("grid: last points of the saturation curve, error up to 10 % or 1.5 times that of the original", GridErrors.IsAtEndOfCurve)
        {
            Note = "the last points before the critical one are too far apart, so the tables of both libraries are wrong",
            IsUnchecked = (_, _) => true,
        },
        new("grid: mixed cell, and both differ by less than 5e-5, or 1.5e-3 for derivatives and entropy", IsMagnifiedRounding)
        {
            Note = BothExtrapolate, IsUnchecked = IsWorse,
        },
        new("grid: mixed cell, and both extrapolate from different ones, error up to 10 %, or 30 % for derivatives", IsOtherExtrapolation)
        {
            Note = BothExtrapolate, IsUnchecked = IsWorse,
        },
        new("grid: derivative with an error up to 1e-5, a third of that of the original", IsLessExactDerivative)
        {
            Verdict = Verdict.OriginalLessExact,
        },
        new("grid: the original is wrong by 1 %, and we are not worse", IsLessUseless) { Verdict = Verdict.OriginalLessExact },
        new("grid: derivative, the original is wrong by 0.2 %, and we are better", IsBetterDerivative)
        {
            Verdict = Verdict.OriginalLessExact,
        },
        new("grid: not more than follows from the errors at the points of the original", ArePointsLessExact)
        {
            Verdict = Verdict.OriginalLessExact,
        },
        UselessDerivative,
        new("grid: pressure derivative of a cold liquid, error up to 10 %, a third of that of the original", IsLuckierNoise)
        {
            Verdict = Verdict.OriginalLessExact,
        },
        new("grid: pressure derivative of a cold liquid, and rounding explains the difference", IsNoise)
        {
            Note = "the density hardly depends on the pressure", IsUnchecked = IsWorseAtOurState,
        },
    ];

    /// <summary>
    /// If both have the same state, extrapolation only magnifies the last digits of its points. Derivatives, and the entropy of a
    /// thin gas, differ a little more if two formulas happen to agree in everything else.
    /// </summary>
    private static bool IsMagnifiedRounding(Finding finding, TableEvidence evidence)
    {
        const double MagnifiedRounding = 5e-5;
        const double DifferenceOfFormulas = 1.5e-3;
        string output = evidence.Question.Output;
        double magnified = GridErrors.IsPrecise(output) && output is not ("Smolar" or "Smass")
            ? MagnifiedRounding
            : DifferenceOfFormulas;
        return DifferenceOf(finding, evidence) <= magnified && GridErrors.IsCellMixed(evidence);
    }

    private static bool IsOtherExtrapolation(Finding finding, TableEvidence evidence) =>
        GridErrors.AreBothExtrapolated(finding, evidence) && !GridStates.HasOriginalOurState(evidence);

    /// <summary>
    /// Whether the original is far from the right value, and we are nearer. No small grid has the peak of the conductivity at the
    /// critical point.
    /// </summary>
    private static bool IsLessUseless(Finding finding, TableEvidence evidence) =>
        evidence.ErrorOf(finding.Original) is >= GridErrors.UselessValue and < double.PositiveInfinity and var originalError
        && evidence.ErrorOf(finding.Ours) <= NotNoticeablyLarger * originalError;

    private static bool IsBetterDerivative(Finding finding, TableEvidence evidence) =>
        !GridErrors.IsPrecise(evidence.Question.Output)
        && evidence.ErrorOf(finding.Original) is >= GridErrors.UsualError and < double.PositiveInfinity and var originalError
        && evidence.ErrorOf(finding.Ours) <= originalError;

    /// <summary>
    /// Whether only noise is left of the derivative, and we are luckier than the original.
    /// </summary>
    private static bool IsLuckierNoise(Finding finding, TableEvidence evidence)
    {
        double ourError = GridErrors.ErrorAtOurState(finding.Ours, evidence);
        return IsOnlyRounding(finding, evidence)
            && ourError <= GridErrors.LargestError
            && !(ourError > GridErrors.ErrorAtOurState(finding.Original, evidence) / GridTablesJudge.ClearlySmaller);
    }

    /// <summary>Whether only noise is left of the derivative, and it is as large as the difference.</summary>
    private static bool IsNoise(Finding finding, TableEvidence evidence) => IsOnlyRounding(finding, evidence)
        && DifferenceOf(finding, evidence) <= TableTolerance.RoundingOfPressureDerivative(evidence);

    private static bool IsOnlyRounding(Finding finding, TableEvidence evidence) => finding.Ours.IsValue
        && TableTolerance.RoundingOfPressureDerivative(evidence) > TableTolerance.LargestRounding;

    private static double DifferenceOf(Finding finding, TableEvidence evidence) =>
        evidence.Difference(evidence.Question.Output, finding.Original.ValueOrNull, finding.Ours.ValueOrNull);

    private static bool IsWorse(Finding finding, TableEvidence evidence) =>
        evidence.ErrorOf(finding.Ours) > evidence.ErrorOf(finding.Original);

    private static bool IsWorseAtOurState(Finding finding, TableEvidence evidence) =>
        GridErrors.ErrorAtOurState(finding.Ours, evidence) > GridErrors.ErrorAtOurState(finding.Original, evidence);

    /// <summary>
    /// Whether we refuse a single property because the points of the table are too far apart for it, and the answer of the original
    /// shows that they are: it is so wrong that no small error of a table can be the reason.
    /// </summary>
    private static bool IsUselessWhereWeRefuse(Finding finding, TableEvidence evidence) =>
        !finding.Ours.IsValue
        && !GridErrors.IsPrecise(evidence.Question.Output)
        && GridErrors.ErrorAtOurState(finding.Original, evidence) >= GridErrors.LargestError;

    /// <summary>
    /// Whether the difference is not larger than what follows from errors at the points of the original's table.
    /// </summary>
    private static bool ArePointsLessExact(Finding finding, TableEvidence evidence)
    {
        const double LossOfDerivative = 10;
        if (!finding.Original.IsValue || !finding.Ours.IsValue
            || GridStates.DirectInputs(evidence, evidence.Right) is not { } right || right.Has("T"))
        {
            return false;
        }

        // The enthalpy of a liquid changes with pressure by about its molar volume.
        (double ofEnthalpy, double ofDensity) = new TableCell(evidence.At(right)).ErrorOfPoints();
        double error = Math.Max(ofEnthalpy, ofDensity);
        double effectOfPressure = evidence.Right("P") / evidence.Right("Dmolar")
            / TableTolerance.NaturalSizeOf("Hmolar", evidence) ?? double.PositiveInfinity;
        double allowed = TableTolerance.IsStored(evidence.Question.Output)
            ? error
            : LossOfDerivative * (error + ofEnthalpy / effectOfPressure)
                + TableTolerance.RoundingOfPressureDerivative(evidence, 2 * ofDensity);
        return evidence.Difference(evidence.Question.Output, finding.Original.Value, finding.Ours.Value) <= allowed;
    }

    /// <summary>
    /// The original solves its equations only to about eight digits. Differences between neighbouring points are known with fewer
    /// digits, and then those of our tables are nearly right and clearly better.
    /// </summary>
    private static bool IsLessExactDerivative(Finding finding, TableEvidence evidence)
    {
        const double NearlyRight = 1e-5;
        double ourError = evidence.ErrorOf(finding.Ours);
        return !TableTolerance.IsStored(evidence.Question.Output)
            && ourError <= NearlyRight
            && ourError <= evidence.ErrorOf(finding.Original) / GridTablesJudge.ClearlySmaller;
    }

    /// <summary>
    /// The pressure of a cold liquid is not known better than its density, and the original solves its equations only to about
    /// eight digits. Whether its tables have the given property at our state just as exactly, and our answer too. Ours must not
    /// be a worse solution, for example one in the wrong place of the table.
    /// </summary>
    private static bool IsEquallyGoodSolution(Finding finding, TableEvidence evidence)
    {
        const double SameValue = 1e-8;
        const double NotWorse = 1.5;
        const double ErrorOfGoodCell = 1e-6;
        if (!finding.Ours.IsValue || evidence.Inputs.HasQuality
            || GridStates.DirectInputs(evidence, evidence.Ours) is not { } direct)
        {
            return false;
        }

        string output = evidence.Question.Output;
        (string name, double wanted) = GridStates.SearchedProperty(evidence.Inputs);
        TableEvidence state = evidence.At(direct);
        double largestError = Math.Max(ErrorOfGoodCell, NotWorse * evidence.ErrorOf(finding.Original));
        return evidence.Difference(name, wanted, state.Original(name)) <= SameValue
            && evidence.Difference(output, finding.Ours.Value, state.Original(output)) <= SameValue
            && (evidence.ErrorOf(finding.Ours) <= largestError
                || (!TableTolerance.IsStored(output) && IsNearerInDensity(evidence))
                || evidence.Difference(name, wanted, state.Right(name)) <= ErrorOfGoodCell
                || GridErrors.IsRoughCriticalState(evidence));
    }

    /// <summary>Derivatives of small tables near the critical point are useless, even if the state is right.</summary>
    private static bool IsNearerInDensity(TableEvidence evidence)
    {
        double? right = evidence.Right("Dmolar");
        return evidence.Difference("Dmolar", right, evidence.Ours("Dmolar"))
            <= evidence.Difference("Dmolar", right, evidence.Original("Dmolar"));
    }
}
