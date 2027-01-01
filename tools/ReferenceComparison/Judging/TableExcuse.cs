namespace ReferenceComparison.Judging;

/// <summary>A question about a difference between two tables that can be answered with yes or no.</summary>
internal delegate bool TableCondition(Finding finding, TableEvidence evidence);

/// <summary>
/// One reason why a difference between the tables of both libraries is not an error of ours. The judges are ordered lists of
/// them, and the first one that applies counts. Whatever no excuse accepts is a failure.
/// </summary>
/// <remarks>
/// The report counts how often each one was used, see <see cref="Finding.Excuse"/>. One that is never used can be removed.
/// </remarks>
/// <param name="Name">Tells the reason in a few words. No other excuse has the same name.</param>
/// <param name="Applies">Whether it explains a difference. It must be narrow, and limit our error where something is known about it.</param>
internal sealed record TableExcuse(string Name, TableCondition Applies)
{
    /// <summary>What the difference is. If there is a <see cref="Defect"/>, it is always a known defect.</summary>
    public Verdict Verdict { get; init; } = Verdict.LastDigitDecides;

    /// <summary>Helps to understand the finding.</summary>
    public string Note { get; init; } = "";

    /// <summary>Returns the error of the original that is the reason.</summary>
    public Func<TableEvidence, KnownDefect?> Defect { get; init; } = _ => null;

    /// <summary>Whether nobody could tell if our value is right, see <see cref="Finding.IsUnchecked"/>.</summary>
    public TableCondition IsUnchecked { get; init; } = (_, _) => false;

    /// <summary>Explains a difference with the first excuse that applies, or returns null if there is none.</summary>
    public static Finding? Explain(IEnumerable<TableExcuse> excuses, Finding finding, TableEvidence evidence) =>
        excuses.FirstOrDefault(excuse => excuse.Applies(finding, evidence))?.ApplyTo(finding, evidence);

    private Finding ApplyTo(Finding finding, TableEvidence evidence)
    {
        Finding explained = Defect(evidence) is { } defect
            ? finding.ExplainedBy(defect, Note)
            : finding with { Verdict = Verdict, Note = Note };
        return explained with { Excuse = Name, IsUnchecked = IsUnchecked(finding, evidence) };
    }
}
