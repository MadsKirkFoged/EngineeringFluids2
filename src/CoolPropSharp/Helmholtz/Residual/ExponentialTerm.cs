using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>
/// alpha = sum of n·delta^d·tau^t·exp(-c·delta^l - omega·tau^m).
/// </summary>
/// <remarks>
/// The backbone of every equation of state. With omega = 0 it is the classic polynomial and exponential form of
/// Setzmann and Wagner; the factor in tau comes from Lemmon and Jacobsen, J. Phys. Chem. Ref. Data 34 (2005) 69,
/// for R125 and from de Reuck and Craven (1993) for methanol.
/// </remarks>
internal sealed class ExponentialTerm(ImmutableArray<ExponentialCoefficients> rows)
    : SeparableTerm(rows.Select(SummandOf))
{
    private static Summand SummandOf(ExponentialCoefficients row) => new(
        row.N,
        row.C == 0 ? new DensityFactor(row.D) : new DensityFactor(row.D, row.C, row.L),
        row.Omega == 0 ? new TemperatureFactor(row.T) : new TemperatureFactor(row.T, row.Omega, row.M));
}
