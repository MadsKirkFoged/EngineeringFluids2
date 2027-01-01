using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>
/// Compares the slope dp/dT of the bubble line or the dew line of a mixture. The slope must be that of the pressures at two
/// temperatures close to each other.
/// </summary>
internal sealed class PhaseBoundarySlope(ILibrary original, ILibrary ours)
{
    /// <summary>The name of the slope in <c>PropsSI</c>, for a vapour quality of 0 or 1.</summary>
    public const string Output = "d(P)/d(T)|sigma";

    /// <param name="case">The question for a slope.</param>
    /// <param name="ofPressure">The outcome for the pressure in the same state.</param>
    /// <param name="tolerance">The allowed difference.</param>
    public Finding Examine(Case @case, Finding ofPressure, Tolerance tolerance)
    {
        const double AccuracyOfDifference = 1e-4;
        Question question = @case.Question;
        Answer theirs = original.Ask(question);
        Answer answer = ours.Ask(question);
        Finding finding = Finding.Compare(@case, theirs, answer, _ => tolerance);
        bool isWrong = answer.IsValue
            && !(Math.Abs(answer.Value / SlopeOfPressures(ours, question) - 1) < AccuracyOfDifference);
        if (!finding.MayHaveExcuse || isWrong)
        {
            return finding;
        }

        if (ofPressure is { Verdict: Verdict.KnownDefect, Defect: { } defect })
        {
            return finding.ExplainedBy(defect, ofPressure.Note);
        }

        bool isLessExact = theirs.IsValue && answer.IsValue
            && (IsLessExact(question, theirs.Value, answer.Value)
                || (ofPressure.Verdict == Verdict.SameValue && IsRoundedMore(question, theirs.Value, answer.Value)));
        return isLessExact ? finding with { Verdict = Verdict.OriginalLessExact } : finding;
    }

    /// <summary>
    /// The original ends its search when the fugacities are equal within about 1e-6. The error of the pressure is much smaller,
    /// but not that of the slope. Then its own pressures have our slope, and not the one that it returns. For SRK with argon,
    /// methyl linolenate, diethyl ether and R245fa, a pressure with an error of 2e-7 comes with a slope with one of 3e-4.
    /// </summary>
    private bool IsLessExact(Question question, double theirs, double answer)
    {
        const double LargestError = 1e-3;
        const double ShareOfError = 0.1;
        double error = Math.Abs(theirs / answer - 1);
        return error < LargestError
            && Math.Abs(SlopeOfPressures(original, question) / answer - 1) < ShareOfError * error;
    }

    /// <summary>
    /// Where the line is nearly level, the errors of the pressures of the original hide even its own slope. Both libraries have
    /// the same pressure there. So for a tiny difference it is enough that our pressures, which are exact to about 1e-13, tell
    /// both slopes apart.
    /// </summary>
    private bool IsRoundedMore(Question question, double theirs, double answer)
    {
        const double LargestError = 1e-5;
        const double ShareOfError = 0.2;
        double error = Math.Abs(theirs / answer - 1);
        return error < LargestError
            && Math.Abs(SlopeOfPressures(ours, question) / answer - 1) < ShareOfError * error;
    }

    /// <summary>
    /// The difference between the pressures at two temperatures. In extreme cold a library may refuse one of them. Then the pressure in
    /// the state itself takes its place, with a smaller step because a difference to one side only is less exact.
    /// </summary>
    private static double SlopeOfPressures(ILibrary library, Question question)
    {
        const double SmallStep = 1e-5; // as a part of the temperature
        const double SmallerStep = 1e-6;
        double temperature = question.Inputs.ValueOf("T");
        double PressureAt(double t) =>
            library.Ask(question.For("P").At(new Inputs("T", t, "Q", question.Inputs.ValueOf("Q")))).ValueOrNull ?? double.NaN;

        double SlopeBetween(double lower, double upper) =>
            (PressureAt(temperature * (1 + upper)) - PressureAt(temperature * (1 + lower))) / ((upper - lower) * temperature);

        (double Lower, double Upper)[] steps = [(-SmallStep, SmallStep), (0, SmallerStep), (-SmallerStep, 0)];
        return steps.Select(step => SlopeBetween(step.Lower, step.Upper)).FirstOrDefault(double.IsFinite, double.NaN);
    }
}
