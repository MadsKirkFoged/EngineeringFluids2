using System.Collections.Immutable;
using CoolPropSharp.Helmholtz.Residual;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// The ideal-gas part or the residual part of an equation of state: the sum of its terms, multiplied by a constant
/// factor that is 1 for every fluid in the data folder.
/// </summary>
/// <remarks>It never changes after construction and can be shared between threads.</remarks>
internal sealed class HelmholtzEnergy(ImmutableArray<IHelmholtzTerm> terms, double prefactor = 1) : IHelmholtzTerm
{
    public ImmutableArray<IHelmholtzTerm> Terms { get; } = terms;

    public double Prefactor { get; } = prefactor;

    /// <summary>Returns the value and all derivatives up to total order four.</summary>
    /// <param name="tau">Inverse reduced temperature, T_reducing / T. Must be positive.</param>
    /// <param name="delta">Reduced density, rho / rho_reducing. Must be positive.</param>
    public HelmholtzDerivatives At(double tau, double delta)
    {
        var sum = new HelmholtzDerivatives();
        AddTo(ref sum, tau, delta);
        return sum;
    }

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        if (Prefactor == 1)
        {
            AddTerms(ref sum, tau, delta);
            return;
        }

        var unscaled = new HelmholtzDerivatives();
        AddTerms(ref unscaled, tau, delta);
        sum.Add(unscaled, Prefactor);
    }

    /// <summary>
    /// Returns a new energy with one more term. This is how a reference state for enthalpy and entropy is applied:
    /// it adds an <see cref="IdealGas.OffsetTerm"/>.
    /// </summary>
    public HelmholtzEnergy With(IHelmholtzTerm term) => new(Terms.Add(term), Prefactor);

    /// <summary>
    /// Arranges the terms for many fast calculations, which takes some time once. An equation of state does it when it is
    /// created.
    /// </summary>
    public PreparedEnergy Prepare() => Terms.Any(term => term is SeparableTerm or HelmholtzEnergy)
        ? new SummandTable([this]).Sum()
        : SummandTable.WithoutSummands(Terms, Prefactor);

    private void AddTerms(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        foreach (IHelmholtzTerm term in Terms)
        {
            term.AddTo(ref sum, tau, delta);
        }
    }
}
