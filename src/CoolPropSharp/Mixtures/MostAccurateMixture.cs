using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.AmmoniaWater;

namespace CoolPropSharp.Mixtures;

/// <summary>Chooses the most accurate equation for a mixture.</summary>
internal static class MostAccurateMixture
{
    /// <summary>Creates the mixture of some fluids.</summary>
    /// <param name="fluids">The data of each fluid.</param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="options">Settings.</param>
    /// <param name="library">Contains the reference fluids that some models for transport properties need.</param>
    /// <exception cref="UnknownFluidException">There are no parameters for a pair of the fluids.</exception>
    public static MixtureModel Create(
        ImmutableArray<FluidData> fluids, Composition composition, MixtureOptions options, FluidLibrary library) =>
        AmmoniaWaterEquation.Describes(fluids)
            ? AmmoniaWaterModel.Create(fluids, composition, options)
            : MultiFluidModel.Create(fluids, composition, options, library);
}
