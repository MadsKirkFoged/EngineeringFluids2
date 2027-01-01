namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// Estimates where a state lies on a line between two rows or columns of a table, from the places where a property has the wanted
/// value on both of them.
/// </summary>
/// <remarks>
/// It follows a line of constant density or entropy from one column to the next. At constant density the pressure changes almost
/// evenly with temperature, even next to the critical point. The formulas, on the other hand, follow a line of constant temperature or
/// pressure, and close to the critical point the property itself changes so fast that they can be far off.
/// </remarks>
/// <param name="table">A table of temperature.</param>
/// <param name="slopeAtCriticalPoint">
/// How fast the vapour pressure rises with temperature at the critical point, in Pa/K. The pressure at the critical density goes on with
/// the same slope above it.
/// </param>
internal sealed class IsolineEstimate(UniformTable table, double slopeAtCriticalPoint)
{
    /// <summary>
    /// Error of an estimate, relative to the distance between the two places that it follows from. They are far apart where the
    /// steps of the grid are large, and there a line of constant density is no longer straight.
    /// </summary>
    private const double RelativeError = 0.05;

    /// <summary>
    /// Error of an estimate for a known entropy, relative to the distance between the results of two simple laws. docs/GRID-SEARCH.md has
    /// the measurements.
    /// </summary>
    private const double ErrorOfPowerLaw = 1.5;

    /// <summary>
    /// Returns the estimated place and its error in steps of the axis, or null if one of the two does not have the value.
    /// </summary>
    /// <param name="axis">The axis along the line.</param>
    /// <param name="value">The wanted value of the property.</param>
    /// <param name="fraction">Where the line lies between the first and the second row or column, from 0 to 1.</param>
    /// <param name="first">The property at each point of the first row or column. NaN stands for a hole.</param>
    /// <param name="second">The same for the second one.</param>
    public static ExpectedPlace? PlaceOf(
        GridAxis axis, double value, double fraction, Func<int, double> first, Func<int, double> second) =>
        Crossing(axis, value, first) is { } onFirst && Crossing(axis, value, second) is { } onSecond
            ? new ExpectedPlace(
                axis.PlaceOf((1 - fraction) * onFirst + fraction * onSecond),
                RelativeError * Math.Abs(axis.PlaceOf(onSecond) - axis.PlaceOf(onFirst)))
            : null;

    /// <summary>
    /// Returns the estimated place of a state between two columns of a table of temperature, or null if the property does not have the
    /// value on one of them.
    /// </summary>
    /// <param name="property">Density or entropy.</param>
    /// <param name="value">Its wanted value.</param>
    /// <param name="left">The colder one of the two columns.</param>
    /// <param name="fraction">Where the state lies between the two columns, from 0 to 1.</param>
    /// <remarks>
    /// Along a line of constant entropy, the pressure of an ideal gas rises with the power cp/R of the temperature. That is a straight
    /// line in the logarithms, and the rows of the table are logarithms of the pressure. For some large molecules cp/R is above 100, and
    /// there a straight line in the pressure itself can lead two rows too high. Close to the critical point neither of the two is exact,
    /// and their distance tells how uncertain the place is. Below the critical temperature the line meets the saturation curve, and no
    /// simple law holds.
    /// </remarks>
    public ExpectedPlace? BetweenColumns(Property property, double value, int left, double fraction)
    {
        if (PressureAt(property, value, left) is not { } onLeft || PressureAt(property, value, left + 1) is not { } onRight)
        {
            return null;
        }

        double first = table.Rows.PlaceOf(onLeft);
        double rise = table.Rows.PlaceOf(onRight) - first;
        double ifEven = table.Rows.PlaceOf((1 - fraction) * onLeft + fraction * onRight);
        double colder = table.Columns[left];
        if (property == Property.MolarDensity || colder < table.Limits.CriticalTemperature)
        {
            return new ExpectedPlace(ifEven, RelativeError * Math.Abs(rise));
        }

        double ratio = table.Columns[left + 1] / colder;
        double ifPower = first + rise * Math.Log(1 + fraction * (ratio - 1)) / Math.Log(ratio);
        return new ExpectedPlace(ifPower, ErrorOfPowerLaw * Math.Abs(ifPower - ifEven));
    }

    /// <summary>Returns the pressure in Pa at which a property has a value on a column, or null if there is none.</summary>
    /// <remarks>
    /// Close to the critical point, the density grows by a factor of five from one row to the next, and nearly all of that happens within
    /// a narrow range of pressures. The pressure as a function of density is flat there, but has no such step. So it is interpolated the
    /// other way round, with its slopes. An entropy is converted to a density first.
    /// </remarks>
    private double? PressureAt(Property property, double value, int column)
    {
        double previous = double.NaN;
        for (int row = 0; row < table.Rows.Count; row++)
        {
            double next = table.ValuesOf(property, new GridPosition(column, row)).Value;
            if ((previous - value) * (next - value) <= 0 && previous != next)
            {
                var lower = new GridPosition(column, row - 1);
                var upper = new GridPosition(column, row);
                return PressureBetween(lower, upper, property == Property.MolarDensity ? value : DensityBetween(lower, upper, value));
            }

            previous = next;
        }

        return null;
    }

    private double PressureBetween(GridPosition lower, GridPosition upper, double density)
    {
        Knot first = KnotAt(lower);
        Knot last = KnotAt(upper);
        Knot middle = CriticalKnot(lower.Column);
        return !middle.IsBetween(first, last) ? Interpolate(first, last, density)
            : density < middle.X ? Interpolate(first, middle, density)
            : Interpolate(middle, last, density);

        Knot KnotAt(GridPosition node)
        {
            NodeValues f = table.ValuesOf(Property.MolarDensity, node);
            return new Knot(f.Value, table.Rows[node.Row], 1 / f.Y);
        }
    }

    /// <summary>
    /// The density in mol/m³ at which the entropy has a value. Along a line of constant temperature, the entropy of an ideal gas falls
    /// evenly with the logarithm of the density, and that of a real fluid nearly so.
    /// </summary>
    private double DensityBetween(GridPosition lower, GridPosition upper, double entropy)
    {
        return Math.Exp(Interpolate(KnotAt(lower), KnotAt(upper), entropy));

        Knot KnotAt(GridPosition node)
        {
            NodeValues s = table.ValuesOf(Property.MolarEntropy, node);
            NodeValues f = table.ValuesOf(Property.MolarDensity, node);
            return new Knot(s.Value, Math.Log(f.Value), f.Y / f.Value / s.Y);
        }
    }

    /// <summary>The critical density at the temperature of a column. The pressure hardly rises with density there.</summary>
    private Knot CriticalKnot(int column) => new(
        table.Limits.CriticalDensity,
        table.Limits.CriticalPressure + slopeAtCriticalPoint * (table.Columns[column] - table.Limits.CriticalTemperature),
        Slope: 0);

    /// <summary>
    /// The value of a rising function between two known points. The slopes are limited, so that it cannot leave the range between them.
    /// </summary>
    private static double Interpolate(Knot from, Knot to, double x)
    {
        const double SteepestSteadyCubic = 3;
        double width = to.X - from.X;
        double rise = to.Y - from.Y;
        return new HermiteCubic(from.Y, to.Y, Limited(from.Slope), Limited(to.Slope)).At((x - from.X) / width);

        double Limited(double slope) => Math.Clamp(slope * width, 0, SteepestSteadyCubic * rise);
    }

    /// <summary>A known point of a function: x, y and dy/dx.</summary>
    private readonly record struct Knot(double X, double Y, double Slope)
    {
        public bool IsBetween(Knot lower, Knot upper) => X > lower.X && X < upper.X && Y > lower.Y && Y < upper.Y;
    }

    /// <summary>Returns where a property first has a value, on a straight line between two points.</summary>
    private static double? Crossing(GridAxis axis, double value, Func<int, double> property)
    {
        double previous = double.NaN;
        for (int i = 0; i < axis.Count; i++)
        {
            double difference = property(i) - value;
            if (previous * difference <= 0 && previous != difference)
            {
                return axis[i - 1] + previous / (previous - difference) * (axis[i] - axis[i - 1]);
            }

            previous = difference;
        }

        return null;
    }
}
