using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>
/// alpha = sum of n·delta^d·tau^t·exp(-eta·(delta - epsilon)² - beta·(delta - gamma)).
/// </summary>
/// <remarks>
/// The departure functions of the GERG-2008 mixture model: Kunz and Wagner, J. Chem. Eng. Data 57 (2012) 3032.
/// Unlike in <see cref="GaussianTerm"/>, beta and gamma act on the density here, not on the temperature.
/// </remarks>
internal sealed class GergGaussianTerm(ImmutableArray<GaussianCoefficients> rows)
    : SeparableTerm(rows.Select(SummandOf))
{
    /// <summary>The simple terms have eta = beta = 0. Without the other two numbers, equal functions are recognised.</summary>
    private static Summand SummandOf(GaussianCoefficients row) => new(
        row.N,
        new DensityFactor(
            row.D,
            Eta: row.Eta,
            Epsilon: row.Eta == 0 ? 0 : row.Epsilon,
            Beta: row.Beta,
            Gamma: row.Beta == 0 ? 0 : row.Gamma),
        new TemperatureFactor(row.T));
}
