using ReferenceComparison.Judging;

namespace ReferenceComparison.Reporting;

/// <summary>Puts findings into words, the same way on the screen and in the report file.</summary>
internal static class Wording
{
    public static string Of(Verdict verdict) => verdict switch
    {
        Verdict.SameValue => "same value",
        Verdict.BothRefuse => "both refuse",
        Verdict.Addition => "only we have a model",
        Verdict.KnownDefect => "known defect of the original",
        Verdict.OriginalLessExact => "original solved less exactly",
        Verdict.OriginalUnsteady => "original scatters as much",
        Verdict.LastDigitDecides => "only the last digit decides",
        Verdict.DifferentValue => "DIFFERENT VALUE",
        Verdict.MissingAnswer => "ONLY THE ORIGINAL ANSWERS",
        Verdict.ExtraAnswer => "ONLY WE ANSWER",
        Verdict.BrokenAnswer => "WE CRASH OR RETURN NaN",
        _ => throw new ArgumentOutOfRangeException(nameof(verdict)),
    };

    /// <summary>The heading of a narrow column. Failures are in capital letters.</summary>
    public static string ShortFor(Verdict verdict) => verdict switch
    {
        Verdict.SameValue => "same",
        Verdict.BothRefuse => "refused",
        Verdict.Addition => "addition",
        Verdict.KnownDefect => "defect",
        Verdict.OriginalLessExact => "inexact",
        Verdict.OriginalUnsteady => "unsteady",
        Verdict.LastDigitDecides => "rounding",
        Verdict.DifferentValue => "DIFFERS",
        Verdict.MissingAnswer => "MISSING",
        Verdict.ExtraAnswer => "EXTRA",
        Verdict.BrokenAnswer => "BROKEN",
        _ => throw new ArgumentOutOfRangeException(nameof(verdict)),
    };

    /// <summary>The size of a difference, such as "3.1E-08 relative, 310 x the tolerance".</summary>
    public static string DifferenceOf(Finding finding)
    {
        if (!finding.Original.IsValue || !finding.Ours.IsValue)
        {
            return "one side without a value";
        }

        double difference = finding.Ours.Value - finding.Original.Value;
        string size = finding.Original.Value == 0
            ? $"{difference:0.0E+00} absolute"
            : $"{difference / Math.Abs(finding.Original.Value):0.0E+00} relative";
        return double.IsFinite(finding.Severity)
            ? $"{size}, {finding.Severity:G3} x the tolerance"
            : $"{size}, must be equal";
    }
}
