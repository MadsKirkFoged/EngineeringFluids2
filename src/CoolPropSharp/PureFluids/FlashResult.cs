using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids;

/// <summary>What a flash calculation finds: enough to calculate every property without another search.</summary>
/// <param name="Temperature">In K. Between that of liquid and vapour for a boiling blend.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Density">In mol/m³, of the whole fluid.</param>
/// <param name="Phase">The phase.</param>
internal sealed record FlashResult(double Temperature, double Pressure, double Density, Phase Phase)
{
    /// <summary>
    /// The fluid as if it were uniform, or null if the search did not need it. It saves calculating the same state again.
    /// </summary>
    public HomogeneousState? Uniform { get; init; }

    /// <summary>Liquid and vapour, or null for a single phase.</summary>
    public TwoPhaseProperties? Boiling { get; init; }

    /// <summary>A mixture of liquid and vapour.</summary>
    /// <param name="equation">The equation of state.</param>
    /// <param name="phases">The phases in equilibrium.</param>
    /// <param name="quality">
    /// Amount of vapour divided by total amount. Rounding may leave it just outside of its range, so it is limited to
    /// values from 0 to 1.
    /// </param>
    public static FlashResult TwoPhase(EquationOfState equation, SaturatedPhases phases, double quality) =>
        TwoPhase(new TwoPhaseProperties(equation, phases, Math.Clamp(quality, 0, 1)));

    /// <summary>A mixture of liquid and vapour.</summary>
    public static FlashResult TwoPhase(TwoPhaseProperties mixture)
    {
        (PhasePoint liquid, PhasePoint vapour) = mixture.Phases;
        return new FlashResult(
            mixture.Between(liquid.Temperature, vapour.Temperature),
            mixture.Between(liquid.Pressure, vapour.Pressure),
            mixture.Density,
            Phase.TwoPhase)
        {
            Boiling = mixture,
        };
    }
}
