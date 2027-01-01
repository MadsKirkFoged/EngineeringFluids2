using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Grids;

/// <summary>Interpolates with a Taylor series of second degree around the nearest point of the grid.</summary>
/// <remarks>
/// The method is known as tabular Taylor series extrapolation (TTSE). Halfway between two points the value jumps a little from
/// one series to the other.
/// </remarks>
internal sealed class TaylorInterpolation(UniformTable table) : IGridInterpolation
{
    /// <inheritdoc/>
    public GridPosition PositionOf(double x, double y) => new(table.Columns.NearestTo(x), table.Rows.NearestTo(y));

    /// <inheritdoc/>
    public bool Contains(GridPosition node) =>
        node.Column >= 0 && node.Column < table.Columns.Count && node.Row >= 0 && node.Row < table.Rows.Count;

    /// <inheritdoc/>
    public GridPosition[] NodesOf(GridPosition node) => [node];

    /// <inheritdoc/>
    public double ColumnDistance(GridPosition node, double x) => Beyond(table.Columns.PlaceOf(x) - node.Column);

    /// <inheritdoc/>
    public double ColumnOffset(GridPosition node, double x) => Math.Abs(table.Columns.PlaceOf(x) - node.Column);

    /// <inheritdoc/>
    public double RowDistance(GridPosition node, double y) => Beyond(table.Rows.PlaceOf(y) - node.Row);

    /// <inheritdoc/>
    /// <remarks>
    /// A series is a little wrong everywhere except at its point. But in its own place it is used as it is, so the share begins at the
    /// edge of that place. It grows with the square of the distance, so that neither the value nor its slope jumps there.
    /// </remarks>
    public double ShareOfError(GridPosition node, double x, double y, double distanceToCurve)
    {
        double distance = double.Hypot(ColumnDistance(node, x), RowDistance(node, y));
        double share = distance == 0 ? 0 : distance / (distance + distanceToCurve);
        return share * share;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The first term that a series of second degree lacks is the third power of the distance from its point. If the law for the values
    /// were used here, the whole error would arise between the edge of the place and the curve. With the curve just outside that edge, the
    /// slope would have no limit.
    /// </remarks>
    public double ShareOfErrorInSlopes(GridPosition node, double x, double y, double distanceToCurve)
    {
        double distance = double.Hypot(ColumnOffset(node, x), table.Rows.PlaceOf(y) - node.Row);
        double share = distance == 0 ? 0 : distance / (distance + distanceToCurve);
        return share * share * share;
    }

    /// <inheritdoc/>
    public double Value(Property property, GridPosition node, double x, double y)
    {
        NodeValues f = table.ValuesOf(property, node);
        (double dx, double dy) = Offset(node, x, y);
        return f.Value + dx * f.X + dy * f.Y + 0.5 * dx * dx * f.XX + 0.5 * dy * dy * f.YY + dx * dy * f.XY;
    }

    /// <inheritdoc/>
    public Gradient Slopes(Property property, GridPosition node, double x, double y)
    {
        NodeValues f = table.ValuesOf(property, node);
        (double dx, double dy) = Offset(node, x, y);
        return new Gradient(f.X + dx * f.XX + dy * f.XY, f.Y + dy * f.YY + dx * f.XY);
    }

    /// <inheritdoc/>
    public double[] SolveForX(Property property, double value, GridPosition node, double y)
    {
        NodeValues f = table.ValuesOf(property, node);
        double x = table.Columns[node.Column];
        double dy = y - table.Rows[node.Row];
        double[] offsets = RealRoots.OfQuadratic(
            0.5 * f.XX, f.X + dy * f.XY, f.Value - value + dy * f.Y + 0.5 * dy * dy * f.YY);
        return Array.ConvertAll(offsets, dx => x + dx);
    }

    /// <inheritdoc/>
    public double[] SolveForY(Property property, double value, GridPosition node, double x)
    {
        NodeValues f = table.ValuesOf(property, node);
        double y = table.Rows[node.Row];
        double dx = x - table.Columns[node.Column];
        double slope = f.Y + dx * f.XY;
        double[] offsets = RealRoots.OfQuadratic(
            0.5 * f.YY, slope, f.Value - value + dx * f.X + 0.5 * dx * dx * f.XX);

        // A parabola has a second branch where the density falls with pressure. No stable fluid does this.
        return [.. offsets.Where(dy => (slope + dy * f.YY) * f.Y > 0).Select(dy => y + dy)];
    }

    /// <summary>How far a place is beyond the middle between a point and the next one.</summary>
    private static double Beyond(double offset) => Math.Max(0, Math.Abs(offset) - 0.5);

    private (double X, double Y) Offset(GridPosition node, double x, double y) =>
        (x - table.Columns[node.Column], y - table.Rows[node.Row]);
}
