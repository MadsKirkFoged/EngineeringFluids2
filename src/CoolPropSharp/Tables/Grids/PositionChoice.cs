namespace CoolPropSharp.Tables.Grids;

/// <summary>Chooses the position whose formula describes a state.</summary>
/// <remarks>
/// <para>
/// Normally that is the state's own position, the one that contains it. Beside a hole it cannot be used, and in a table of
/// temperature neither can a position with points on both sides of the saturation curve: its formula would mix the densities
/// of liquid and gas. Then a position nearby, a substitute, stands in for it.
/// </para>
/// <para>
/// The original does not check the sides: see 09-B1 in docs/DIFFERENCES.md. docs/GRID-SEARCH.md gives an overview, and tells for
/// every number below whether it was measured or chosen.
/// </para>
/// </remarks>
internal sealed class PositionChoice(UniformTable table, IGridInterpolation interpolation)
{
    /// <summary>
    /// How far a formula may be used outside its place beside the saturation curve, in steps of the grid. Farther away its error
    /// becomes too large.
    /// </summary>
    public const int LongestExtrapolation = 3;

    /// <summary>
    /// The same above the critical pressure. There, holes are not boiling but frozen, and the melting curve is not to be passed.
    /// </summary>
    private const int LongestExtrapolationWithoutBoiling = 1;

    /// <summary>
    /// The same for a liquid at a lower pressure than the formula is made for. Pressures in the table are multiples of each
    /// other, so all the lower ones together are not farther away than the next higher one.
    /// </summary>
    public const int LongestExtrapolationOfLiquidToLowerPressure = 16;

    /// <summary>
    /// How much worse a step to another pressure is than one to another enthalpy or temperature when a formula for a gas is
    /// chosen.
    /// </summary>
    private const double WeightOfPressureInGas = 1.5;

    /// <summary>Distances are compared with this allowance, in steps of the grid.</summary>
    private const double RoundingError = 1e-9;

    /// <summary>
    /// The neighbours in the order in which the original looks for a substitute. It never takes one at the edge of the table.
    /// </summary>
    private static readonly (int Columns, int Rows)[] s_neighbours =
        [(-1, 0), (1, 0), (0, 1), (0, -1), (-1, -1), (1, -1), (1, 1), (-1, 1)];

    /// <summary>How many columns a substitute may be away.</summary>
    public static IEnumerable<int> ColumnOffsets => Offsets(-LongestExtrapolation, LongestExtrapolation);

    /// <summary>How many rows a substitute may be away.</summary>
    public static IEnumerable<int> RowOffsets(FluidSide side) => Offsets(
        -LongestExtrapolation,
        side == FluidSide.Liquid ? LongestExtrapolationOfLiquidToLowerPressure : LongestExtrapolation);

    /// <summary>How far a state may be outside its substitute, in steps of the grid.</summary>
    public static int Reach(FluidSide side) =>
        side == FluidSide.Any ? LongestExtrapolationWithoutBoiling : LongestExtrapolation;

    /// <summary>Returns the position that contains a place, no matter whether it can be used.</summary>
    public GridPosition OwnPosition(double x, double y) => interpolation.PositionOf(x, y);

    /// <summary>Finds the position for a place in the table, or returns null if there is none near enough.</summary>
    /// <param name="x">Enthalpy or temperature.</param>
    /// <param name="y">Pressure in Pa.</param>
    /// <param name="side">The side of the saturation curve.</param>
    public GridPoint? At(double x, double y, FluidSide side)
    {
        GridPosition own = OwnPosition(x, y);
        GridPosition? chosen = IsUsable(own, side) && HasDensityOfSide(new GridPoint(x, y, own), side)
            ? own
            : NearestSubstitute(x, y, own, side) ?? NeighbourOfHole(own, side);
        return chosen is { } position ? new GridPoint(x, y, position) : null;
    }

    /// <summary>
    /// Returns the point whose formula is probably the most exact, or null if every one is too far outside its position.
    /// </summary>
    public GridPoint? Nearest(IEnumerable<GridPoint> points, FluidSide side, double longestDistance) => points
        .Where(point => IsWithin(longestDistance, point, side))
        .Cast<GridPoint?>()
        .MinBy(point => ExpectedErrorOf(point!.Value, side));

    /// <summary>Whether a point is not farther outside its position than a distance in steps of the grid.</summary>
    public bool IsWithin(double distance, GridPoint point, FluidSide side) =>
        DistanceOf(point, side) < distance + RoundingError;

    /// <summary>
    /// Returns how far a point is outside its position, in steps of the grid. For a liquid, steps to lower pressures count less.
    /// </summary>
    public double DistanceOf(GridPoint point, FluidSide side)
    {
        double weight = side == FluidSide.Liquid ? WeightOfPressureInLiquid(point) : 1;
        return double.Hypot(
            interpolation.ColumnDistance(point.Position, point.X),
            weight * interpolation.RowDistance(point.Position, point.Y));
    }

    /// <summary>
    /// Returns a point of the table if it is liquid, or the point at the next higher pressure that is. Returns null if there is
    /// none near enough, or if its density depends on the pressure.
    /// </summary>
    public GridPosition? ColdLiquidAt(GridPosition node)
    {
        int highestRow = Math.Min(table.Rows.Count - 1, node.Row + LongestExtrapolationOfLiquidToLowerPressure);
        for (GridPosition candidate = node; candidate.Row <= highestRow; candidate = candidate.Moved(0, 1))
        {
            if (table.HasValues(candidate) && table.IsOnSide(candidate, FluidSide.Liquid))
            {
                return table.IsNearlyIncompressible(candidate) ? candidate : null;
            }
        }

        return null;
    }

    // ---- What a position can be used for. ----

    /// <summary>Whether a position exists and has no hole among its points.</summary>
    public bool HasValues(GridPosition position) =>
        interpolation.Contains(position) && Array.TrueForAll(interpolation.NodesOf(position), table.HasValues);

    /// <summary>Whether a position can be used for a state that it contains.</summary>
    public bool IsUsable(GridPosition position, FluidSide side) =>
        HasValues(position) && (!table.JumpsAtSaturation || IsOnSide(position, side));

    /// <summary>
    /// Whether a position can be used for a state beside it. It must not belong to the other side of the saturation curve, even
    /// if a boiling fluid lies in between.
    /// </summary>
    public bool IsSubstitute(GridPosition position, FluidSide side) => HasValues(position) && IsOnSide(position, side);

    /// <summary>
    /// Whether a point lies within the table and its formula gives a density of the wanted phase. Next to the critical point, or
    /// far outside their place, some formulas do not.
    /// </summary>
    public bool HasDensityOfSide(GridPoint point, FluidSide side) =>
        table.Columns.Contains(point.X)
        && table.Rows.Contains(point.Y)
        && interpolation.Value(Property.MolarDensity, point.Position, point.X, point.Y) is > 0 and var density
        && table.Limits.IsOnSide(density, side)
        && (side != FluidSide.Liquid || density <= HighestDensityOfLiquid(point.Position));

    private bool IsOnSide(GridPosition position, FluidSide side) =>
        Array.TrueForAll(interpolation.NodesOf(position), node => table.IsOnSide(node, side));

    /// <summary>
    /// The density of a liquid that a formula may give. Beside the saturation curve the liquid is warmer than the points of the
    /// formula and has a lower density. Next to the critical point some formulas swing to a much higher one.
    /// </summary>
    private double HighestDensityOfLiquid(GridPosition position)
    {
        const double Tolerance = 1.1;
        return Tolerance * interpolation.NodesOf(position).Max(node => table.ValuesOf(Property.MolarDensity, node).Value);
    }

    // ---- Substitutes. ----

    /// <summary>
    /// Returns the substitute of the original for a position that is a hole. It can be farther away than the nearest one may be, but
    /// for some very cold liquids it is the only one. A gas at a known temperature is warmer than the hole, and always has a nearer one.
    /// </summary>
    private GridPosition? NeighbourOfHole(GridPosition own, FluidSide side)
    {
        bool isWarmerThanHole = table.JumpsAtSaturation && side == FluidSide.Gas;
        if (HasValues(own) || isWarmerThanHole)
        {
            return null;
        }

        return s_neighbours
            .Select(neighbour => own.Moved(neighbour.Columns, neighbour.Rows))
            .Where(position => position.Column > 0 && position.Column < table.Columns.Count - 1
                && position.Row > 0 && position.Row < table.Rows.Count - 1)
            .Where(position => IsSubstitute(position, side))
            .Cast<GridPosition?>()
            .FirstOrDefault();
    }

    private GridPosition? NearestSubstitute(double x, double y, GridPosition own, FluidSide side)
    {
        IEnumerable<GridPoint> bestFirst =
            from columns in ColumnOffsets
            from rows in RowOffsets(side)
            let point = new GridPoint(x, y, own.Moved(columns, rows))
            where IsSubstitute(point.Position, side) && IsWithin(Reach(side), point, side)
            orderby ExpectedErrorOf(point, side)
            select point;
        return bestFirst.Cast<GridPoint?>().FirstOrDefault(point => HasDensityOfSide(point!.Value, side))?.Position;
    }

    /// <summary>
    /// Returns a measure for the error of a formula. For a gas it depends on how far the state is outside the position. For a cold
    /// liquid the pressure hardly matters, but a series gets worse with every step away from its point.
    /// </summary>
    private double ExpectedErrorOf(GridPoint point, FluidSide side)
    {
        double rows = interpolation.RowDistance(point.Position, point.Y);
        return side switch
        {
            FluidSide.Liquid =>
                double.Hypot(interpolation.ColumnOffset(point.Position, point.X), WeightOfPressureInLiquid(point) * rows),
            FluidSide.Gas =>
                double.Hypot(interpolation.ColumnDistance(point.Position, point.X), WeightOfPressureInGas * rows),
            _ => DistanceOf(point, side),
        };
    }

    /// <summary>Close to the critical point the density of a liquid changes rapidly with pressure, like that of a gas.</summary>
    private double WeightOfPressureInLiquid(GridPoint point)
    {
        bool isLiquidBelow = point.Y < table.Rows[point.Position.Row]
            && Array.TrueForAll(interpolation.NodesOf(point.Position), table.IsNearlyIncompressible);
        return isLiquidBelow ? (double)LongestExtrapolation / LongestExtrapolationOfLiquidToLowerPressure : 1;
    }

    private static IEnumerable<int> Offsets(int first, int last) => Enumerable.Range(first, last - first + 1);
}
