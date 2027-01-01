using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Tables.Grids;

/// <summary>A table together with the method that calculates values between its points.</summary>
internal sealed class InterpolatedTable
{
    /// <summary>
    /// Down to which temperature, relative to the coldest known one, the viscosity of a liquid follows a straight line at all.
    /// Hydrogen close to its melting curve is colder: a table of enthalpy has only two or three columns for all of its liquid.
    /// </summary>
    private const double LargestExtrapolationOfTransport = 0.25;

    /// <summary>
    /// Where the slope of the vapour pressure is taken, relative to the critical temperature. It is hardly smaller than at the critical
    /// point itself, where the points of the saturation table end.
    /// </summary>
    private const double NearlyCritical = 0.998;

    private readonly UniformTable _table;
    private readonly IGridInterpolation _interpolation;

    /// <summary>Chooses cells, which bilinear interpolation needs also when the method itself has no cells.</summary>
    private readonly PositionChoice _cells;

    public InterpolatedTable(UniformTable table, TableInterpolation method, SaturationTable saturation)
    {
        var bicubic = new BicubicInterpolation(table);
        _table = table;
        IGridInterpolation formulas = method switch
        {
            TableInterpolation.Bicubic => bicubic,
            TableInterpolation.TaylorSeries => new TaylorInterpolation(table),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "There is no such interpolation."),
        };
        _interpolation = new CurveFittedInterpolation(table, formulas, saturation);
        Positions = new PositionChoice(table, _interpolation);
        double almostCritical = NearlyCritical * table.Limits.CriticalTemperature;
        double slope = saturation.Vapour.Slope(Property.Pressure, Property.Temperature, almostCritical);
        Search = new GridSearch(table, formulas, _interpolation, Positions, new IsolineEstimate(table, slope));
        _cells = new PositionChoice(table, bicubic);
    }

    /// <summary>Finds the place of a state whose two known properties are the variables of the table.</summary>
    public PositionChoice Positions { get; }

    /// <summary>Finds the place of a state from one variable of the table and another property.</summary>
    public GridSearch Search { get; }

    /// <summary>Enthalpy or temperature.</summary>
    public Property Variable => _table.Variable;

    public GridAxis Columns => _table.Columns;

    /// <summary>The pressures.</summary>
    public GridAxis Rows => _table.Rows;

    /// <summary>Returns a thermodynamic property of a uniform fluid.</summary>
    public double Value(Property property, GridPoint point)
    {
        if (property == Property.Pressure)
        {
            return point.Y;
        }

        return property == Variable ? point.X : _interpolation.Value(property, point.Position, point.X, point.Y);
    }

    /// <summary>Returns its derivatives with respect to the two variables of the table.</summary>
    public Gradient Slopes(Property property, GridPoint point)
    {
        if (property == Property.Pressure)
        {
            return new Gradient(0, 1);
        }

        return property == Variable
            ? new Gradient(1, 0)
            : _interpolation.Slopes(property, point.Position, point.X, point.Y);
    }

    /// <summary>
    /// Returns viscosity or thermal conductivity, or NaN if they are not known. They are interpolated linearly in both directions
    /// within a cell, because their derivatives are not known.
    /// </summary>
    /// <remarks>
    /// If the saturation curve passes through the cell of a liquid, some of its corners are gas. The viscosity of a cold liquid
    /// changes rapidly with temperature, but hardly with pressure. So the next pressure at which the corner is liquid is much
    /// better than the straight lines of a cell at another temperature.
    /// </remarks>
    /// <param name="property">The property.</param>
    /// <param name="point">The state.</param>
    /// <param name="side">The side of the saturation curve on which it lies.</param>
    public double Transport(Property property, GridPoint point, FluidSide side)
    {
        if (_cells.At(point.X, point.Y, side) is not { Position: var cell })
        {
            return double.NaN;
        }

        GridPosition own = _cells.OwnPosition(point.X, point.Y);
        if (side == FluidSide.Liquid && cell.Column != own.Column
            && Array.TrueForAll([own, own.Moved(1, 0), own.Moved(0, 1), own.Moved(1, 1)], HasColdLiquid))
        {
            cell = own;
        }

        double right = (point.X - Columns[cell.Column]) / (Columns[cell.Column + 1] - Columns[cell.Column]);
        double upper = (point.Y - Rows[cell.Row]) / (Rows[cell.Row + 1] - Rows[cell.Row]);
        if (side == FluidSide.Liquid && right < 0 && -right * RelativeStepOfTemperature(cell) > LargestExtrapolationOfTransport)
        {
            return double.NaN;
        }

        double value = (1 - upper) * Between(cell) + upper * Between(cell.Moved(0, 1));
        return value > 0 ? value : double.NaN; // Far outside the cell of a viscous liquid, the straight line crosses zero.

        double Between(GridPosition left) =>
            (1 - right) * At(left) + right * At(left.Moved(1, 0));

        double At(GridPosition corner) =>
            _table.TransportOf(property, side == FluidSide.Liquid ? _cells.ColdLiquidAt(corner) ?? corner : corner);

        bool HasColdLiquid(GridPosition corner) => _cells.ColdLiquidAt(corner) is not null;
    }

    /// <summary>How much the temperature differs between the two columns of a cell, relative to the colder one.</summary>
    private double RelativeStepOfTemperature(GridPosition cell)
    {
        return TemperatureOf(cell.Moved(1, 0)) / TemperatureOf(cell) - 1;

        double TemperatureOf(GridPosition node) => Variable == Property.Temperature
            ? Columns[node.Column]
            : _table.ValuesOf(Property.Temperature, node).Value;
    }
}
