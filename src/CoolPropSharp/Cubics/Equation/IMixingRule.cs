using System.Collections.Immutable;
using CoolPropSharp.Mixtures;

namespace CoolPropSharp.Cubics;

/// <summary>Calculates the attraction a and the covolume b of a mixture from those of its components.</summary>
internal interface IMixingRule
{
    /// <summary>a(T) in J·m³/mol², as a function of tau = 1 K / T.</summary>
    CompositionSeries AttractionAt(double tau, ReadOnlySpan<double> fractions, CompositionOrder order);

    /// <summary>b in m³/mol.</summary>
    MixtureVolume CovolumeOf(ReadOnlySpan<double> fractions);

    /// <summary>The same rule for components with other constants.</summary>
    /// <param name="others">As many as before, in the same order.</param>
    IMixingRule With(ImmutableArray<CubicComponent> others);

    /// <summary>The same rule for some of the components only.</summary>
    /// <param name="components">Their indices.</param>
    IMixingRule Among(IReadOnlyList<int> components);
}
