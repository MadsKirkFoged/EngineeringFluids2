using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.MultiFluid;

/// <summary>What the equation of a mixture says about two components together.</summary>
/// <param name="Parameters">The parameters in the order of the two components.</param>
/// <param name="Departure">
/// F·alphar_ij, by which the pair departs from the corresponding-states part. Null when there is no such function.
/// </param>
internal sealed record PairEquation(BinaryInteraction Parameters, HelmholtzEnergy? Departure)
{
    /// <summary>The same with the two components in the opposite order.</summary>
    public PairEquation Reversed() => this with { Parameters = Parameters.Reversed() };
}

/// <summary>The interactions of every pair of components. It never changes.</summary>
internal sealed class InteractionMatrix
{
    private readonly PairEquation?[,] _pairs;

    private InteractionMatrix(PairEquation?[,] pairs) => _pairs = pairs;

    public int ComponentCount => _pairs.GetLength(0);

    /// <summary>The interaction of two different components in this order.</summary>
    public PairEquation this[int i, int j] => _pairs[i, j]
        ?? throw new ArgumentException($"The component {i} has no interaction with itself.");

    /// <param name="componentCount">The number of components.</param>
    /// <param name="pairOf">Returns the interaction for the indices of two components, the lower one first.</param>
    public static InteractionMatrix Create(int componentCount, Func<int, int, PairEquation> pairOf)
    {
        var pairs = new PairEquation?[componentCount, componentCount];
        for (int i = 0; i < componentCount; i++)
        {
            for (int j = i + 1; j < componentCount; j++)
            {
                pairs[i, j] = pairOf(i, j);
                pairs[j, i] = pairs[i, j]!.Reversed();
            }
        }

        return new InteractionMatrix(pairs);
    }

    /// <summary>Returns the same matrix with another interaction for one pair.</summary>
    public InteractionMatrix With(int i, int j, PairEquation pair)
    {
        var pairs = (PairEquation?[,])_pairs.Clone();
        pairs[i, j] = pair;
        pairs[j, i] = pair.Reversed();
        return new InteractionMatrix(pairs);
    }

    /// <summary>Returns the interactions of some of the components.</summary>
    /// <param name="components">Their indices in the new order.</param>
    public InteractionMatrix Among(IReadOnlyList<int> components) =>
        Create(components.Count, (i, j) => this[components[i], components[j]]);
}
