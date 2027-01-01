using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>Puts one question to both libraries and decides what the two answers mean.</summary>
internal sealed class Judge(FluidUnderTest fluid, ILibrary original, ILibrary ours, Tolerances tolerances)
{
    /// <summary>
    /// How well our answer has to agree with the state that a question was made from, or with the repaired value of a
    /// defect. That comes from a second route through the original, so it is not known to the last digit.
    /// </summary>
    private const double RightValuePrecision = 1e-6;

    private readonly SecondOpinion _secondOpinion = new(
        original, ours, tolerances, new Confirmation(fluid, original, ours, tolerances));

    private readonly Confirmation _confirmation = new(fluid, original, ours, tolerances);

    public Finding Examine(Case @case) => Compare(@case, original.Ask(@case.Question), ours.Ask(@case.Question));

    private Finding Compare(Case @case, Answer originalAnswer, Answer ourAnswer)
    {
        Finding finding = Finding.Compare(@case, originalAnswer, ourAnswer, tolerances.For);
        return finding.MayHaveExcuse ? Explain(finding) : finding;
    }

    /// <summary>Looks for a reason on the side of the original. Without one the disagreement stands.</summary>
    private Finding Explain(Finding disagreement)
    {
        Question question = disagreement.Case.Question;
        bool oneRefuses = !disagreement.Original.IsValue || !disagreement.Ours.IsValue;
        if (oneRefuses && _secondOpinion.IsExactlySaturated(question))
        {
            return disagreement with { Verdict = Verdict.LastDigitDecides };
        }

        var evidence = new Evidence(
            fluid, question, disagreement.Original, disagreement.Ours, original, ours, disagreement.Case.KnownValue);
        if (KnownDefects.Of(fluid).FirstOrDefault(defect => defect.Explains(evidence)) is { } defect)
        {
            return ExplainByDefect(disagreement, evidence, defect);
        }

        bool originalGaveUp = disagreement.Case.KnownValue is not null
            || KnownDefects.IsFailureOfSearch(disagreement.Original.Message);
        if (KnownDefects.StateNotFound.Explains(evidence) && originalGaveUp && IsRight(disagreement))
        {
            return disagreement.ExplainedBy(KnownDefects.StateNotFound, "our value is right");
        }

        return _secondOpinion.Examine(evidence) is { } verdict ? disagreement with { Verdict = verdict }
            : OriginalMissesItsOwnState(disagreement, evidence) ? disagreement with { Verdict = Verdict.OriginalLessExact }
            : disagreement with { Note = CompareWithKnownValue(disagreement) };
    }

    /// <summary>
    /// Whether the original comes close to the state that it gave the inputs for, but only we find it. In a very thin
    /// gas, for example, the internal energy hardly depends on the density, so a search must be very exact. And in a
    /// cold liquid the smallest amount of vapour takes much space, although the temperature is nearly right.
    /// </summary>
    private bool OriginalMissesItsOwnState(Finding disagreement, Evidence evidence)
    {
        const double SimilarDensity = 1e-2;
        const double SameTemperature = 1e-5;
        Question question = disagreement.Case.Question;
        bool IsNearOurs(string output, double limit) =>
            Math.Abs(evidence.Ask(output) / evidence.AskUs(output) - 1 ?? 1) <= limit;
        return disagreement.Original.IsValue && disagreement.Ours.IsValue
            && KnownValueOf(disagreement) is { } known
            && IsClose(question, known, disagreement.Ours.Value)
            && !IsClose(question, known, disagreement.Original.Value)
            && (question.Inputs.Has("T") ? IsNearOurs("Dmolar", SimilarDensity) : IsNearOurs("T", SameTemperature));
    }

    /// <summary>
    /// Whether our value belongs to the state that the question was made from, or to another state for which the
    /// original confirms that it has the given properties.
    /// </summary>
    private bool IsRight(Finding disagreement)
    {
        Question question = disagreement.Case.Question;
        if (LowLevelOutputs.IsAncillary(question.Output))
        {
            return false; // It belongs to no state.
        }

        double ourValue = disagreement.Ours.Value;
        return (KnownValueOf(disagreement) is { } known && IsClose(question, known, ourValue))
            || _confirmation.ByOriginal(question, ourValue);
    }

    private Finding ExplainByDefect(Finding disagreement, Evidence evidence, DefectRule defect)
    {
        Finding explained = disagreement with { Verdict = Verdict.KnownDefect, Defect = defect };
        if (disagreement.Ours.IsValue && IsRight(disagreement))
        {
            return explained with { Note = "our value is right" };
        }

        if (defect.SameQuestion?.Invoke(evidence) is { } sameQuestion)
        {
            return ExplainBySameQuestion(explained, sameQuestion);
        }

        if (!disagreement.Ours.IsValue)
        {
            return defect.RefusalIsRight
                ? explained with { Note = "we refuse, which is right" }
                : disagreement with { Note = $"{defect.Reference} applies, but refusing does not repair it" };
        }

        double? repaired = defect.RepairedValue(evidence)
            ?? (defect.HasSeveralSolutions ? null : KnownValueOf(disagreement));

        if (repaired is null)
        {
            return _confirmation.ByOurselves(disagreement.Case.Question)
                ? explained with
                {
                    IsUnchecked = true,
                    Note = "our value was not checked, because the right one is not known here",
                }
                : disagreement with { Note = $"{defect.Reference} applies, but our state does not fit to the inputs" };
        }

        // A repaired defect must give the right value, not just another one.
        return IsRepaired(evidence, defect, repaired.Value, disagreement.Ours.Value)
            ? explained with { Note = "our value is right" }
            : disagreement with { Note = $"{defect.Reference} applies, but our value should be {repaired:R}" };
    }

    /// <summary>Judges our answer as if the question had been asked in the way that the original understands.</summary>
    private Finding ExplainBySameQuestion(Finding explained, Question sameQuestion)
    {
        Case sameCase = explained.Case with { Question = sameQuestion };
        Finding judged = Compare(sameCase, original.Ask(sameQuestion), explained.Ours);
        return judged.IsFailure
            ? judged with { Case = explained.Case, Note = $"{explained.Defect!.Reference} applies. {judged.Note}" }
            : explained with { Note = "our value is right" };
    }

    /// <summary>
    /// The value of the state that the question was made from. The original marks the quality of a single phase with
    /// different numbers, see 03-14.1; here it is always -1.
    /// </summary>
    private static double? KnownValueOf(Finding finding) =>
        finding.Case is { Question.Output: "Q", KnownValue: < 0 or > 1 } ? -1 : finding.Case.KnownValue;

    private string CompareWithKnownValue(Finding disagreement)
    {
        if (KnownValueOf(disagreement) is not { } known)
        {
            return "";
        }

        Question question = disagreement.Case.Question;
        bool oursFits = disagreement.Ours.IsValue && IsClose(question, known, disagreement.Ours.Value);
        bool originalFits = disagreement.Original.IsValue && IsClose(question, known, disagreement.Original.Value);
        return (originalFits, oursFits) switch
        {
            (true, false) => $"the original is right: the state was made with {known:R}",
            (false, true) => $"we are right: the state was made with {known:R}",
            (false, false) => $"nobody is right: the state was made with {known:R}",
            _ => "",
        };
    }

    private bool IsClose(Question question, double right, double value) =>
        new Tolerance(RightValuePrecision, tolerances.For(question).NaturalSize).Severity(right, value) <= 1;

    private bool IsRepaired(Evidence evidence, DefectRule defect, double right, double value)
    {
        double naturalSize = Math.Max(tolerances.For(evidence.Question).NaturalSize, defect.NaturalSize(evidence));
        return new Tolerance(RightValuePrecision, naturalSize).Severity(right, value) <= 1;
    }
}
