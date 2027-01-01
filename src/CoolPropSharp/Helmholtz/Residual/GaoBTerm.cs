using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>
/// alpha = sum of n·delta^d·tau^t·exp(eta·(delta - epsilon)² + 1/(b + beta·(tau - gamma)²)).
/// </summary>
/// <remarks>
/// Used for ammonia only: Gao, Wu, Bell, Harvey and Lemmon, J. Phys. Chem. Ref. Data 52 (2023) 013102. The data file
/// stores eta with the opposite sign of the publication, hence the plus sign in front of it.
/// </remarks>
internal sealed class GaoBTerm(ImmutableArray<GaoBCoefficients> rows) : SeparableTerm(rows.Select(SummandOf))
{
    private static Summand SummandOf(GaoBCoefficients row) => new(
        row.N,
        new DensityFactor(row.D, Eta: -row.Eta, Epsilon: row.Epsilon),
        new TemperatureFactor(row.T, Parabola: new Parabola(row.B, row.Beta, row.Gamma)));
}
