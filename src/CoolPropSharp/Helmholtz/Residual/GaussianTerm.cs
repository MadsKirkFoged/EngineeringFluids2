using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>
/// alpha = sum of n·delta^d·tau^t·exp(-eta·(delta - epsilon)² - beta·(tau - gamma)²).
/// </summary>
/// <remarks>
/// Bell-shaped terms that shape the critical region: Setzmann and Wagner, J. Phys. Chem. Ref. Data 20 (1991) 1061.
/// </remarks>
internal sealed class GaussianTerm(ImmutableArray<GaussianCoefficients> rows) : SeparableTerm(rows.Select(SummandOf))
{
    private static Summand SummandOf(GaussianCoefficients row) => new(
        row.N,
        new DensityFactor(row.D, Eta: row.Eta, Epsilon: row.Epsilon),
        new TemperatureFactor(row.T, Beta: row.Beta, Gamma: row.Gamma));
}
