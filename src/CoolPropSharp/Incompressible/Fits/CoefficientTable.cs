using System.Collections.Immutable;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Incompressible.Fits;

/// <summary>
/// The coefficients of a curve in temperature that change with the composition: row i belongs to term i of the curve,
/// and its columns are a polynomial in (fraction - base fraction), lowest power first.
/// </summary>
/// <remarks>A pure liquid has one column, so nothing depends on the fraction.</remarks>
internal sealed record CoefficientTable(ImmutableArray<ImmutableArray<double>> Rows, double BaseFraction)
{
    /// <summary>The coefficients of the curve at one composition.</summary>
    public double[] AtFraction(double fraction) =>
        [.. Rows.Select(row => Polynomial.At(fraction - BaseFraction, row.AsSpan()))];
}
