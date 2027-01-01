using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Tables.Grids;

/// <summary>Interpolates with one polynomial of third degree in x and y per cell.</summary>
/// <remarks>
/// <para>
/// The polynomial has the values, the slopes f_x and f_y and the mixed derivative f_xy of the table at the four corners of the
/// cell. So values and slopes do not jump at the border to the next cell. See
/// https://en.wikipedia.org/wiki/Bicubic_interpolation.
/// </para>
/// <para>
/// It is never written down with its 16 coefficients. Along any line of constant x or y it is an ordinary cubic. That line is
/// constructed first, from the two edges that it crosses, which are cubics as well.
/// </para>
/// </remarks>
internal sealed class BicubicInterpolation(UniformTable table) : IGridInterpolation
{
    /// <inheritdoc/>
    public GridPosition PositionOf(double x, double y) => new(table.Columns.IntervalOf(x), table.Rows.IntervalOf(y));

    /// <inheritdoc/>
    public bool Contains(GridPosition cell) =>
        cell.Column >= 0 && cell.Column < table.Columns.Count - 1 && cell.Row >= 0 && cell.Row < table.Rows.Count - 1;

    /// <inheritdoc/>
    public GridPosition[] NodesOf(GridPosition cell) => Corners(cell);

    /// <inheritdoc/>
    public double ColumnDistance(GridPosition cell, double x) =>
        DistanceToInterval(table.Columns.PlaceOf(x) - cell.Column);

    /// <inheritdoc/>
    public double ColumnOffset(GridPosition cell, double x) => ColumnDistance(cell, x);

    /// <inheritdoc/>
    public double RowDistance(GridPosition cell, double y) => DistanceToInterval(table.Rows.PlaceOf(y) - cell.Row);

    /// <inheritdoc/>
    /// <remarks>
    /// The polynomial has the right values and slopes at both ends of its cell. So its error grows with the square of the distance to the
    /// near end, multiplied by the square of the distance to the far one. Only below the cell does the far end not matter: all lower
    /// pressures together are not farther from it than one step upwards.
    /// </remarks>
    public double ShareOfError(GridPosition cell, double x, double y, double distanceToCurve)
    {
        double near = double.Hypot(ColumnDistance(cell, x), RowDistance(cell, y));
        if (near == 0)
        {
            return 0;
        }

        double far = near + 1;
        double shareOfNear = near / (near + distanceToCurve);
        double shareOfFar = y < table.Rows[cell.Row] ? 1 : far / (far + distanceToCurve);
        double share = shareOfNear * shareOfFar;
        return share * share;
    }

    /// <inheritdoc/>
    public double ShareOfErrorInSlopes(GridPosition cell, double x, double y, double distanceToCurve) =>
        ShareOfError(cell, x, y, distanceToCurve);

    /// <inheritdoc/>
    public double Value(Property property, GridPosition cell, double x, double y) =>
        AlongRow(property, cell, y).At(XInCell(cell, x));

    /// <inheritdoc/>
    public Gradient Slopes(Property property, GridPosition cell, double x, double y) => new(
        AlongRow(property, cell, y).SlopeAt(XInCell(cell, x)) / Width(cell),
        AlongColumn(property, cell, x).SlopeAt(YInCell(cell, y)) / Height(cell));

    /// <inheritdoc/>
    public double[] SolveForX(Property property, double value, GridPosition cell, double y)
    {
        double[] roots = AlongRow(property, cell, y).Solve(value);
        return Array.ConvertAll(roots, root => table.Columns[cell.Column] + root * Width(cell));
    }

    /// <inheritdoc/>
    public double[] SolveForY(Property property, double value, GridPosition cell, double x)
    {
        double[] roots = AlongColumn(property, cell, x).Solve(value);
        return Array.ConvertAll(roots, root => table.Rows[cell.Row] + root * Height(cell));
    }

    /// <summary>The corners of a cell: lower left, lower right, upper left, upper right.</summary>
    public static GridPosition[] Corners(GridPosition cell) =>
        [cell, cell.Moved(1, 0), cell.Moved(0, 1), cell.Moved(1, 1)];

    private double Width(GridPosition cell) => table.Columns[cell.Column + 1] - table.Columns[cell.Column];

    private double Height(GridPosition cell) => table.Rows[cell.Row + 1] - table.Rows[cell.Row];

    /// <summary>From 0 at the left to 1 at the right edge.</summary>
    private double XInCell(GridPosition cell, double x) => (x - table.Columns[cell.Column]) / Width(cell);

    /// <summary>
    /// From 0 at the lower to 1 at the upper edge. It is proportional to the pressure itself, although the rows have the same
    /// distance only on a logarithmic scale.
    /// </summary>
    private double YInCell(GridPosition cell, double y) => (y - table.Rows[cell.Row]) / Height(cell);

    /// <summary>The polynomial from the left to the right edge of a cell, for one y.</summary>
    private HermiteCubic AlongRow(Property property, GridPosition cell, double y)
    {
        (double t, double height, double width) = (YInCell(cell, y), Height(cell), Width(cell));
        (double leftValue, double leftSlope) = OnEdge(cell);
        (double rightValue, double rightSlope) = OnEdge(cell.Moved(1, 0));
        return new HermiteCubic(leftValue, rightValue, leftSlope * width, rightSlope * width);

        (double Value, double SlopeOfX) OnEdge(GridPosition lowerEnd)
        {
            NodeValues lower = table.ValuesOf(property, lowerEnd);
            NodeValues upper = table.ValuesOf(property, lowerEnd.Moved(0, 1));
            return (
                new HermiteCubic(lower.Value, upper.Value, lower.Y * height, upper.Y * height).At(t),
                new HermiteCubic(lower.X, upper.X, lower.XY * height, upper.XY * height).At(t));
        }
    }

    /// <summary>The polynomial from the lower to the upper edge of a cell, for one x.</summary>
    private HermiteCubic AlongColumn(Property property, GridPosition cell, double x)
    {
        (double t, double height, double width) = (XInCell(cell, x), Height(cell), Width(cell));
        (double lowerValue, double lowerSlope) = OnEdge(cell);
        (double upperValue, double upperSlope) = OnEdge(cell.Moved(0, 1));
        return new HermiteCubic(lowerValue, upperValue, lowerSlope * height, upperSlope * height);

        (double Value, double SlopeOfY) OnEdge(GridPosition leftEnd)
        {
            NodeValues left = table.ValuesOf(property, leftEnd);
            NodeValues right = table.ValuesOf(property, leftEnd.Moved(1, 0));
            return (
                new HermiteCubic(left.Value, right.Value, left.X * width, right.X * width).At(t),
                new HermiteCubic(left.Y, right.Y, left.XY * width, right.XY * width).At(t));
        }
    }

    /// <summary>How far a place is outside the interval from 0 to 1.</summary>
    private static double DistanceToInterval(double place) => Math.Max(0, Math.Max(-place, place - 1));
}
