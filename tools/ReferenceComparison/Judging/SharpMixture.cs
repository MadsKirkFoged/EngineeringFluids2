using CoolPropSharp;
using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>States and phases of mixtures from our library, in the form in which they can be tested.</summary>
internal static class SharpMixture
{
    /// <summary>The state that belongs to a question, or null if our library refuses it.</summary>
    public static StateOfMixture? StateAt(Question question)
    {
        Inputs inputs = question.Inputs;
        try
        {
            return StateOf(((MixtureModel)Fluid.Load(question.Fluid)).StateAt(
                PropertyOf(inputs.Name1), inputs.Value1, PropertyOf(inputs.Name2), inputs.Value2));
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    /// <summary>The phases into which our library splits a phase, or nothing if it finds none.</summary>
    public static PhaseOfMixture[] SplitPhase(PhaseOfMixture phase, StateOfMixture state, OriginalMixture mixture) =>
        PhasesAt(phase.Fractions, state, mixture, imposedPhase: null);

    /// <summary>A liquid with the temperature and pressure of a state, or null if there is none.</summary>
    public static PhaseOfMixture? LiquidOf(double[] amounts, StateOfMixture state, OriginalMixture mixture) =>
        PhasesAt(amounts, state, mixture, Phase.Liquid).FirstOrDefault();

    public static PhaseOfMixture[] PhasesAt(
        double[] amounts, StateOfMixture state, OriginalMixture mixture, Phase? imposedPhase)
    {
        const double Trace = 1e-60; // The original can return tiny negative fractions.
        try
        {
            var composition = Composition.FromAmounts([.. amounts.Select(amount => Math.Max(amount, Trace))]);
            return StateOf(mixture.Model.WithComposition(composition).StateAt(
                Property.Temperature, state.Temperature, Property.Pressure, state.Pressure, imposedPhase)).Phases;
        }
        catch (Exception error) when (error is FluidPropertyException or ArgumentException)
        {
            // There is no such state, or the search has led to amounts that are no numbers.
            return [];
        }
    }

    private static StateOfMixture StateOf(MixtureState state)
    {
        PhaseOfMixture PhaseOf(MixtureState phase, double amount) =>
            new([.. phase.Model.Composition], phase.MolarDensity, amount);

        return new StateOfMixture(state.Temperature, state.Pressure, state.VapourQuality is { } quality
            ? [PhaseOf(state.Liquid!, 1 - quality), PhaseOf(state.Vapour!, quality)]
            : [PhaseOf(state, 1)]);
    }

    private static Property PropertyOf(string name) => name switch
    {
        "T" => Property.Temperature,
        "P" => Property.Pressure,
        "Q" => Property.MolarQuality,
        "Dmolar" => Property.MolarDensity,
        "Hmolar" => Property.MolarEnthalpy,
        "Smolar" => Property.MolarEntropy,
        "Umolar" => Property.MolarInternalEnergy,
        _ => throw new ArgumentException($"The input '{name}' is not used here.", nameof(name)),
    };
}
