namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// Finds a state along a row or column of a table, if only one of its known properties is a variable of the table.
/// </summary>
/// <remarks>
/// A state has the same position whatever it was calculated from, except beside a hole or the saturation curve. The original does
/// not ensure this: see 09-T1 and 09-T2 in docs/DIFFERENCES.md. docs/GRID-SEARCH.md gives an overview.
/// </remarks>
/// <param name="table">The table.</param>
/// <param name="formulas">The formulas between its points, which are good in their own positions.</param>
/// <param name="interpolation">The same formulas, corrected so that they can also be used beside the saturation curve.</param>
/// <param name="positions">Tells which of them can be used.</param>
/// <param name="estimate">Tells where a state with a known temperature should be.</param>
internal sealed class GridSearch(
    UniformTable table,
    IGridInterpolation formulas,
    IGridInterpolation interpolation,
    PositionChoice positions,
    IsolineEstimate estimate)
{
    /// <summary>Between two Taylor series there are gaps, so a state may be this far outside the place of either, in steps.</summary>
    private const double WidthOfGap = 0.25;

    private const double WidthOfGapNearCriticalPoint = 0.5;

    /// <summary>The first estimate is hardly ever wrong by this number of positions.</summary>
    private const int ReachOfEstimate = 2;

    /// <summary>
    /// How much a step away from the expected place counts, compared with a step outside the position of a formula. The expected place
    /// is only an estimate.
    /// </summary>
    private const double WeightOfRoughEstimate = 0.5;

    /// <summary>
    /// The same where a line of constant density or entropy follows a simple law. The formulas next to the critical point are worse
    /// than the estimate there.
    /// </summary>
    private const double WeightOfGoodEstimate = 1.5;

    /// <summary>Finds the state from its pressure and another property, or returns null if the table has none.</summary>
    /// <param name="property">The other property.</param>
    /// <param name="value">Its value.</param>
    /// <param name="y">Pressure in Pa.</param>
    /// <param name="side">The side of the saturation curve.</param>
    /// <param name="saturatedX">Enthalpy or temperature on the saturation curve, or null if the fluid does not boil.</param>
    /// <param name="mayBeBeyondCurve">Whether a superheated liquid or a supercooled gas is searched, too.</param>
    public GridPoint? InRow(
        Property property, double value, double y, FluidSide side, double? saturatedX, bool mayBeBeyondCurve)
    {
        double errorOfX = table.Columns[1] - table.Columns[0];
        int lower = table.Rows.IntervalOf(y);
        double height = table.Rows[lower + 1] - table.Rows[lower];
        double fraction = (y - table.Rows[lower]) / height;
        int row = interpolation.PositionOf(table.Columns.Minimum, y).Row;
        return Search(new Line
        {
            Side = side,
            Saturated = saturatedX is { } curve ? (curve, y) : null,
            Count = table.Columns.Count,
            Start = StartIndex(table.Columns.Count, value, column => Between(
                AlongColumn(new GridPosition(column, lower)),
                AlongColumn(new GridPosition(column, lower + 1)),
                fraction)),
            Expected = side == FluidSide.Any
                ? IsolineEstimate.PlaceOf(
                    table.Columns, value, fraction, column => ValueAt(property, column, lower), column => ValueAt(property, column, lower + 1))
                : null,
            IsEstimateGood = false,
            PlaceOf = point => table.Columns.PlaceOf(point.X),
            OffsetsAlong = PositionChoice.ColumnOffsets,
            OffsetsAcross = PositionChoice.RowOffsets(side),
            PositionAt = (along, across) => new GridPosition(along, row + across),
            SolutionsOf = (method, position) => method.SolveForX(property, value, position, y)
                .Where(IsPossible)
                .Select(x => new GridPoint(x, y, position)),
        });

        // The interpolated value has an error, so a state on the curve may seem to lie a little beyond it.
        bool IsPossible(double x) => mayBeBeyondCurve || (side == FluidSide.Liquid
            ? !(x > saturatedX + errorOfX)
            : !(x < saturatedX - errorOfX));

        ValueAndSlopes AlongColumn(GridPosition node)
        {
            NodeValues f = ValuesOnSide(property, node, side);
            return new ValueAndSlopes(f.Value, f.Y * height, f.YY * height * height);
        }
    }

    /// <summary>Finds the state from its temperature and another property, or returns null if the table has none.</summary>
    /// <param name="property">The other property.</param>
    /// <param name="value">Its value.</param>
    /// <param name="x">Temperature in K.</param>
    /// <param name="side">The side of the saturation curve.</param>
    /// <param name="saturatedY">Pressure on the saturation curve, or null if the search shall not begin there.</param>
    /// <param name="isPossible">Tells which solutions can be the state. Beside the curve several formulas have one.</param>
    public GridPoint? InColumn(
        Property property, double value, double x, FluidSide side, double? saturatedY, Func<GridPoint, bool> isPossible)
    {
        int left = table.Columns.IntervalOf(x);
        double width = table.Columns[left + 1] - table.Columns[left];
        double fraction = (x - table.Columns[left]) / width;
        int column = interpolation.PositionOf(x, table.Rows.Minimum).Column;
        return Search(new Line
        {
            Side = side,
            Saturated = saturatedY is { } curve ? (x, curve) : null,
            Count = table.Rows.Count,
            Start = StartIndex(table.Rows.Count, value, row => Between(
                AlongRow(new GridPosition(left, row)),
                AlongRow(new GridPosition(left + 1, row)),
                fraction)),
            Expected = side == FluidSide.Any && IsIsolineSmooth(property, value, table.Columns[left])
                ? estimate.BetweenColumns(property, value, left, fraction)
                : null,
            IsEstimateGood = property == Property.MolarDensity || table.Columns[left] >= table.Limits.CriticalTemperature,
            PlaceOf = point => table.Rows.PlaceOf(point.Y),
            OffsetsAlong = PositionChoice.RowOffsets(side),
            OffsetsAcross = PositionChoice.ColumnOffsets,
            PositionAt = (along, across) => new GridPosition(column + across, along),
            SolutionsOf = (method, position) => method.SolveForY(property, value, position, x)
                .Select(y => new GridPoint(x, y, position))
                .Where(isPossible),
        });

        ValueAndSlopes AlongRow(GridPosition node)
        {
            NodeValues f = ValuesOnSide(property, node, side);
            return new ValueAndSlopes(f.Value, f.X * width, f.XX * width * width);
        }
    }

    /// <summary>
    /// Whether the pressure changes smoothly with temperature from one column to the next while the property stays the same. It does at
    /// constant density, and at constant entropy in a gas. In a liquid, a line of constant entropy has a bend where it meets the
    /// saturation curve, so the colder column must not lie far below the critical temperature. docs/GRID-SEARCH.md has the
    /// measurements.
    /// </summary>
    /// <param name="property">Density or entropy.</param>
    /// <param name="value">Its value.</param>
    /// <param name="colderColumn">Temperature of the colder one of the two columns in K.</param>
    private bool IsIsolineSmooth(Property property, double value, double colderColumn)
    {
        const double NearlyCritical = 0.98;
        return property == Property.MolarDensity
            || value > table.Limits.CriticalEntropy
            || colderColumn >= NearlyCritical * table.Limits.CriticalTemperature;
    }

    /// <summary>Returns a property at a point of the grid, or NaN in a hole.</summary>
    private double ValueAt(Property property, int column, int row) =>
        table.ValuesOf(property, new GridPosition(column, row)).Value;

    // ---- The search along a line. ----

    /// <summary>The row or column of the table in which a state is searched.</summary>
    private sealed class Line
    {
        /// <summary>The side of the saturation curve.</summary>
        public required FluidSide Side { get; init; }

        /// <summary>Where the line meets the saturation curve, or null if that does not help to find the state.</summary>
        public required (double X, double Y)? Saturated { get; init; }

        /// <summary>Number of points along the line.</summary>
        public required int Count { get; init; }

        /// <summary>
        /// Index of the first estimate along the line. Where the property hardly changes along the line, as the density of a cold
        /// liquid does with pressure, the solution can be far from it.
        /// </summary>
        public required int Start { get; init; }

        /// <summary>
        /// Where the state should lie along the line, or null if it is not known. Unlike <see cref="Start"/>
        /// it does not come from the slopes of the table, which are misleading next to the critical point.
        /// </summary>
        public required ExpectedPlace? Expected { get; init; }

        /// <summary>
        /// Whether the expected place is more reliable than the formulas next to the critical point. Above the critical temperature, a
        /// line of constant density or entropy follows a simple law. Below it, only one of constant density goes on almost like that.
        /// </summary>
        public required bool IsEstimateGood { get; init; }

        /// <summary>Returns where a solution lies along the line, in steps of the grid.</summary>
        public required Func<GridPoint, double> PlaceOf { get; init; }

        /// <summary>Where a substitute may be, relative to the estimate and along the line.</summary>
        public required IEnumerable<int> OffsetsAlong { get; init; }

        /// <summary>Where a substitute may be, relative to the line.</summary>
        public required IEnumerable<int> OffsetsAcross { get; init; }

        /// <summary>Returns a position from its index along the line and its distance from the line.</summary>
        public required Func<int, int, GridPosition> PositionAt { get; init; }

        /// <summary>Returns all solutions of the formula that a method has for a position.</summary>
        public required Func<IGridInterpolation, GridPosition, IEnumerable<GridPoint>> SolutionsOf { get; init; }
    }

    /// <summary>Looks for a state along a row or column of the table, first at its own position.</summary>
    private GridPoint? Search(Line line)
    {
        // Most states are found at once. The whole line is searched only if the state is neither there nor beside the curve.
        GridPoint? own = SolutionAtOwnPosition(line, ReachOfEstimate);
        if (own is null && SolutionBesideCurve(line) is { } beside)
        {
            return beside;
        }

        own ??= SolutionAtOwnPosition(line, line.Count);
        if (own is { } solution && (line.Side == FluidSide.Any || IsWarmedByHeat(solution)))
        {
            return line.Expected is { } expected
                && Math.Abs(line.PlaceOf(solution) - expected.Place) > Math.Max(WidthOfGap, expected.Error)
                ? NearestToExpectation([solution, .. SolutionsOfSubstitutes(line)], line, expected.Place)
                : solution;
        }

        // The state is beside a hole or the saturation curve, where another position stands in for its own. Or it is in the gap
        // between two Taylor series: the value jumps there, so that neither of them reaches the state. Or the formula bends back
        // beside the curve, and only one that is made for almost the same place can be better.
        double reach = own is null ? PositionChoice.Reach(line.Side) : WidthOfGap;
        GridPoint[] nearby = [.. SolutionsOfSubstitutes(line)];

        // Next to the critical point, a formula can miss the state although it lies well inside its position. So another solution there
        // proves nothing if a good estimate is known.
        GridPoint[] plausible = [.. nearby.Where(point => !IsContradicted(point, line.Side))];
        GridPoint? nearest = line.Expected is { } place
            ? NearestToExpectation(
                (line.IsEstimateGood ? nearby : plausible).Where(point => positions.IsWithin(reach, point, line.Side)), line, place.Place)
            : positions.Nearest(plausible, line.Side, reach);

        // Close to the critical point the gaps can be wider than usual. There another solution is better than none.
        return nearest is null && line.Side == FluidSide.Any
            ? positions.Nearest(nearby, line.Side, WidthOfGapNearCriticalPoint)
            : nearest;
    }

    /// <summary>
    /// Close to the critical point the formulas are so rough that some have the wanted property in their own position, although the
    /// state is one or two steps away. Returns the solution that is the best compromise: not far outside the position of its formula,
    /// and not far from where the state should be.
    /// </summary>
    /// <returns>The solution, or null if there is none at all.</returns>
    private GridPoint? NearestToExpectation(IEnumerable<GridPoint> solutions, Line line, double expectedPlace)
    {
        double weight = line.IsEstimateGood ? WeightOfGoodEstimate : WeightOfRoughEstimate;
        return solutions
            .Cast<GridPoint?>()
            .MinBy(point => double.Hypot(
                positions.DistanceOf(point!.Value, line.Side), weight * (line.PlaceOf(point.Value) - expectedPlace)));
    }

    /// <summary>
    /// Returns the state if it is so close to the saturation curve that it has the same formula as the curve, or a formula next to it.
    /// There the formulas are corrected with the curve, so a single one is enough. Returns null if the state is elsewhere.
    /// </summary>
    private GridPoint? SolutionBesideCurve(Line line)
    {
        const int MostFormulas = 3;

        (double X, double Y)? place = line.Saturated;
        for (int i = 0; i < MostFormulas && place is var (x, y); i++)
        {
            if (positions.At(x, y, line.Side) is not { Position: var position })
            {
                return null;
            }

            GridPoint? solution = line.SolutionsOf(interpolation, position)
                .Where(point => positions.HasDensityOfSide(point, line.Side) && IsWarmedByHeat(point))
                .Cast<GridPoint?>()
                .FirstOrDefault(point => positions.IsWithin(PositionChoice.Reach(line.Side), point!.Value, line.Side));
            if (solution is { } found && positions.At(found.X, found.Y, line.Side)?.Position == position)
            {
                return found;
            }

            place = solution is { } next ? (next.X, next.Y) : null;
        }

        return null;
    }

    /// <summary>Returns the solution nearest to the estimate that lies in the position to which its formula belongs.</summary>
    private GridPoint? SolutionAtOwnPosition(Line line, int reach) => (
        from along in Outward(line.Start, line.Count, reach)
        let position = line.PositionAt(along, 0)
        where positions.HasValues(position)
        from point in line.SolutionsOf(formulas, position)
        where IsInOwnPosition(point, line.Side) && positions.HasDensityOfSide(point, line.Side)
        select (GridPoint?)point).FirstOrDefault();

    /// <summary>Returns the solutions of all formulas around the estimate, also those outside the place of the formula.</summary>
    private IEnumerable<GridPoint> SolutionsOfSubstitutes(Line line) =>
        from along in line.OffsetsAlong
        from across in line.OffsetsAcross
        let position = line.PositionAt(line.Start + along, across)
        where positions.IsSubstitute(position, line.Side)
        from point in line.SolutionsOf(interpolation, position)
        where positions.HasDensityOfSide(point, line.Side) && (line.Side == FluidSide.Any || IsWarmedByHeat(point))
        select point;

    private bool IsInOwnPosition(GridPoint point, FluidSide side) =>
        positions.OwnPosition(point.X, point.Y) == point.Position && positions.IsUsable(point.Position, side);

    /// <summary>
    /// Whether temperature and enthalpy rise together, as in every fluid. Next to the critical point some formulas bend back,
    /// although they do not at their points, and have the wanted property a second time at a place where the fluid is not. Very hot
    /// fluids are an exception: there some cubic equations are wrong in the same way.
    /// </summary>
    private bool IsWarmedByHeat(GridPoint point)
    {
        Property other = table.Variable == Property.Temperature ? Property.MolarEnthalpy : Property.Temperature;
        return formulas.Slopes(other, point.Position, point.X, point.Y).X > 0
            || Array.Exists(interpolation.NodesOf(point.Position), node => !(table.ValuesOf(other, node).X > 0));
    }

    /// <summary>
    /// Whether a solution lies well inside another position that can be used. If the state were there, that position would have
    /// led to it. Between two Taylor series there are gaps, so a solution may be a little outside its own one. In a table of
    /// enthalpy this happens only next to the critical point, where both positions are equally good.
    /// </summary>
    private bool IsContradicted(GridPoint point, FluidSide side)
    {
        GridPosition own = positions.OwnPosition(point.X, point.Y);
        return table.JumpsAtSaturation
            && own != point.Position
            && positions.IsUsable(own, side)
            && positions.DistanceOf(point, side) > WidthOfGap;
    }

    // ---- The first estimate. ----

    /// <summary>
    /// Returns the index after which a function crosses a value, or that where it is nearest. The function may be NaN.
    /// </summary>
    private static int StartIndex(int count, double value, Func<int, double> function)
    {
        int nearest = 0;
        double smallest = double.PositiveInfinity;
        double previous = double.NaN;
        for (int i = 0; i < count; i++)
        {
            double difference = function(i) - value;
            if (previous * difference < 0)
            {
                return i - 1;
            }

            if (Math.Abs(difference) < smallest)
            {
                (nearest, smallest) = (i, Math.Abs(difference));
            }

            previous = difference;
        }

        return nearest;
    }

    /// <summary>
    /// Returns the indices from 0 to count - 1, beginning with the one in the middle, and ending before a distance from it.
    /// </summary>
    private static IEnumerable<int> Outward(int middle, int count, int reach)
    {
        for (int distance = 0; distance < reach; distance++)
        {
            if (middle + distance < count)
            {
                yield return middle + distance;
            }

            if (distance > 0 && middle - distance >= 0)
            {
                yield return middle - distance;
            }
        }
    }

    /// <summary>
    /// Returns the value at a fraction of the way between two points. If one of them is NaN, the other one is sufficient.
    /// </summary>
    private static double Between(ValueAndSlopes first, ValueAndSlopes second, double fraction)
    {
        return double.IsNaN(first.Value) ? Extrapolated(second, fraction - 1)
            : double.IsNaN(second.Value) ? Extrapolated(first, fraction)
            : new HermiteCubic(first.Value, second.Value, first.Slope, second.Slope).At(fraction);

        static double Extrapolated(ValueAndSlopes from, double distance) =>
            from.Value + distance * (from.Slope + 0.5 * distance * from.SecondSlope);
    }

    /// <summary>Returns a property at a point of the grid. It is NaN if the point is a hole or on the wrong side.</summary>
    private NodeValues ValuesOnSide(Property property, GridPosition node, FluidSide side) =>
        table.IsOnSide(node, side) ? table.ValuesOf(property, node) : NodeValues.Hole;

    /// <summary>A property and its first and second derivative along a line, per step of the grid.</summary>
    private readonly record struct ValueAndSlopes(double Value, double Slope, double SecondSlope);
}
