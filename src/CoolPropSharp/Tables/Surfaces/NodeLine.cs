using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>The positions of the nodes of a table in one direction.</summary>
internal sealed class NodeLine
{
    /// <summary>
    /// Distance of the outermost nodes from the borders of a region. States on a border, such as saturated ones, are
    /// hard to calculate.
    /// </summary>
    private const double Margin = 0.001;

    private readonly double[] _positions;

    private NodeLine(double[] positions)
    {
        _positions = positions;
    }

    public int Count => _positions.Length;

    public ReadOnlySpan<double> Positions => _positions;

    public double this[int index] => _positions[index];

    /// <summary>Nodes with equal distances from 0 to 1.</summary>
    public static NodeLine Even(int count) =>
        new([.. Enumerable.Range(0, count).Select(i => (double)i / (count - 1))]);

    /// <summary>
    /// Nodes that crowd at both borders and leave a small margin. A polynomial through such nodes, those of Chebyshev
    /// and Lobatto, does not oscillate at the ends, and neither do the terms of the decomposition.
    /// </summary>
    public static NodeLine DenseAtBorders(int count) => new(
    [
        .. Enumerable.Range(0, count)
            .Select(i => 0.5 * (1 - Math.Cos(Math.PI * i / (count - 1))))
            .Select(position => Margin + (1 - 2 * Margin) * position),
    ]);

    /// <summary>
    /// Finds the cell of a position and the weights of its nodes. The outermost cells are continued to the borders.
    /// </summary>
    public CellPosition Locate(double position)
    {
        int index = SortedValues.IntervalOf(_positions, position);

        double width = _positions[index + 1] - _positions[index];
        return CellPosition.At(index, (position - _positions[index]) / width, width);
    }
}

/// <summary>
/// A cell of a table in one direction, and how much its two nodes count at a position in it.
/// </summary>
/// <remarks>
/// The weights are those of a cubic Hermite polynomial, which has given values and slopes at both ends of the cell. The
/// result is continuous from cell to cell, and so is its slope.
/// </remarks>
/// <param name="Index">Index of the first node of the cell.</param>
/// <param name="FirstValue">Weight of the value at the first node.</param>
/// <param name="FirstSlope">Weight of the slope at the first node.</param>
/// <param name="SecondValue">Weight of the value at the second node.</param>
/// <param name="SecondSlope">Weight of the slope at the second node.</param>
internal readonly record struct CellPosition(
    int Index, double FirstValue, double FirstSlope, double SecondValue, double SecondSlope)
{
    /// <param name="index">Index of the first node of the cell.</param>
    /// <param name="t">Position in the cell from 0 to 1.</param>
    /// <param name="width">Width of the cell.</param>
    public static CellPosition At(int index, double t, double width)
    {
        double rest = 1 - t;
        return new CellPosition(
            index,
            FirstValue: rest * rest * (1 + 2 * t),
            FirstSlope: rest * rest * t * width,
            SecondValue: t * t * (3 - 2 * t),
            SecondSlope: -t * t * rest * width);
    }
}
