using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// Calculates values between the points of a <see cref="UniformTable"/>. This is the only part in which the methods of
/// <see cref="TableInterpolation"/> differ.
/// </summary>
/// <remarks>
/// A method has one formula per position. For bicubic interpolation a position is a cell, for Taylor series it is a point. The
/// formula can also be used a little outside the place that it was made for. This is necessary beside a hole and beside the
/// saturation curve.
/// </remarks>
internal interface IGridInterpolation
{
    /// <summary>Returns the position whose formula is made for a place in the table.</summary>
    GridPosition PositionOf(double x, double y);

    /// <summary>Whether a position exists.</summary>
    bool Contains(GridPosition position);

    /// <summary>The points of the grid whose values the formula uses.</summary>
    GridPosition[] NodesOf(GridPosition position);

    /// <summary>How far x is outside the place that a position is made for, in steps of the grid.</summary>
    double ColumnDistance(GridPosition position, double x);

    /// <summary>
    /// How far x is from where the formula is most exact, in steps of the grid. For a series this is its point. A cell is equally
    /// good everywhere, so it is the same as <see cref="ColumnDistance"/>.
    /// </summary>
    double ColumnOffset(GridPosition position, double x);

    /// <summary>How far y is outside the place that a position is made for, in steps of the grid.</summary>
    double RowDistance(GridPosition position, double y);

    /// <summary>
    /// Which part of the error that a formula has on the saturation curve it has already at a state. It is 0 where the formula is
    /// exact, and 1 on the curve. Every method has its own law, because its formulas become wrong in a different way.
    /// </summary>
    /// <param name="position">The position of the formula.</param>
    /// <param name="x">Enthalpy or temperature of the state.</param>
    /// <param name="y">Its pressure.</param>
    /// <param name="distanceToCurve">How far the state is from the curve, in steps of the grid.</param>
    double ShareOfError(GridPosition position, double x, double y, double distanceToCurve);

    /// <summary>The same for the slopes of the formula.</summary>
    double ShareOfErrorInSlopes(GridPosition position, double x, double y, double distanceToCurve);

    /// <summary>Returns a property that is stored in the table.</summary>
    double Value(Property property, GridPosition position, double x, double y);

    /// <summary>Returns its derivatives with respect to x and y.</summary>
    Gradient Slopes(Property property, GridPosition position, double x, double y);

    /// <summary>Returns every x at which the formula gives a property the wanted value.</summary>
    double[] SolveForX(Property property, double value, GridPosition position, double y);

    /// <summary>Returns every y at which the formula gives a property the wanted value.</summary>
    double[] SolveForY(Property property, double value, GridPosition position, double x);
}
