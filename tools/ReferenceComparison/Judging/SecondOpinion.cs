using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Examines a disagreement by asking the original more questions. This finds out whether the original is a reliable
/// witness at this state, which is better than giving all states a generous tolerance.
/// </summary>
internal sealed class SecondOpinion(
    ILibrary original, ILibrary ours, Tolerances tolerances, Confirmation confirmation)
{
    private readonly StateCheck _check = new(tolerances);

    /// <summary>
    /// Shifts of the inputs in units of the last digit. They stand for the rounding inside a calculation: no
    /// implementation can be more reproducible than its answer to such shifts.
    /// </summary>
    private static readonly int[] s_shifts = [-25, -10, -3, 0, 3, 10, 25];

    /// <summary>
    /// Every combination of shifts for the two inputs. All are needed: some solvers of the original try several
    /// methods in turn, and it takes the right combination to see it change from one to another.
    /// </summary>
    private static readonly (int First, int Second)[] s_nudges =
    [
        .. from first in s_shifts
           from second in s_shifts
           where first != 0 || second != 0
           select (first, second),
    ];

    /// <summary>
    /// Smaller shifts for our own library. It must give the answer of the original within this distance.
    /// </summary>
    private const int LargestOwnShift = 3;

    /// <summary>
    /// Another way to calculate the same thing rounds in other places, so a difference may exceed the typical scatter
    /// of the original by this factor.
    /// </summary>
    private const double ScatterMargin = 10;

    /// <summary>A state that reproduces its inputs this well cannot be improved with double precision.</summary>
    private const double PerfectMatch = 1e-13;

    /// <summary>
    /// The saturation curves of the original fit to its equation of state with about 12 digits. So this is how exactly
    /// temperature, density and quality of a saturated state can be known.
    /// </summary>
    private const double DigitsOfState = 1e-12;

    /// <summary>
    /// Returns the reason why the original cannot be relied on here, or null when the disagreement stands.
    /// </summary>
    public Verdict? Examine(Evidence evidence)
    {
        (Question question, Answer original, Answer ours) = (evidence.Question, evidence.Original, evidence.Ours);
        bool isLessExact = ours.IsValue && original.IsValue
            && (question.Output == LowLevelOutputs.AncillaryTemperature
                ? OriginalAncillaryIsLessExact(evidence)
                : OriginalIsLessExact(question, original, ours) || OriginalPhasesAreLessExact(evidence));
        return LastDigitDecides(evidence) ? Verdict.LastDigitDecides
            : isLessExact ? Verdict.OriginalLessExact
            : OriginalIsUnsteady(question, original, ours) ? Verdict.OriginalUnsteady
            : null;
    }

    /// <summary>
    /// Is the output so sensitive to the state that rounding is all the two libraries can disagree about?
    /// </summary>
    private bool LastDigitDecides(Evidence evidence)
    {
        (Question question, Answer originalAnswer, Answer ourAnswer) =
            (evidence.Question, evidence.Original, evidence.Ours);
        if (!originalAnswer.IsValue || !ourAnswer.IsValue)
        {
            return false;
        }

        double ValueOf(string output) => original.Ask(question.For(output)).ValueOrNull ?? double.NaN;

        // One library may call a boiling liquid a liquid, and the other a mixture with a trace of vapour.
        bool IsMixtureIn(ILibrary library) =>
            library.Ask(question.For("Q")).ValueOrNull is >= -DigitsOfState and <= 1 + DigitsOfState;
        double explained = question.Output switch
        {
            "P" => DigitsOfState * StiffnessOf(question),

            // Where the vapour is thin, a little of it takes much space.
            "Dmolar" or "Dmass" when IsMixtureIn(original) || IsMixtureIn(ours) =>
                DigitsOfState * originalAnswer.Value
                * ValueOf("Dmolar") * ValueOf("gas_constant") * ValueOf("T") / ValueOf("P"),

            // At the critical point three phases meet, and the calculated pressure is above or below the critical one. It is a
            // sum of terms that cancel: for R22 the original has pressures there that differ by 3e-13 of their value.
            "Phase" => Math.Abs(ValueOf("T") / ValueOf("T_critical") - 1) <= PerfectMatch
                && Math.Abs(ValueOf("P") / ValueOf("p_critical") - 1) <= DigitsOfState ? double.PositiveInfinity : 0,

            "Q" when evidence.Fluid.IsPseudoPure && question.Inputs is { HasDensity: true } =>
                ErrorOfBlendQuality(evidence),

            _ => Math.Max(
                DerivativeRounding.ErrorOf(question, originalAnswer.Value, ValueOf),
                PressureRounding.ErrorOf(
                    question, originalAnswer.Value, other => original.Ask(other).ValueOrNull ?? double.NaN)),
        };
        double difference = Math.Abs(ourAnswer.Value - originalAnswer.Value);
        return difference <= explained
            || difference <= ResidualRounding.ErrorOf(question.Output, ValueOf)
            || difference <= BlendSearchError.Of(evidence)
            || WeAgreeAfterSmallShift(question, originalAnswer);
    }

    /// <summary>
    /// Whether we give the answer of the original when the last digit of an input changes. This happens at the border
    /// between gas and mixture, because the fitted vapour pressure differs slightly from the equation of state.
    /// </summary>
    private bool WeAgreeAfterSmallShift(Question question, Answer originalAnswer) => s_nudges
        .Where(nudge => Math.Abs(nudge.First) <= LargestOwnShift && Math.Abs(nudge.Second) <= LargestOwnShift)
        .Select(nudge => ours.Ask(question.At(Shift(question.Inputs, nudge))))
        .Any(answer => answer.IsValue
            && tolerances.For(question).Severity(originalAnswer.Value, answer.Value) <= 1);

    /// <summary>
    /// How exactly the quality of a blend is known. Its boiling liquid is found from a pressure and a temperature that
    /// has <see cref="DigitsOfState"/>, and close to the critical point this liquid expands a lot when it is heated.
    /// </summary>
    private static double ErrorOfBlendQuality(Evidence evidence)
    {
        if (evidence.Ask("P") is not { } pressure || evidence.Ask("Dmolar") is null)
        {
            return 0;
        }

        double Liquid(string output) => evidence.For(output).AskAt(new Inputs("P", pressure, "Q", 0)) ?? double.NaN;
        double vapour = evidence.For("Dmolar").AskAt(new Inputs("P", pressure, "Q", 1)) ?? double.NaN;
        double temperatureError = DigitsOfState * Liquid("T");
        double densityError = Liquid("isobaric_expansion_coefficient") * temperatureError;

        // From the lever rule, 1 / D = (1 - Q) / DL + Q / DV.
        return densityError * vapour / (Liquid("Dmolar") - vapour);
    }

    /// <summary>
    /// Whether temperature and pressure are those of saturation. Then they do not determine a state, but rounding may
    /// move them to either side.
    /// </summary>
    public bool IsExactlySaturated(Question question)
    {
        if (!question.Inputs.Are("T", "P") || question.Inputs.ImposedPhase is not null)
        {
            return false;
        }

        var saturated = new Inputs("P", question.Inputs.ValueOf("P"), "Q", 0);
        Answer temperature = original.Ask(question.At(saturated).For("T"));
        return Math.Abs(temperature.Value / question.Inputs.ValueOf("T") - 1) <= DigitsOfState;
    }

    /// <summary>
    /// rho (dp/drho) at constant temperature in Pa: how much the pressure changes relative to a change in density. In a
    /// cold liquid this is about 1e9 Pa, however low its pressure is. Between a liquid and its first bubble the
    /// pressure is the same but not the density, so the denser of the two states counts.
    /// </summary>
    private double StiffnessOf(Question question)
    {
        if (FluidPoint.FoundBy(original, question) is not { } theirs
            || FluidPoint.FoundBy(ours, question) is not { } our)
        {
            return 0;
        }

        FluidPoint denser = theirs.MolarDensity > our.MolarDensity ? theirs : our;
        var inputs = new Inputs("T", denser.Temperature, "Dmolar", denser.MolarDensity, "liquid");
        double? slope = original.Ask(question.At(inputs).For("d(P)/d(Dmolar)|T")).ValueOrNull;
        return denser.MolarDensity * Math.Abs(slope ?? 0);
    }

    /// <summary>Does the original itself scatter as much as the two libraries differ?</summary>
    private bool OriginalIsUnsteady(Question question, Answer originalAnswer, Answer ourAnswer)
    {
        Answer[] nudged = [.. s_nudges.Select(nudge => original.Ask(question.At(Shift(question.Inputs, nudge))))];
        Tolerance tolerance = tolerances.For(question);

        if (!ourAnswer.IsValue)
        {
            return nudged.Any(answer => !answer.IsValue);
        }

        // Now and then the original jumps to another solution. Then we must agree with one of its answers.
        double[] values = [.. nudged.Where(answer => answer.IsValue).Select(answer => answer.Value)];
        if (values.Any(value => tolerance.Severity(value, ourAnswer.Value) <= 1))
        {
            return true;
        }

        // Otherwise its answers may simply be noisy.
        return originalAnswer.IsValue && !tolerance.IsExact
            && Math.Abs(ourAnswer.Value - originalAnswer.Value)
                <= ScatterMargin * TypicalScatter(values, originalAnswer.Value);
    }

    /// <summary>
    /// The upper quartile of the distances: a quarter of the answers must be at least this far away. The largest
    /// distance would be a bad measure, because a single jump would then excuse any difference.
    /// </summary>
    private static double TypicalScatter(double[] values, double center)
    {
        double[] distances = [.. values.Select(value => Math.Abs(value - center)).Order()];
        return distances.Length == 0 ? 0 : distances[distances.Length * 3 / 4];
    }

    private static Inputs Shift(Inputs inputs, (int First, int Second) nudge)
    {
        // A quality of exactly 0 or 1 has a meaning of its own and must stay exact.
        double ShiftUnlessQuality(string name, double value, int units) =>
            name is "Q" or "Qmass" ? value : Rounding.Shift(value, units);

        return inputs with
        {
            Value1 = ShiftUnlessQuality(inputs.Name1, inputs.Value1, nudge.First),
            Value2 = ShiftUnlessQuality(inputs.Name2, inputs.Value2, nudge.Second),
        };
    }

    /// <summary>
    /// Both libraries searched for a state that matches the inputs. The equations of the original decide who came
    /// closer. This can only excuse the search: our formula for the output still has to agree at our state.
    /// </summary>
    private bool OriginalIsLessExact(Question question, Answer originalAnswer, Answer ourAnswer)
    {
        if (question.Inputs.Has("T") && (question.Inputs.Has("Dmolar") || question.Inputs.Has("Q")))
        {
            return false; // These inputs are the state. There was nothing to search for.
        }

        if (FluidPoint.FoundBy(ours, question) is not { } ourState
            || FluidPoint.FoundBy(original, question) is not { } originalState
            || !ourState.IsSameAs(originalState))
        {
            return false;
        }

        Question atOurState = question.At(AsInputs(ourState, question));
        Question atOriginalState = question.At(AsInputs(originalState, question));

        // The original refuses some outputs in these variables, see 03-17.3. Then we have to give its value at its
        // state.
        bool formulasAgree = original.Ask(atOurState) is { IsValue: true } check
            ? HasSameFormula(atOurState, check, ourAnswer)
            : ours.Ask(atOriginalState) is { IsValue: true } ourCheck
                && HasSameFormula(atOriginalState, originalAnswer, ourCheck);
        if (!formulasAgree)
        {
            return false;
        }

        double ourMismatch = _check.Mismatch(original, question, atOurState, ourState);
        return ourMismatch <= PerfectMatch
            || (double.IsFinite(ourMismatch)
                && ourMismatch <= _check.Mismatch(original, question, atOriginalState, originalState));
    }

    /// <summary>
    /// Without superancillary functions both libraries solve the equations for phase equilibrium. The equations of the
    /// original decide which liquid and vapour fulfil them better, and they must confirm our answer.
    /// </summary>
    private bool OriginalPhasesAreLessExact(Evidence evidence)
    {
        Inputs given = evidence.Inputs;
        double? ErrorOf(ILibrary library)
        {
            string name = given.Has("T") ? "T" : "P";
            Question Saturated(double quality) =>
                evidence.Question.At(new Inputs(name, given.ValueOf(name), "Q", quality));
            return FluidPoint.FoundBy(library, Saturated(0)) is { } liquid
                && FluidPoint.FoundBy(library, Saturated(1)) is { } vapour
                ? PhaseEquilibrium.ErrorOf(evidence, liquid.Temperature, liquid.MolarDensity, vapour.MolarDensity)
                : null;
        }

        // The value of a fitted curve belongs to no state, so no equilibrium can confirm it.
        return !LowLevelOutputs.IsAncillary(evidence.Question.Output)
            && !evidence.Fluid.IsPseudoPure && (given.Are("T", "Q") || given.Are("P", "Q"))
            && (ErrorOf(ours) <= PerfectMatch || ErrorOf(ours) <= ErrorOf(original))
            && confirmation.ByOriginal(evidence.Question, evidence.Ours.Value);
    }

    /// <summary>
    /// The temperature is searched on a fitted curve. The curve of the original decides who came closer.
    /// </summary>
    private static bool OriginalAncillaryIsLessExact(Evidence evidence)
    {
        Inputs given = evidence.Inputs;
        (string name, string curve) = given.Has("P")
            ? ("P", LowLevelOutputs.AncillaryPressure)
            : ("Dmolar", LowLevelOutputs.AncillaryDensity);
        double? ErrorAt(double temperature) => Math.Abs(
            evidence.For(curve).AskAt(new Inputs("T", temperature, "Q", given.ValueOf("Q")))
                - given.ValueOf(name) ?? double.NaN);

        // The density of liquid hydrogen has a maximum, so there can be two solutions.
        double? ourError = ErrorAt(evidence.Ours.Value);
        return ourError <= DigitsOfState * given.ValueOf(name) || ourError <= ErrorAt(evidence.Original.Value);
    }

    private bool HasSameFormula(Question atState, Answer originalAnswer, Answer ourAnswer) =>
        tolerances.For(atState).Severity(originalAnswer.Value, ourAnswer.Value) <= 1
        || OriginalIsUnsteady(atState, originalAnswer, ourAnswer);

    /// <summary>A quality that was given is kept, because the density of a saturated state cannot replace it.</summary>
    private Inputs AsInputs(FluidPoint state, Question question)
    {
        Inputs given = question.Inputs;
        return given switch
        {
            _ when given.Has("Q") => new Inputs("T", state.Temperature, "Q", given.ValueOf("Q")),
            _ when given.Has("Qmass") => new Inputs("T", state.Temperature, "Q", given.ValueOf("Qmass")),
            _ => DirectInputs.For(original, question, state.Temperature, state.MolarDensity),
        };
    }
}
