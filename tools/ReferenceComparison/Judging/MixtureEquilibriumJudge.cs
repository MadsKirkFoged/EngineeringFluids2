using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>
/// Decides who is right when the answers about a mixture of one or two phases differ. Every state is tested against the laws of
/// equilibrium with the equation of state of the original: equal fugacities and pressures, closed material balance, and no
/// other phase with a lower Gibbs energy.
/// </summary>
/// <remarks>
/// A difference is only excused if our state passes all tests and that of the original fails one, or if we refuse and that of
/// the original fails one.
/// </remarks>
internal sealed class MixtureEquilibriumJudge(ILibrary original, ILibrary ours)
{
    /// <summary>
    /// The original ends its searches at a difference of ln f_i of about 1e-7. Temperature, pressure and densities react to
    /// this with a similar error.
    /// </summary>
    private static readonly Tolerance s_accuracyOfOriginal = new(1e-6, NaturalSize: 1);

    /// <summary>How well a state that was found for given properties must have them.</summary>
    private const double AccuracyOfOtherState = 1e-7;

    /// <summary>
    /// The state from which a question was made is known a little less exactly, because it was itself found by a search.
    /// </summary>
    private const double AccuracyOfKnownState = 1e-6;

    private static readonly KnownDefect s_notFound = new(
        "M8", "An existing state is not found");

    private static readonly KnownDefect s_tooCold = new(
        "M10", "The state is a gas at a temperature where the equation has no liquid of a component");

    private static readonly KnownDefect s_twoPressures = new(
        "M11", "Two states have the same temperature and energy, and the original returns the one with the higher pressure");

    private static readonly KnownDefect s_tooDense = new(
        "M12", "Two dense phases above the highest pressure of the mixture are taken for liquid and vapour");

    private static readonly KnownDefect s_twoTemperatures = new(
        "M14", "A liquid has two bubble points at this pressure, and the original returns the warmer one");

    private static readonly KnownDefect s_otherEnergy = new(
        "M13", "The state does not have the given enthalpy or entropy");

    private static readonly KnownDefect s_negativeHeatCapacity = new(
        "09-2.9b", "The state is so hot that the heat capacity is negative, which is impossible");

    public Finding Examine(Case @case)
    {
        Question question = @case.Question;
        if (question.Output == PhaseBoundarySlope.Output)
        {
            Finding ofPressure = Examine(@case with { Question = question.For("P") });
            return new PhaseBoundarySlope(original, ours).Examine(@case, ofPressure, ToleranceFor(question));
        }

        if (PropertyOfTwoPhases.Outputs.Contains(question.Output))
        {
            return new PropertyOfTwoPhases(original, ours).Examine(@case, ExamineState(@case));
        }

        Answer theirs = original.Ask(question);
        Answer answer = ours.Ask(question);
        Finding finding = Finding.Compare(@case, theirs, answer, ToleranceFor);
        if (!finding.MayHaveExcuse)
        {
            return finding;
        }

        using var mixture = new OriginalMixture(question.Fluid);
        KnownDefect? defect = @case.KnownValue is { } known
            ? ExamineRoundTrip(question, mixture, theirs, answer, known)
            : ExamineEquilibrium(question, mixture, theirs, answer);
        return defect is not null
            ? finding.ExplainedBy(
                defect, answer.IsValue ? "our state passes all tests" : "we refuse a state that is wrong")
            : IsLessExact(question, theirs, answer) ? finding with { Verdict = Verdict.OriginalLessExact }
            : finding;
    }

    /// <summary>
    /// The original sometimes ends its search for a state with a given quality too early. It shows this itself: asked for the
    /// quality at a temperature and pressure, it returns the given one at our state, and another one at its own state.
    /// </summary>
    private bool IsLessExact(Question question, Answer theirs, Answer answer)
    {
        const double LargestError = 1e-5;
        const double ShareOfError = 0.01;
        const double SameValue = 1e-7;
        if (!question.Inputs.HasQuality || !(Math.Abs(theirs.ValueOrNull / answer.ValueOrNull - 1 ?? double.NaN) < LargestError))
        {
            return false;
        }

        double? atOurState = original.Ask(question.At(ConditionOf(ours))).ValueOrNull;
        return Math.Abs(atOurState / answer.Value - 1 ?? double.NaN) < SameValue
            && ErrorAt(ConditionOf(ours)) < ShareOfError * ErrorAt(ConditionOf(original));

        Inputs ConditionOf(ILibrary library) => new(
            "T", library.Ask(question.For("T")).ValueOrNull ?? double.NaN,
            "P", library.Ask(question.For("P")).ValueOrNull ?? double.NaN);

        // The original must find two phases at both states. At a boiling point, a tiny change of the pressure decides whether
        // it does, and says nothing about exactness.
        double ErrorAt(Inputs condition) => original.Ask(question.For("Q").At(condition)).ValueOrNull is { } quality and > 0 and < 1
            ? Math.Abs(quality - question.Inputs.ValueOf("Q"))
            : double.NaN;
    }

    /// <summary>
    /// Examines the state to which a property belongs. A wrong density of one phase need not change the pressure or the amounts
    /// of the phases, so the density of the mixture is compared as well.
    /// </summary>
    private Finding ExamineState(Case @case)
    {
        Question question = @case.Question;
        Finding first = Examine(@case with { Question = question.For(question.Inputs.HasQuality ? "P" : "Q") });
        bool isExplained = first.Defect is not null || first.Verdict == Verdict.OriginalLessExact;
        if (isExplained)
        {
            return first;
        }

        Finding ofDensity = Examine(@case with { Question = question.For("Dmolar") });
        return ofDensity.MayHaveExcuse || ofDensity.Defect is not null ? ofDensity : FindHiddenLiquid(ofDensity);
    }

    /// <summary>
    /// A little liquid hardly changes the density of a thin gas. Then an impossible density of this liquid shows only in the
    /// energies, although quality and density of the mixture agree.
    /// </summary>
    private Finding FindHiddenLiquid(Finding ofDensity)
    {
        Question question = ofDensity.Case.Question;
        if (!question.Inputs.Are("T", "P") || !ofDensity.Original.IsValue || !ofDensity.Ours.IsValue)
        {
            return ofDensity;
        }

        using var mixture = new OriginalMixture(question.Fluid);
        KnownDefect? defect = ExamineEquilibrium(question, mixture, ofDensity.Original, ofDensity.Ours);
        return defect == EquilibriumLaws.ImpossibleDensity
            ? ofDensity.ExplainedBy(defect, "our state passes all tests")
            : ofDensity;
    }

    /// <summary>A vapour quality is a small number already, and its error counts as it is.</summary>
    private static Tolerance ToleranceFor(Question question) =>
        question.Output == "Q" ? s_accuracyOfOriginal : s_accuracyOfOriginal with { NaturalSize = 0 };

    // ---- States from temperature, pressure and quality ----

    private KnownDefect? ExamineEquilibrium(
        Question question, OriginalMixture mixture, Answer theirs, Answer answer)
    {
        StateOfMixture? ourState = answer.IsValue ? SharpMixture.StateAt(question) : null;
        StateOfMixture? theirState = theirs.IsValue ? mixture.StateAt(question.Inputs) : null;
        PhaseOfMixture[] rivals = [.. PhasesOf(ourState), .. PhasesOf(theirState)];
        if (answer.IsValue)
        {
            bool isOurs = ourState is not null && IsAnswerOf(question, ourState, answer)
                && EquilibriumLaws.FindError(ourState, mixture, rivals) is null;
            if (!isOurs)
            {
                return null;
            }
        }

        return theirState is null ? s_notFound
            : EquilibriumLaws.FindError(theirState, mixture, rivals, isThorough: ourState is null) is { } error ? error
            : ourState is not null && IsLiquidTakenForVapour(question, theirState, ourState) ? EquilibriumLaws.Names
            : ourState is null && question.Inputs.HasQuality && IsTooDense(question, theirState) ? s_tooDense
            : ourState is not null && IsSecondBubblePoint(question.Inputs, theirState, ourState) ? s_twoTemperatures
            : null;
    }

    /// <summary>
    /// Whether both states have the given pressure and quality, but the liquid boils already at the temperature of ours when
    /// it is heated.
    /// </summary>
    private static bool IsSecondBubblePoint(Inputs inputs, StateOfMixture theirState, StateOfMixture ourState)
    {
        const double MostlyVapour = 0.5;
        const double ClearlyColder = 1 - 1e-4;
        return inputs.Are("P", "Q") && inputs.ValueOf("Q") < MostlyVapour
            && ourState.Temperature < ClearlyColder * theirState.Temperature;
    }

    /// <summary>
    /// Whether the lighter phase is not a thin vapour, and the pressure is higher than the original allows for the mixture.
    /// Compressed helium can have more moles in a cubic metre than the liquid.
    /// </summary>
    private bool IsTooDense(Question question, StateOfMixture state)
    {
        const double Similar = 4;
        double highestPressure = original.Ask(new Question(question.Fluid, "pmax", Inputs.None)).Value;
        return state.Pressure > highestPressure
            && state.Phases is [{ } liquid, { } vapour] && vapour.Density > liquid.Density / Similar;
    }

    /// <summary>
    /// Some mixtures have the same quality at two temperatures: one with a vapour, and a colder one with a second liquid in its
    /// place. The original contradicts itself if it returns the latter. Asked with its temperature and pressure, it exchanges
    /// the names of the two phases.
    /// </summary>
    private bool IsLiquidTakenForVapour(Question question, StateOfMixture theirState, StateOfMixture ourState)
    {
        const double Accuracy = 1e-6;
        if (question.Inputs is not { Name1: "Q" } and not { Name2: "Q" }
            || theirState.Phases.Length != 2 || ourState.Phases.Length != 2)
        {
            return false;
        }

        double quality = question.Inputs.ValueOf("Q");
        var condition = new Inputs("T", theirState.Temperature, "P", theirState.Pressure);
        return original.Ask(question.For("Q").At(condition)).ValueOrNull is { } otherQuality
            && Math.Abs(otherQuality - quality) > Accuracy
            && Math.Abs(otherQuality - (1 - quality)) < Accuracy
            && ourState.Phases[1].Density < theirState.Phases[1].Density / 2;
    }

    // ---- Other pairs of properties, taken from a known state ----

    /// <summary>
    /// The state with these properties is known, and its temperature and pressure were already examined. So it is enough that
    /// our library finds it again. It may also find another state with the same properties. This happens in the cold, where
    /// the equation of water has no liquid: the mixture is a gas there, and has the same enthalpy again when it is warm.
    /// </summary>
    private KnownDefect? ExamineRoundTrip(
        Question question, OriginalMixture mixture, Answer theirs, Answer answer, double knownValue)
    {
        const double AccuracyOfRoundTrip = 1e-7;
        if (!answer.IsValue
            || SharpMixture.StateAt(question) is not { } state || !IsAnswerOf(question, state, answer)
            || EquilibriumLaws.FindError(state, mixture, [.. state.Phases]) is not null)
        {
            return null;
        }

        // At our state, the original must have the properties that were asked for, except for its known error in energies.
        // This also shows whether our own energies are right, from which the question was made.
        Inputs askedWithError = WithErrorOfIdealPart(question, state);
        bool isKnownState = Math.Abs(answer.Value / knownValue - 1) < AccuracyOfRoundTrip;
        if (!HasProperties(mixture, state, askedWithError, isKnownState ? AccuracyOfKnownState : AccuracyOfOtherState))
        {
            return null;
        }

        if (!theirs.IsValue)
        {
            return s_notFound;
        }

        // With the energies of the original, the question belongs to another state, even if the error is tiny.
        bool hasError = askedWithError != question.Inputs;
        bool isRightWithError = hasError
            && original.Ask(question.At(askedWithError)).ValueOrNull is { } corrected
            && ToleranceFor(question).Severity(corrected, answer.Value) <= 1;
        return isRightWithError || (hasError && !HasProperties(mixture, state, question.Inputs))
            ? IdealPartError.Defect
            : ExamineOtherSolution(question, mixture, state);
    }

    /// <summary>Whether an answer belongs to a state of our library.</summary>
    private static bool IsAnswerOf(Question question, StateOfMixture state, Answer answer) =>
        ToleranceFor(question).Severity(answer.Value, ValueOf(state, question.Output)) < 1e-3;

    /// <summary>Our state is right. Then the state of the original is wrong, or it is another solution.</summary>
    private KnownDefect? ExamineOtherSolution(Question question, OriginalMixture mixture, StateOfMixture state)
    {
        const double ClearError = 1e-3;
        Inputs inputs = question.Inputs;
        if (original.Ask(question.For("Cvmolar")).ValueOrNull < 0 && ours.Ask(question.For("Cvmolar")).ValueOrNull is not < 0)
        {
            return s_negativeHeatCapacity;
        }

        // The volumes of its phases may not add up to the given one.
        StateOfMixture theirState = mixture.StateAt(inputs);
        bool isOtherVolume = inputs.HasDensity
            && !(Math.Abs(ValueOf(theirState, "Dmolar") / inputs.ValueOf("Dmolar") - 1) < 1e-6);
        bool isEnergyAtTemperature = inputs.Are("T", "Hmolar") || inputs.Are("T", "Umolar");
        return isOtherVolume ? EquilibriumLaws.NoEquilibrium
            : EquilibriumLaws.FindError(theirState, mixture, [.. state.Phases]) is { } error ? error
            : inputs.Are("Hmolar", "Smolar") && HasProperties(mixture, state, inputs)
                && !HasProperties(mixture, theirState, inputs, ClearError) ? s_otherEnergy
            : isEnergyAtTemperature && HasProperties(mixture, state, inputs)
                && IsAtLowerPressure(state, theirState) ? s_twoPressures
            : !HasAllLiquids(state, mixture) || HasAllLiquids(theirState, mixture) ? null
            : s_tooCold;
    }

    /// <summary>
    /// Whether both states are clearly different, and ours has the lower pressure. A mixture that has just begun to boil and
    /// a liquid that is hardly compressed have almost the same pressure, but not the same number of phases.
    /// </summary>
    private static bool IsAtLowerPressure(StateOfMixture ourState, StateOfMixture theirState)
    {
        const double ClearlyLower = 0.99;
        bool isOneBoiling = ourState.Phases.Length != theirState.Phases.Length;
        return ourState.Pressure < (isOneBoiling ? 1 : ClearlyLower) * theirState.Pressure;
    }
    /// <summary>Whether the phases of a state have two properties according to the equation of the original.</summary>
    private static bool HasProperties(
        OriginalMixture mixture, StateOfMixture state, Inputs properties, double accuracy = AccuracyOfOtherState)
    {
        const double SmallValue = 1e-6; // Energies can be zero.
        return new[] { properties.Name1, properties.Name2 }.All(property =>
        {
            double wanted = properties.ValueOf(property);
            double there = IdealPartError.IsEnergy(property)
                ? mixture.AverageOf(state, property)
                : ValueOf(state, property);
            return Math.Abs(there - wanted) <= accuracy * Math.Abs(wanted) + SmallValue;
        });
    }

    /// <summary>The given properties as the original would have them at our state.</summary>
    private Inputs WithErrorOfIdealPart(Question question, StateOfMixture state)
    {
        var error = new IdealPartError(original, ours);
        Inputs inputs = question.Inputs;
        return inputs with
        {
            Value1 = error.AddTo(inputs.Value1, inputs.Name1, question.Fluid, state),
            Value2 = error.AddTo(inputs.Value2, inputs.Name2, question.Fluid, state),
        };
    }

    /// <summary>
    /// Whether every component alone can be compressed from the pressure of a state on, always as a gas or as a liquid. Below
    /// about 235 K, the equation of water has a gap: gas is impossible above a small pressure, and liquid below a high one.
    /// </summary>
    private static bool HasAllLiquids(StateOfMixture state, OriginalMixture mixture)
    {
        const double Impurity = 1e-3;
        const double Ratio = 1.5;
        const double HighPressure = 1e9;
        return Enumerable.Range(0, mixture.Whole.Length).All(component =>
        {
            double[] amounts = [.. mixture.Whole.Select((fraction, i) => Impurity * fraction + (i == component ? 1 : 0))];
            for (double pressure = state.Pressure; pressure < HighPressure; pressure *= Ratio)
            {
                StateOfMixture compressed = state with { Pressure = pressure };
                if (SharpMixture.PhasesAt(amounts, compressed, mixture, Phase.Liquid).Length > 0)
                {
                    return true;
                }

                if (SharpMixture.PhasesAt(amounts, compressed, mixture, Phase.Gas).Length == 0)
                {
                    return false;
                }
            }

            return true;
        });
    }

    private static IEnumerable<PhaseOfMixture> PhasesOf(StateOfMixture? state) => state?.Phases ?? [];

    private static double ValueOf(StateOfMixture state, string output) => output switch
    {
        "T" => state.Temperature,
        "P" => state.Pressure,
        "Dmolar" => state.Density,
        "Q" => state.Phases.Length == 2 ? state.Phases[1].Amount : -1,
        _ => throw new ArgumentException($"The output '{output}' is not used here.", nameof(output)),
    };
}
