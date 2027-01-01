using System.Collections.Immutable;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>
/// The mixing rule of van der Waals: a is the sum of x_i·x_j·(1 - k_ij)·√(a_i·a_j), and b is the sum of x_i·b_i.
/// </summary>
/// <param name="components">The constants of the components.</param>
/// <param name="interactions">The binary interaction parameters k_ij, a symmetric matrix.</param>
internal sealed class ClassicalMixing(ImmutableArray<CubicComponent> components, InteractionMatrix interactions)
    : IMixingRule
{
    /// <summary>
    /// The last attractions between pairs that were calculated. They only depend on temperature, and a search asks for many
    /// compositions and densities at the same one. The object is replaced as a whole, so that several threads can use this one.
    /// </summary>
    private PairsAtTau? _lastPairs;

    public InteractionMatrix Interactions => interactions;

    /// <inheritdoc/>
    public CompositionSeries AttractionAt(double tau, ReadOnlySpan<double> fractions, CompositionOrder order)
    {
        PairsAtTau? last = _lastPairs;
        if (last?.Tau != tau)
        {
            _lastPairs = last = new PairsAtTau(tau, PairsAt(tau));
        }

        PowerSeries[,] pairs = last.Attractions;
        return CompositionSeries.Quadratic(fractions, order, (i, j) => pairs[i, j]);
    }

    /// <inheritdoc/>
    public MixtureVolume CovolumeOf(ReadOnlySpan<double> fractions) =>
        MixtureVolume.Linear(fractions, i => components[i].Covolume);

    /// <summary>The same rule with other parameters.</summary>
    public ClassicalMixing With(InteractionMatrix others) => new(components, others);

    /// <inheritdoc/>
    public IMixingRule With(ImmutableArray<CubicComponent> others) => new ClassicalMixing(others, interactions);

    /// <inheritdoc/>
    public IMixingRule Among(IReadOnlyList<int> chosen) =>
        new ClassicalMixing([.. chosen.Select(i => components[i])], interactions.Among(chosen));

    /// <summary>(1 - k_ij)·√(a_i·a_j) at [i, j].</summary>
    private PowerSeries[,] PairsAt(double tau)
    {
        int n = components.Length;
        PowerSeries[] roots = [.. components.Select(component => component.RootOfAttractionAt(tau))];
        var pairs = new PowerSeries[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                pairs[i, j] = (1 - interactions[i, j]) * (roots[i] * roots[j]);
            }
        }

        return pairs;
    }

    /// <param name="Tau">1 K / T.</param>
    /// <param name="Attractions">The attraction of each pair as a function of tau.</param>
    private sealed record PairsAtTau(double Tau, PowerSeries[,] Attractions);
}
