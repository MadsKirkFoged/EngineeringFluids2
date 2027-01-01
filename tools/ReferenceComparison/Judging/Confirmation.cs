using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Judging;

/// <summary>
/// Checks an answer of ours without the answer that the original gave to the same question. Our state is described in
/// variables that need no search. Then it must have the properties that were asked for.
/// </summary>
internal sealed class Confirmation(FluidUnderTest fluid, ILibrary original, ILibrary ours, Tolerances tolerances)
{
    /// <summary>A state that was found by searching reproduces its inputs at least this well.</summary>
    private const double GoodMatch = 1e-9;

    private readonly StateCheck _check = new(tolerances);

    /// <summary>
    /// Whether the equations of the original confirm our answer: our state has the given properties, and at this state
    /// the original calculates the same output.
    /// </summary>
    public bool ByOriginal(Question question, double ourValue)
    {
        if (question is { Output: "Phase", Inputs.ImposedPhase: { } phase } && ourValue == Phases.NumberOf(phase))
        {
            // The phase was given, so it is right when such a state exists.
            Question density = question.For("Dmolar");
            return ours.Ask(density) is { IsValue: true } answer && ByOriginal(density, answer.Value);
        }

        if (FluidPoint.FoundBy(ours, question) is not { } state)
        {
            return false;
        }

        return Describe(question, state).Any(description =>
            original.Ask(question.At(description)) is { IsValue: true } answer
            && IsSameValue(question.At(description), answer.Value, ourValue, state)
            && _check.Mismatch(original, question, question.At(description), state) <= GoodMatch)
            || ConfirmsSaturated(question, ourValue, state);
    }

    /// <summary>
    /// Whether our own equations lead from our state back to the inputs. This proves less, because it would not notice
    /// a mistake in an equation. Those are compared at other states.
    /// </summary>
    public bool ByOurselves(Question question) =>
        (question.Inputs is { HasQuality: true } && question.Inputs.Has("T")) // Nothing had to be searched.
        || FluidPoint.FoundBy(ours, question) is not { } state
        || Describe(question, state).Any(description =>
            _check.Mismatch(ours, question, question.At(description), state) <= GoodMatch);

    /// <summary>
    /// Ways to describe our state so that no search is needed. With an imposed phase the original does not ask its
    /// saturation curve, whose search may be what fails. A mixture of liquid and vapour is best described by its
    /// quality.
    /// </summary>
    private IEnumerable<Inputs> Describe(Question question, FluidPoint state)
    {
        var inputs = new Inputs("T", state.Temperature, "Dmolar", state.MolarDensity);
        yield return inputs;
        string? phase = question.Inputs.ImposedPhase is { } imposed and not "twophase"
            ? imposed
            : Phases.NameOf(ours.Ask(question.For("Phase")).ValueOrNull);
        if (phase is not null)
        {
            yield return inputs with { ImposedPhase = phase };
        }

        Answer pressure = ours.Ask(question.For("P"));
        if (pressure.IsValue && ours.Ask(question.For("Q")) is { IsValue: true, Value: >= 0 and <= 1 } quality)
        {
            yield return new Inputs("P", pressure.Value, "Q", quality.Value);
        }
    }

    /// <summary>
    /// Close to the critical point, the original sometimes does not find a saturated phase, or only an inexact one. It
    /// confirms ours if its equation of state leads from there to the saturation pressure, if it calculates the same
    /// output for this liquid or gas, and if liquid and vapour of a pure fluid are in equilibrium.
    /// </summary>
    private bool ConfirmsSaturated(Question question, double ourValue, FluidPoint state)
    {
        if (!question.Inputs.Has("Q") || question.Inputs.ValueOf("Q") is not (0 or 1))
        {
            return false;
        }

        double quality = question.Inputs.ValueOf("Q");
        Question uniform = question.At(new Inputs(
            "T", state.Temperature, "Dmolar", state.MolarDensity, quality == 0 ? "liquid" : "gas"));
        double saturationPressure = ours.Ask(question.For("P")).Value;
        double pressure = original.Ask(uniform.For("P")).ValueOrNull ?? double.NaN;
        return Math.Abs(pressure - saturationPressure) <= GoodMatch * Math.Max(pressure, state.SizeOfTermsInPressure)
            && (fluid.IsPseudoPure || IsEquilibrium(question, state, quality))
            && IsSameForSaturated(question, uniform, quality, ourValue, state);
    }

    private bool IsSameForSaturated(
        Question question, Question uniform, double quality, double ourValue, FluidPoint state)
    {
        switch (question.Output)
        {
            case "Phase":
                return ourValue == Phases.TwoPhase;

            case "Q" or "Qmass":
                return ourValue == quality;

            default:
                // The surface tension belongs to both phases, so the original may use the other one.
                Question same = question.Output is "surface_tension"
                    ? question.At(new Inputs("T", state.Temperature, "Q", 1 - quality))
                    : uniform;
                return original.Ask(same) is { IsValue: true } answer
                    && IsSameValue(same, answer.Value, ourValue, state);
        }
    }

    /// <summary>Whether our liquid and vapour have the same Gibbs energy and pressure in the original.</summary>
    private bool IsEquilibrium(Question question, FluidPoint state, double quality)
    {
        Inputs otherPhase = question.Inputs.Has("P")
            ? new Inputs("P", question.Inputs.ValueOf("P"), "Q", 1 - quality)
            : new Inputs("T", state.Temperature, "Q", 1 - quality);
        Answer other = ours.Ask(question.For("Dmolar").At(otherPhase));
        if (!other.IsValue)
        {
            return false;
        }

        (double liquid, double vapour) =
            quality == 0 ? (state.MolarDensity, other.Value) : (other.Value, state.MolarDensity);
        var evidence = new Evidence(fluid, question, other, other, original, ours);
        return PhaseEquilibrium.ErrorOf(evidence, state.Temperature, liquid, vapour) <= GoodMatch;
    }

    private bool IsSameValue(Question question, double originalValue, double ourValue, FluidPoint state)
    {
        double explained = question.Output == "P"
            ? GoodMatch * state.SizeOfTermsInPressure
            : DerivativeRounding.ErrorOf(
                question, originalValue, output => original.Ask(question.For(output)).ValueOrNull ?? double.NaN);
        return tolerances.For(question).Severity(originalValue, ourValue) <= 1
            || Math.Abs(originalValue - ourValue) <= explained;
    }
}
