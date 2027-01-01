using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// The values of one property in one region, stored as a short sum of products: value = sum over k of u_k(across) *
/// v_k(along).
/// </summary>
/// <remarks>
/// <para>
/// A property hardly ever needs more than 20 such terms, which are found by a singular value decomposition of the
/// sampled values. Instead of a surface, only curves have to be interpolated, which makes the table small and fast.
/// </para>
/// <para>
/// Each curve is a cubic polynomial between two nodes. Its slopes at the nodes are those of a natural cubic spline.
/// </para>
/// </remarks>
internal sealed class DecomposedTable
{
    private readonly bool _isLogarithmic;
    private readonly TermCurves _across;
    private readonly TermCurves _along;

    /// <param name="isLogarithmic">Whether the values are the logarithms of the property.</param>
    /// <param name="across">The curves u.</param>
    /// <param name="along">The curves v.</param>
    public DecomposedTable(bool isLogarithmic, TermCurves across, TermCurves along)
    {
        _isLogarithmic = isLogarithmic;
        _across = across;
        _along = along;
    }

    /// <summary>The curves u, for writing the table to a file.</summary>
    public TermCurves Across => _across;

    /// <summary>The curves v, for writing the table to a file.</summary>
    public TermCurves Along => _along;

    /// <summary>Decomposes sampled values.</summary>
    /// <param name="values">One row per node across the region, and in it one value per node along the region.</param>
    /// <param name="isLogarithmic">Whether the values are logarithms.</param>
    /// <param name="across">The nodes across the region.</param>
    /// <param name="along">The nodes along the region.</param>
    /// <param name="rank">Number of terms.</param>
    public static DecomposedTable Of(
        double[][] values, bool isLogarithmic, NodeLine across, NodeLine along, int rank)
    {
        SingularValueDecomposition terms = SingularValueDecomposition.Of(values);
        double[][] scaled =
        [
            .. Enumerable.Range(0, rank)
                .Select(k => Array.ConvertAll(terms.RowVectors[k], value => terms.Values[k] * value)),
        ];
        return new DecomposedTable(
            isLogarithmic, new TermCurves(across, terms.ColumnVectors[..rank]), new TermCurves(along, scaled));
    }

    /// <summary>Returns the property at a point, in its own unit.</summary>
    public double At(in CellPosition across, in CellPosition along)
    {
        double value = TermCurves.SumOfProducts(_across, across, _along, along);
        return _isLogarithmic ? Math.Exp(value) : value;
    }
}

/// <summary>Several curves over the same nodes, one for each term of a <see cref="DecomposedTable"/>.</summary>
internal sealed class TermCurves
{
    private readonly int _termCount;

    // The values of all terms at one node are neighbours in memory, because a table needs them together.
    private readonly double[] _values;
    private readonly double[] _slopes;

    /// <param name="nodes">The nodes.</param>
    /// <param name="curves">For each term its values at the nodes.</param>
    public TermCurves(NodeLine nodes, double[][] curves)
    {
        Curves = curves;
        _termCount = curves.Length;
        _values = NodeByNode(curves);
        _slopes = NodeByNode(
            Array.ConvertAll(curves, curve => new NaturalCubicSpline(nodes.Positions, curve).Slopes()));
    }

    /// <summary>For each term its values at the nodes.</summary>
    public double[][] Curves { get; }

    /// <summary>Returns the sum over all terms of the product of two curves.</summary>
    public static double SumOfProducts(
        TermCurves first, in CellPosition atFirst, TermCurves second, in CellPosition atSecond)
    {
        int count = first._termCount;
        CellView a = first.ViewOf(atFirst.Index);
        CellView b = second.ViewOf(atSecond.Index);
        double sum = 0;
        for (int k = 0; k < count; k++)
        {
            sum += a.ValueOf(k, atFirst) * b.ValueOf(k, atSecond);
        }

        return sum;
    }

    private CellView ViewOf(int node)
    {
        int start = node * _termCount;
        return new CellView(
            _values.AsSpan(start, 2 * _termCount), _slopes.AsSpan(start, 2 * _termCount), _termCount);
    }

    private static double[] NodeByNode(double[][] curves)
    {
        int nodeCount = curves[0].Length;
        var values = new double[nodeCount * curves.Length];
        for (int k = 0; k < curves.Length; k++)
        {
            for (int node = 0; node < nodeCount; node++)
            {
                values[node * curves.Length + k] = curves[k][node];
            }
        }

        return values;
    }

    /// <summary>The values and slopes of all terms at the two nodes of a cell.</summary>
    private readonly ref struct CellView(ReadOnlySpan<double> values, ReadOnlySpan<double> slopes, int termCount)
    {
        private readonly ReadOnlySpan<double> _values = values;
        private readonly ReadOnlySpan<double> _slopes = slopes;

        public double ValueOf(int term, in CellPosition position) =>
            position.FirstValue * _values[term]
            + position.FirstSlope * _slopes[term]
            + position.SecondValue * _values[term + termCount]
            + position.SecondSlope * _slopes[term + termCount];
    }
}
