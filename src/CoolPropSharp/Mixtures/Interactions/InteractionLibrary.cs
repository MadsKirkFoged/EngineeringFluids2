using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>All that is known about the interactions of fluids: parameters of pairs, and the functions they name.</summary>
/// <param name="Pairs">Fitted parameters.</param>
/// <param name="DepartureFunctions">Departure functions by name.</param>
internal sealed record InteractionLibrary(BinaryPairLibrary Pairs, DepartureFunctionLibrary DepartureFunctions)
{
    private static readonly Lazy<InteractionLibrary> s_shipped = new(() => new InteractionLibrary(
        BinaryPairLibrary.Shipped, DepartureFunctionLibrary.Shipped));

    private static readonly Lazy<InteractionLibrary> s_newer = new(() => Shipped with
    {
        Pairs = Shipped.Pairs.With(DataArchive.ReadText("mixtures/newer_binary_pairs.json"), replaceExisting: true),
    });

    /// <summary>What comes with the library.</summary>
    public static InteractionLibrary Shipped => s_shipped.Value;

    /// <summary>The same with the pairs replaced for which there is a newer publication than the one that CoolProp uses.</summary>
    public static InteractionLibrary Newer => s_newer.Value;

    /// <summary>The interactions of all pairs of some fluids.</summary>
    /// <param name="fluids">The components.</param>
    /// <param name="estimate">The rule for pairs without fitted parameters, or null to refuse them.</param>
    /// <exception cref="UnknownFluidException">Nothing is known about a pair, and estimates are not allowed.</exception>
    public InteractionMatrix MatrixOf(ImmutableArray<FluidData> fluids, InteractionEstimate? estimate) =>
        InteractionMatrix.Create(
            fluids.Length, (i, j) => EquationOf(ParametersOf(fluids[i], fluids[j], estimate)));

    /// <summary>Adds the departure function to the parameters that name it.</summary>
    /// <exception cref="ArgumentException">There is no departure function with this name.</exception>
    public PairEquation EquationOf(BinaryInteraction parameters)
    {
        if (parameters.DepartureFactor == 0)
        {
            return new PairEquation(parameters, null);
        }

        string name = parameters.DepartureFunction ?? throw new ArgumentException(
            "The interaction has a factor for a departure function, but does not name the function.");
        return new PairEquation(
            parameters, new HelmholtzEnergy([DepartureFunctions.Find(name)], parameters.DepartureFactor));
    }

    private BinaryInteraction ParametersOf(FluidData first, FluidData second, InteractionEstimate? estimate)
    {
        if (first.Identity.CasNumber == second.Identity.CasNumber)
        {
            throw new UnknownFluidException(
                $"{first.Identity.Name} is in the mixture twice. Name it once, with the sum of both fractions.");
        }

        if (Pairs.Find(first, second) is { } fitted)
        {
            return fitted;
        }

        return estimate is { } rule
            ? EstimatedInteraction.Of(first, second, rule)
            : throw new UnknownFluidException(
                $"There are no parameters for a mixture of {first.Identity.Name} and {second.Identity.Name}. They can be estimated: "
                + $"set {nameof(MixtureOptions)}.{nameof(MixtureOptions.EstimateForUnknownPairs)} to "
                + $"{nameof(InteractionEstimate)}.{nameof(InteractionEstimate.LemmonMcLinden)} for a refrigerant with a hydrocarbon, "
                + $"or to {nameof(InteractionEstimate)}.{nameof(InteractionEstimate.Linear)} for any pair.");
    }
}
