using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Excuses for states of a grid where the original returns something impossible, for example a negative temperature, or nothing at
/// all. The equations must show that our state is the right one.
/// </summary>
internal static class GridImpossibleStates
{
    private static readonly KnownDefect s_unstable = new(
        "09-2.9b", "The search ends at a temperature with a negative heat capacity, although there is another one");

    private static readonly KnownDefect s_notFound = new("03-20", "Some states are not found although they exist");

    /// <summary>These come before all rules that ask whether the original is right, because it solves the equation in a wrong place.</summary>
    public static readonly TableExcuse[] All =
    [
        new("grid, impossible state: the original has a negative heat capacity, ours is right up to 0.2 %, or 10 % for derivatives",
            IsStableInsteadOfUnstable)
        {
            Defect = _ => s_unstable, Note = "our value is right",
        },
        new("grid, impossible state: temperature or pressure outside of the table, ours is right up to 0.5 %, or 10 % for derivatives",
            (finding, evidence) => IsRightInsteadOfImpossible(finding, evidence, GridErrors.LargestError))
        {
            Defect = GridStateDefects.Find, Note = "our value is right",
        },
        new("grid, impossible state or none: cold liquid, right at our pressure up to 0.2 %, or 10 % for derivatives",
            (finding, evidence) => IsRightColdLiquid(finding, evidence, GridErrors.LargestError))
        {
            Defect = GridStateDefects.Find,
            Note = "our state is right, as far as the pressure can be known",
            IsUnchecked = (finding, evidence) => evidence.Question.Output == "P" && evidence.ErrorOf(finding.Ours) > GridErrors.LargestError,
        },
        new("grid, impossible state or none: such a right state of ours, but the error of a derivative is up to 30 %",
            (finding, evidence) => GridErrors.MayBeUseless(evidence.Question.Output)
                && (IsRightInsteadOfImpossible(finding, evidence, GridErrors.LargestCriticalError)
                    || IsRightColdLiquid(finding, evidence, GridErrors.LargestCriticalError)))
        {
            Defect = GridStateDefects.Find, Note = "the state of the original is wrong", IsUnchecked = (_, _) => true,
        },
        new("grid: the original cannot search the last interval of its saturation curve, our pressure is right up to 1e-4", IsInLastInterval)
        {
            Defect = _ => s_notFound,
            Note = "our pressure is right, but the density changes too fast for a small table",
            IsUnchecked = (_, evidence) => evidence.Question.Output is not ("T" or "P"),
        },
    ];

    /// <summary>
    /// Some cubic equations have a second solution at thousands of kelvins, where the heat capacity is negative. Such a fluid is not
    /// stable. The equation must have the given property at our temperature, too.
    /// </summary>
    private static bool IsStableInsteadOfUnstable(Finding finding, TableEvidence evidence)
    {
        const double SameSolution = 1e-5;
        const string HeatCapacity = "Cpmolar";
        if (!finding.Ours.IsValue || evidence.Inputs.HasQuality
            || !(StateAt(evidence, evidence.Original)?.Right(HeatCapacity) < 0)
            || StateAt(evidence, evidence.Ours) is not { } ours)
        {
            return false;
        }

        (string name, double wanted) = GridStates.SearchedProperty(evidence.Inputs);
        string output = evidence.Question.Output;
        return ours.Right(HeatCapacity) > 0
            && evidence.Difference(name, wanted, ours.Right(name)) <= SameSolution
            && evidence.Difference(output, ours.RightFromUs(output), finding.Ours.Value)
                <= (GridErrors.IsPrecise(output) ? GridErrors.UsualError : GridErrors.LargestError);
    }

    /// <summary>Whether the original finds a state for a pressure that cannot exist, and ours is that of the equations.</summary>
    private static bool IsRightInsteadOfImpossible(Finding finding, TableEvidence evidence, double largestErrorOfDerivative)
    {
        if (!evidence.Inputs.Has("P") || !IsImpossible(evidence))
        {
            return false;
        }

        double largestError = GridErrors.IsPrecise(evidence.Question.Output) ? GridErrors.LargestErrorBesideCurve : largestErrorOfDerivative;
        return GridStates.IsOurStateRightUpTo(GridErrors.LargestErrorBesideCurve, evidence)
            && (evidence.Question.Output == "Phase"
                ? finding.Ours.ValueOrNull == evidence.Right("Phase")
                : ErrorHereOrAtOurPlace(finding, evidence) <= largestError);
    }

    /// <summary>Whether the temperature or the pressure of the original is not positive, or not in the table at all.</summary>
    private static bool IsImpossible(TableEvidence evidence)
    {
        const double EndOfTable = 1.5; // Tables end at 1.499 times the highest temperature of the equation.
        return evidence.Original("T") <= 0 || evidence.Original("P") <= 0
            || evidence.Original("T") > EndOfTable * evidence.At(Inputs.None).Right("T_max");
    }

    /// <summary>
    /// The density and the entropy of a cold liquid hardly depend on the pressure, so the smallest error of a table changes the
    /// pressure a lot. Nobody can find it more exactly. So the equations are asked at our temperature and pressure: they must have
    /// the given property and our answer there. Everything that does not depend on the pressure must be right as it is.
    /// </summary>
    private static bool IsRightColdLiquid(Finding finding, TableEvidence evidence, double largestErrorOfDerivative)
    {
        const double SameValue = 1e-4;
        if (!finding.Ours.IsValue || !evidence.Inputs.Has("T") || evidence.Inputs.HasQuality
            || !IsWrongColdLiquid(evidence) || !IsLiquid(evidence)
            || StateAt(evidence, evidence.Ours) is not { } ours)
        {
            return false;
        }

        (string name, double wanted) = GridStates.SearchedProperty(evidence.Inputs);
        bool isStateRight = evidence.Ours("P") > 0
            && evidence.Difference(name, wanted, ours.Right(name)) <= SameValue
            && new[] { "Dmolar", "Smolar", "Umolar" }.All(output =>
                evidence.Difference(output, evidence.Right(output), evidence.Ours(output)) <= GridErrors.UsualError);
        return isStateRight && evidence.Question.Output switch
        {
            "P" => true, // The equations have the given property at this pressure. If it is far off, it counts as unchecked.
            "Phase" or "Q" => true, // IsLiquid has checked both.
            var output => ErrorHereOrAtOurPlace(finding, evidence)
                <= (GridErrors.IsPrecise(output) ? GridErrors.UsualError : largestErrorOfDerivative),
        };
    }

    /// <summary>Whether the original has no state or an impossible one where the equations have a liquid.</summary>
    private static bool IsWrongColdLiquid(TableEvidence evidence) =>
        evidence.Right("Phase") == Phases.Liquid
        && (evidence.Original("P") is not > 0
            || new[] { "Dmolar", "Smolar" }.Any(output =>
                evidence.Difference(output, evidence.Right(output), evidence.Original(output)) >= GridErrors.UselessValue));

    /// <summary>Whether we have a liquid. It may just begin to boil, because its pressure is not known well.</summary>
    private static bool IsLiquid(TableEvidence evidence) =>
        evidence.Ours("Phase") == Phases.Liquid || (evidence.Ours("Phase") == Phases.TwoPhase && evidence.Ours("Q") == 0);

    /// <summary>
    /// Just before the critical point the density of a boiling fluid changes very fast, and for SES36 the equation itself has a jump
    /// there. Derivatives along the curve have no right value then, so they are not compared.
    /// </summary>
    private static bool IsInLastInterval(Finding finding, TableEvidence evidence)
    {
        const double SamePressure = 1e-4;
        bool isAlongCurve = evidence.Question.Output.EndsWith("|sigma", StringComparison.Ordinal);
        return evidence.Inputs.HasQuality
            && !finding.Original.IsValue
            && finding.Original.Message.Contains("Unable to bisect segmented vector", StringComparison.Ordinal)
            && finding.Ours.IsValue
            && ErrorOf("P") <= SamePressure && ErrorOf("T") <= SamePressure
            && ErrorOf("Dmolar") <= GridErrors.LargestCriticalError
            && (isAlongCurve || GridErrors.ErrorAtOurState(finding.Ours, evidence) <= GridErrors.LargestCriticalError);

        double ErrorOf(string output) => evidence.Difference(output, evidence.Reference(output), evidence.Ours(output));
    }

    /// <summary>
    /// The error of our answer compared with the equations at the given state, or at our own temperature and pressure if it is smaller
    /// there. The enthalpy of a cold liquid, for example, contains the pressure. A liquid that just begins to boil also has derivatives
    /// along the saturation curve.
    /// </summary>
    private static double ErrorHereOrAtOurPlace(Finding finding, TableEvidence evidence)
    {
        TableEvidence? boiling = evidence.Ours("Phase") == Phases.TwoPhase && evidence.Ours("T") is { } temperature
            ? evidence.At(new Inputs("T", temperature, "Q", 0))
            : null;
        return new[] { evidence, StateAt(evidence, evidence.Ours), boiling }
            .Select(state => state?.ErrorOf(finding.Ours) ?? double.NaN)
            .Where(error => !double.IsNaN(error))
            .DefaultIfEmpty(double.NaN)
            .Min();
    }

    /// <summary>The state with the temperature and pressure that a library has found. A liquid is named, in case it just begins to boil.</summary>
    private static TableEvidence? StateAt(TableEvidence evidence, Func<string, double?> found) =>
        found("T") is { } temperature && found("P") is { } pressure
            ? evidence.At(new Inputs("T", temperature, "P", pressure, evidence.Right("Phase") == Phases.Liquid ? "liquid" : null))
            : null;
}
