using System.Collections.Immutable;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>A term that is a sum of products of a function of the density and a function of the temperature.</summary>
/// <remarks>
/// The classes derived from this one only translate the coefficients of a publication into <see cref="Summands"/>. All of
/// them are calculated in the same way: see <see cref="SummandTable"/>. An equation of state does not even calculate them one
/// by one, but adds up the summands of all its terms together.
/// </remarks>
internal abstract class SeparableTerm : IHelmholtzTerm
{
    private readonly Lazy<PreparedEnergy> _prepared;

    protected SeparableTerm(IEnumerable<Summand> summands)
    {
        Summands = [.. summands];
        _prepared = new Lazy<PreparedEnergy>(() => new HelmholtzEnergy([this]).Prepare());
    }

    public ImmutableArray<Summand> Summands { get; }

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta) =>
        sum.Add(_prepared.Value.At(tau).CompleteAt(delta).DividedByPowersOf(tau, delta), 1);
}
