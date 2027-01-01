using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>What a flash calculation of a mixture finds: enough to calculate every property without another search.</summary>
/// <param name="Overall">The condition of the whole mixture. Its density is that of both phases together.</param>
/// <param name="Phase">The phase.</param>
/// <param name="Boiling">Liquid and vapour, or null for a single phase.</param>
internal sealed record MixtureFlashResult(PhasePoint Overall, Phase Phase, BoilingMixture? Boiling = null)
{
    /// <summary>
    /// A uniform mixture. It is called liquid or gas after its density. Whether it can boil is not considered, as in the
    /// original.
    /// </summary>
    public static MixtureFlashResult SinglePhase(UniformPhase phase) => new(
        phase.Point, phase.Density > phase.Mixture.DensityBetweenGasAndLiquid ? Phase.Liquid : Phase.Gas);

    /// <summary>A mixture of liquid and vapour. Volumes add up, not densities.</summary>
    public static MixtureFlashResult TwoPhase(BoilingMixture boiling)
    {
        PhasePoint liquid = boiling.Liquid.Point;
        double volume = (1 - boiling.Quality) / liquid.Density + boiling.Quality / boiling.Vapour.Point.Density;
        return new MixtureFlashResult(liquid with { Density = 1 / volume }, Phase.TwoPhase, boiling);
    }
}

/// <summary>Liquid and vapour in equilibrium. Both have the same temperature, pressure and fugacities.</summary>
/// <param name="Liquid">The phase with the higher density in kg/m³.</param>
/// <param name="Vapour">The other phase.</param>
/// <param name="Quality">
/// Amount of vapour divided by total amount, from 0 to 1. Together with both compositions it gives back the composition of
/// the whole mixture.
/// </param>
internal sealed record BoilingMixture(MixturePhase Liquid, MixturePhase Vapour, double Quality);

/// <summary>One uniform phase of a mixture.</summary>
/// <param name="Composition">Composition of this phase.</param>
/// <param name="Point">Its condition.</param>
internal readonly record struct MixturePhase(Composition Composition, PhasePoint Point);
