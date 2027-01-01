using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>
/// Compares properties of liquid and vapour together. They follow from the temperature and from the density, composition and
/// amount of each phase, so the judge calculates them again for our state with the equation of the original.
/// </summary>
internal sealed class PropertyOfTwoPhases(ILibrary original, ILibrary ours)
{
    private const double GasConstant = 8.31446261815324;

    private static readonly KnownDefect s_noMassQuality = new(
        "10-7.4", "The mass quality of a cubic mixture is refused, although its two phases are known");

    private static readonly KnownDefect s_noEntropy = new(
        "M15", "A trace in one phase becomes a negative mole fraction, and its logarithm in the entropy does not exist");

    private readonly IdealPartError _idealPart = new(original, ours);

    /// <summary>The outputs that this judge knows.</summary>
    public static string[] Outputs { get; } = ["Hmolar", "Smolar", "Umolar", "Phase", "Qmass"];

    /// <param name="case">The question for one of the properties.</param>
    /// <param name="ofState">The outcome for the state itself: for its pressure or its quality.</param>
    public Finding Examine(Case @case, Finding ofState)
    {
        Question question = @case.Question;
        Answer theirs = original.Ask(question);
        Answer answer = ours.Ask(question);
        Finding finding = Finding.Compare(@case, theirs, answer, ToleranceFor);
        if (!finding.MayHaveExcuse)
        {
            return finding;
        }

        bool isIdealPart = false;
        if (answer.IsValue)
        {
            Tolerance tolerance = ToleranceFor(question);
            if (SharpMixture.StateAt(question) is not { } state)
            {
                return finding;
            }

            double withError = _idealPart.AddTo(answer.Value, question.Output, question.Fluid, state);
            if (!(tolerance.Severity(ValueOfOriginal(question, state), withError) <= 1))
            {
                return finding with { Note = "for our state, the equation of the original leads to another value" };
            }

            isIdealPart = withError != answer.Value && theirs.IsValue
                && tolerance.Severity(withError, theirs.Value) <= 1;
        }

        return ofState.Defect is { } defect ? finding.ExplainedBy(defect, ofState.Note)
            : isIdealPart ? finding.ExplainedBy(IdealPartError.Defect, "our value is right")
            : IsMassQualityOfCubicMixture(question, theirs) ? finding.ExplainedBy(s_noMassQuality, "our value is right")
            : IsEntropyWithNegativeFraction(question, theirs) ? finding.ExplainedBy(s_noEntropy, "our value is right")
            : theirs.IsValue && ofState.Verdict == Verdict.OriginalLessExact ? finding with { Verdict = ofState.Verdict }
            : finding;
    }

    /// <summary>Whether the original refuses the quality in kg/kg, but knows the one in mol/mol.</summary>
    private bool IsMassQualityOfCubicMixture(Question question, Answer theirs)
    {
        bool isCubic = question.Fluid.StartsWith("SRK::", StringComparison.Ordinal)
            || question.Fluid.StartsWith("PR::", StringComparison.Ordinal);
        return isCubic && question.Output == "Qmass" && !theirs.IsValue
            && original.Ask(question.For("Q")).ValueOrNull is >= 0 and <= 1;
    }

    /// <summary>Whether the original refuses the entropy of a state that it finds, but with an impossible composition.</summary>
    private bool IsEntropyWithNegativeFraction(Question question, Answer theirs)
    {
        if (question.Output != "Smolar" || theirs.IsValue || !original.Ask(question.For("Q")).IsValue)
        {
            return false;
        }

        using var mixture = new OriginalMixture(question.Fluid);
        return mixture.StateAt(question.Inputs).Phases.Any(phase => phase.Fractions.Any(fraction => fraction < 0));
    }

    /// <summary>The value that our phases have according to the equation of the original.</summary>
    private static double ValueOfOriginal(Question question, StateOfMixture state)
    {
        using var mixture = new OriginalMixture(question.Fluid);
        double MassOf(PhaseOfMixture phase) =>
            phase.Amount * phase.Fractions.Zip(mixture.MolarMasses, (fraction, mass) => fraction * mass).Sum();

        return question.Output switch
        {
            "Phase" => state.Phases.Length == 2 ? Phases.TwoPhase : double.NaN,
            "Qmass" => state.Phases.Length == 2 ? MassOf(state.Phases[1]) / state.Phases.Sum(MassOf) : double.NaN,
            _ => mixture.AverageOf(state, question.Output),
        };
    }

    /// <summary>The zero of energies is arbitrary, so their differences are compared with R T, or with R for entropy.</summary>
    private static Tolerance ToleranceFor(Question question)
    {
        const double AccuracyOfOriginal = 1e-6; // of temperature, densities and amounts
        return question.Output switch
        {
            "Phase" => Tolerance.Exact,
            "Smolar" => new(AccuracyOfOriginal, GasConstant),
            "Qmass" => new(AccuracyOfOriginal, NaturalSize: 1),
            _ => new(AccuracyOfOriginal, GasConstant * question.Inputs.ValueOf("T")),
        };
    }
}
