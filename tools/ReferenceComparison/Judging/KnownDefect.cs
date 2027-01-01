namespace ReferenceComparison.Judging;

/// <summary>A proven error of the original from which we deviate on purpose.</summary>
/// <param name="Reference">
/// Document and section with the proof, for example "03-17.2" for section 17.2 of docs/behaviour/03-pure-flash.md. A
/// letter tells several errors of one section apart. docs/DIFFERENCES.md lists the deviation under the same reference.
/// </param>
/// <param name="Title">What is wrong, in a few words.</param>
internal record KnownDefect(string Reference, string Title);

/// <summary>
/// A known defect together with the rule by which it is recognised. Some judges decide this themselves and need no rule.
/// </summary>
/// <param name="Reference">The section with the proof.</param>
/// <param name="Title">What is wrong, in a few words.</param>
/// <param name="Explains">
/// Tells whether a disagreement is caused by this defect. It must be narrow: whatever it accepts is not a failure.
/// </param>
internal sealed record DefectRule(string Reference, string Title, Func<Evidence, bool> Explains)
    : KnownDefect(Reference, Title)
{
    /// <summary>Calculates the right value another way, or returns null where that is not possible.</summary>
    public Func<Evidence, double?> RepairedValue { get; init; } = _ => null;

    /// <summary>
    /// The size that a value close to zero is measured against, see <see cref="Tolerance.NaturalSize"/>.
    /// </summary>
    public Func<Evidence, double> NaturalSize { get; init; } = _ => 0;

    /// <summary>
    /// Another way to ask for the same thing, which the original answers correctly. Its answer is then judged like any
    /// other.
    /// </summary>
    public Func<Evidence, Question>? SameQuestion { get; init; }

    /// <summary>
    /// Whether the inputs may also fit to another state than the one they were taken from. Then the values of that
    /// state are not used to check ours.
    /// </summary>
    public bool HasSeveralSolutions { get; init; }

    /// <summary>Whether the right thing to do is to refuse, because the original should have refused.</summary>
    public bool RefusalIsRight { get; init; }
}
