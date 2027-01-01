using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>The outcome of one comparison.</summary>
internal enum Verdict
{
    // ---- The libraries agree. ----

    /// <summary>Both gave the same number within the tolerance.</summary>
    SameValue,

    /// <summary>Both declined to answer.</summary>
    BothRefuse,

    /// <summary>
    /// The original has no model for this property, but we have an additional one: see <see cref="AddedModels"/>. There is nothing
    /// to compare.
    /// </summary>
    Addition,

    // ---- They differ, and the original is shown to be the reason. ----

    /// <summary>The difference matches an entry in <see cref="KnownDefects"/>.</summary>
    KnownDefect,

    /// <summary>Our state fits the inputs at least as well, according to the original's own equations.</summary>
    OriginalLessExact,

    /// <summary>The original changes its own answer just as much when the last digits of the inputs change.</summary>
    OriginalUnsteady,

    /// <summary>The answer depends on the last digit of a difference between large numbers.</summary>
    LastDigitDecides,

    // ---- They differ, and we have to look into it. ----

    /// <summary>Both gave a number, but not the same one.</summary>
    DifferentValue,

    /// <summary>The original answers, we refuse.</summary>
    MissingAnswer,

    /// <summary>We answer, the original refuses.</summary>
    ExtraAnswer,

    /// <summary>Our library crashed or returned NaN or infinity.</summary>
    BrokenAnswer,
}

/// <summary>One comparison with everything needed to repeat and to understand it.</summary>
/// <param name="Case">The question and where it came from.</param>
/// <param name="Original">What the original replied.</param>
/// <param name="Ours">What our library replied.</param>
/// <param name="Verdict">The outcome.</param>
/// <param name="Severity">
/// The difference divided by the allowed difference. Infinite when only one side gave a number.
/// </param>
/// <param name="Note">Helps to understand the difference; may be empty.</param>
internal sealed record Finding(
    Case Case, Answer Original, Answer Ours, Verdict Verdict, double Severity = 0, string Note = "")
{
    /// <summary>
    /// Compares two answers before anybody looks for the reason of a difference. The verdict is an agreement or a failure.
    /// </summary>
    /// <param name="case">The question.</param>
    /// <param name="original">What the original replied.</param>
    /// <param name="ours">What our library replied.</param>
    /// <param name="toleranceFor">Returns the allowed difference. It is only asked if there are two values.</param>
    public static Finding Compare(Case @case, Answer original, Answer ours, Func<Question, Tolerance> toleranceFor)
    {
        Finding Conclude(Verdict verdict, double severity = double.PositiveInfinity) =>
            new(@case, original, ours, verdict, severity);

        switch (original.IsValue, ours.Kind)
        {
            case (_, AnswerKind.Broken):
                return Conclude(Verdict.BrokenAnswer);
            case (false, AnswerKind.Refusal):
                return Conclude(Verdict.BothRefuse, 0);
            case (true, AnswerKind.Refusal):
                return Conclude(Verdict.MissingAnswer);
            case (false, AnswerKind.Value) when AddedModels.IsMissingIn(original):
                return Conclude(Verdict.Addition, 0);
            case (false, AnswerKind.Value):
                return Conclude(Verdict.ExtraAnswer);
            default:
                double severity = toleranceFor(@case.Question).Severity(original.Value, ours.Value);
                return Conclude(severity <= 1 ? Verdict.SameValue : Verdict.DifferentValue, severity);
        }
    }

    /// <summary>The known defect that explains the difference, if there is one.</summary>
    public KnownDefect? Defect { get; init; }

    /// <summary>
    /// Whether nobody could tell if our value is right: the original is wrong here, and it offers no other way to the
    /// right value. We only know that our state has the given properties according to our own equations.
    /// </summary>
    public bool IsUnchecked { get; init; }

    /// <summary>
    /// The name of the <see cref="TableExcuse"/> that was accepted, or empty. Only the judges of tables have such names.
    /// </summary>
    public string Excuse { get; init; } = "";

    public bool IsFailure => Verdict >= Verdict.DifferentValue;

    /// <summary>Whether the original may be the reason of a failure. It cannot be if our library crashed.</summary>
    public bool MayHaveExcuse => IsFailure && Verdict != Verdict.BrokenAnswer;

    /// <summary>Agreement is counted, but there is nothing to show about it.</summary>
    public bool IsAgreement => Verdict <= Verdict.Addition;

    /// <summary>The same comparison, but the original is shown to be wrong.</summary>
    public Finding ExplainedBy(KnownDefect defect, string note) =>
        this with { Verdict = Verdict.KnownDefect, Defect = defect, Note = note };
}
