using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// How large our error may be in a grid if the original has the wrong state. Then the equations are the only reference left, and
/// no small table agrees with them exactly.
/// </summary>
/// <remarks>
/// Errors are relative to the equations. Derivatives, viscosity and conductivity are interpolated with less precision, so they have
/// limits of their own.
/// </remarks>
internal static class GridErrorLimits
{
    private const string WrongState = "grid, wrong state: ";

    /// <summary>What both libraries return for the quality of a single phase.</summary>
    private const double NoQuality = -1;

    /// <summary>The situations in which an error is accepted, each with the largest one.</summary>
    public static IReadOnlyList<TableExcuse> All { get; } =
    [
        ForPhase("a liquid that the equations call frozen", (_, evidence, _) => GridErrors.IsFrozen(evidence)),
        ForPhase("phase, the same as that of the equations", (_, _, error) => error == 0),
        ForPhase("phase of a state on the saturation curve", (finding, evidence, error) =>
            !double.IsNaN(error) && GridErrors.IsOnSaturationCurve(evidence, finding.Ours.Value)),
        ForPhase("phase next to the critical point, fits our temperature and pressure", (_, evidence, error) =>
            !double.IsNaN(error) && GridErrors.IsNearCriticalPoint(evidence)
            && GridErrors.IsPhaseOfOurState(evidence) && GridErrors.IsDensityOnRightSide(evidence)),

        ForValue("not above 1.1 times the error of the original, or 1.5 times for derivatives",
            (_, _, _) => true,
            errors => (errors.IsPrecise ? 1.1 : 1.5) * errors.Original),
        ForValue("both have errors up to 0.2 %, or 10 % for derivatives",
            (_, _, errors) => errors.Original <= UsualErrorOf(errors),
            UsualErrorOf),
        ForValue("up to 0.5 %, or 30 % for derivatives, in a mixed cell, where both extrapolate",
            (finding, evidence, _) => GridErrors.AreBothExtrapolated(finding, evidence),
            errors => errors.IsPrecise ? GridErrors.LargestErrorBesideCurve : GridErrors.LargestCriticalError),
        new(WrongState + "derivative of a boiling fluid, right up to 0.1 % compared with a difference of two states",
            (finding, evidence) => IsRoughInMixedCell(finding, evidence) && IsConfirmedByNeighbours(finding, evidence)),
        new(WrongState + "derivative on the saturation curve, right up to 10 % compared with the saturated phase",
            (finding, evidence) => IsRoughInMixedCell(finding, evidence) && IsThatOfSaturatedPhase(finding, evidence)),
        new(WrongState + "no quality for a state on the saturation curve, which we call a liquid or a gas",
            (finding, evidence) => evidence.Question.Output == "Q"
                && finding.Ours.ValueOrNull == NoQuality
                && GridErrors.IsOnSaturationCurve(evidence, evidence.Ours("Phase") ?? double.NaN)),
        ForValue("up to 1 % in the gap between two Taylor series",
            (_, evidence, _) => GridStates.IsInGapBetweenSeries(evidence),
            _ => GridErrors.UselessValue),
        ForValue("up to 10 % next to the critical point, or 30 % for derivatives",
            (_, evidence, _) => GridErrors.IsNearCriticalPoint(evidence),
            errors => errors.IsPrecise ? GridErrors.LargestError : GridErrors.LargestCriticalError),
    ];

    private static double UsualErrorOf(Errors errors) => errors.IsPrecise ? GridErrors.UsualError : GridErrors.LargestError;

    /// <summary>An excuse for the name of a phase. Its error is 0 if it is right, and NaN if the equations have none.</summary>
    private static TableExcuse ForPhase(string situation, Func<Finding, TableEvidence, double, bool> applies) => new(
        WrongState + situation,
        (finding, evidence) => evidence.Question.Output == "Phase"
            && applies(finding, evidence, OurError(finding, evidence)));

    /// <summary>An excuse for a number.</summary>
    /// <param name="situation">Where such errors occur, and how large they may be.</param>
    /// <param name="applies">Whether the state is in this situation.</param>
    /// <param name="largest">Returns the largest error that is accepted there.</param>
    private static TableExcuse ForValue(
        string situation, Func<Finding, TableEvidence, Errors, bool> applies, Func<Errors, double> largest) => new(
        WrongState + situation,
        (finding, evidence) => ErrorsOf(finding, evidence) is { } errors
            && errors.Ours <= largest(errors)
            && applies(finding, evidence, errors));

    /// <summary>Returns the errors of both libraries, or null if not even the equations have a value.</summary>
    private static Errors? ErrorsOf(Finding finding, TableEvidence evidence)
    {
        double ours = OurError(finding, evidence);
        double original = GridErrors.ErrorAtOurState(finding.Original, evidence);
        return evidence.Question.Output == "Phase" || double.IsNaN(ours) ? null : new Errors(
            ours,
            double.IsNaN(original) ? GridErrors.UselessValue : original, // It has no value where it should have one.
            GridErrors.IsPrecise(evidence.Question.Output));
    }

    /// <summary>
    /// Whether the answer is a derivative, a viscosity or a conductivity in a cell with points of both phases, and that of the
    /// original is wrong or missing. No such value is reliable there, so it needs a proof of its own.
    /// </summary>
    private static bool IsRoughInMixedCell(Finding finding, TableEvidence evidence) =>
        ErrorsOf(finding, evidence) is { IsPrecise: false, Original: >= GridErrors.UselessValue } && GridErrors.IsCellMixed(evidence);

    /// <summary>
    /// The original gives wrong derivatives for a boiling fluid with a cubic equation. But its densities are right, and
    /// the difference between two of them must give our value.
    /// </summary>
    private static bool IsConfirmedByNeighbours(Finding finding, TableEvidence evidence)
    {
        const double Step = 1e-4;
        const double SameValue = 1e-3;
        if (evidence.Question.Output is not ("d(Dmolar)/d(Hmolar)|P" or "d(Dmolar)/d(P)|Hmolar")
            || evidence.Ours("Phase") != Phases.TwoPhase
            || evidence.Ours("P") is not { } pressure || evidence.Ours("Hmolar") is not { } enthalpy)
        {
            return false;
        }

        bool isAtPressure = evidence.Question.Output == "d(Dmolar)/d(Hmolar)|P";
        double step = Step * (isAtPressure ? TableTolerance.NaturalSizeOf("Hmolar", evidence) : pressure);
        double? expected = (DensityBeside(step) - DensityBeside(-step)) / (2 * step);
        return TableEvidence.IsClose(finding.Ours.ValueOrNull, expected, SameValue);

        double? DensityBeside(double distance) => evidence.At(isAtPressure
            ? new Inputs("P", pressure, "Hmolar", enthalpy + distance)
            : new Inputs("P", pressure + distance, "Hmolar", enthalpy)).Right("Dmolar");
    }

    /// <summary>
    /// The equations count a state on the saturation curve to the boiling fluid, which has no speed of sound, for example. We count
    /// it to the liquid or the gas, and then it must have the value of this phase.
    /// </summary>
    private static bool IsThatOfSaturatedPhase(Finding finding, TableEvidence evidence)
    {
        double phase = evidence.Ours("Phase") ?? double.NaN;
        return GridErrors.IsOnSaturationCurve(evidence, phase)
            && evidence.Ours("P") is { } pressure
            && evidence.At(new Inputs("P", pressure, "Q", phase == Phases.Gas ? 1 : 0)).ErrorOf(finding.Ours)
                <= GridErrors.LargestError;
    }

    private static double OurError(Finding finding, TableEvidence evidence) => Math.Min(
        GridErrors.ErrorAtOurState(finding.Ours, evidence), GridErrors.ErrorInTwoPhases(finding.Ours, evidence));

    /// <param name="Ours">Our error relative to the equations.</param>
    /// <param name="Original">The error of the original.</param>
    /// <param name="IsPrecise">Whether the property is in the table together with its derivatives.</param>
    private sealed record Errors(double Ours, double Original, bool IsPrecise);
}
