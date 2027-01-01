using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Grids;

/// <summary>
/// Makes the formulas of another method agree with the saturation curve where they are used beside it, outside the place that
/// they are made for.
/// </summary>
/// <remarks>
/// <para>
/// Between the last usable point of the grid and the saturation curve, a formula is extrapolated. Close to the critical point it
/// soon becomes wrong. But the values on the curve are known, so this gap can be interpolated instead: at the curve the whole
/// error of the formula is subtracted, at the edge of its own place nothing. In between, the subtracted part grows as the error of
/// such a formula does: see <see cref="IGridInterpolation.ShareOfError"/>.
/// </para>
/// <para>
/// The slopes of a cold liquid are an exception. See <see cref="ShareInSlopes"/>.
/// </para>
/// <para>
/// The original only extrapolates. docs/GRID-SEARCH.md compares both.
/// </para>
/// </remarks>
/// <param name="table">The table.</param>
/// <param name="formulas">The method whose formulas are corrected.</param>
/// <param name="saturation">The saturation curve.</param>
internal sealed class CurveFittedInterpolation(
    UniformTable table, IGridInterpolation formulas, SaturationTable saturation) : IGridInterpolation
{
    /// <summary>Relative to the critical temperature. A hotter gas is not corrected.</summary>
    private const double EndOfFading = 1.02;

    /// <summary>
    /// In Pa. At lower pressures the curve has no values, or it is wrong by more than 1 % for some fluids: see docs/DIFFERENCES.md.
    /// </summary>
    private readonly double _lowestPressure = Math.Max(1e-5, saturation.Vapour[Property.Pressure][0]);

    /// <inheritdoc/>
    public GridPosition PositionOf(double x, double y) => formulas.PositionOf(x, y);

    /// <inheritdoc/>
    public bool Contains(GridPosition position) => formulas.Contains(position);

    /// <inheritdoc/>
    public GridPosition[] NodesOf(GridPosition position) => formulas.NodesOf(position);

    /// <inheritdoc/>
    public double ColumnDistance(GridPosition position, double x) => formulas.ColumnDistance(position, x);

    /// <inheritdoc/>
    public double ColumnOffset(GridPosition position, double x) => formulas.ColumnOffset(position, x);

    /// <inheritdoc/>
    public double RowDistance(GridPosition position, double y) => formulas.RowDistance(position, y);

    /// <inheritdoc/>
    public double ShareOfError(GridPosition position, double x, double y, double distanceToCurve) =>
        formulas.ShareOfError(position, x, y, distanceToCurve);

    /// <inheritdoc/>
    public double ShareOfErrorInSlopes(GridPosition position, double x, double y, double distanceToCurve) =>
        formulas.ShareOfErrorInSlopes(position, x, y, distanceToCurve);

    /// <inheritdoc/>
    public double Value(Property property, GridPosition position, double x, double y)
    {
        double value = formulas.Value(property, position, x, y);
        return IsInside(position, x, y) || PhaseBeside(position) is not { } phase
            ? value
            : value + Correction(property, position, phase, x, y, formulas.ShareOfError);
    }

    /// <inheritdoc/>
    public Gradient Slopes(Property property, GridPosition position, double x, double y)
    {
        Gradient slopes = formulas.Slopes(property, position, x, y);
        if (IsInside(position, x, y)
            || PhaseBeside(position) is not { } phase
            || ShareInSlopes(phase, y) is not (> 0 and var share))
        {
            return slopes;
        }

        // The correction is smooth and small, so differences are exact enough. But it begins and ends with the saturation curve.
        bool hasTemperatures = table.Variable == Property.Temperature;
        (double left, double right) = Around(
            x,
            1e-4 * (table.Columns[1] - table.Columns[0]),
            hasTemperatures ? saturation.Vapour.Temperatures[0] : double.NegativeInfinity,
            hasTemperatures ? table.Limits.CriticalTemperature : double.PositiveInfinity);
        (double lower, double upper) = Around(y, 1e-5 * y, _lowestPressure, table.Limits.CriticalPressure);
        return new Gradient(
            slopes.X + share * (CorrectionAt(right, y) - CorrectionAt(left, y)) / (right - left),
            slopes.Y + share * (CorrectionAt(x, upper) - CorrectionAt(x, lower)) / (upper - lower));

        double CorrectionAt(double x, double y) =>
            Correction(property, position, phase, x, y, formulas.ShareOfErrorInSlopes);
    }

    /// <inheritdoc/>
    public double[] SolveForX(Property property, double value, GridPosition position, double y)
    {
        double[] uncorrected = formulas.SolveForX(property, value, position, y);
        if (PhaseBeside(position) is not { } phase || SaturatedX(phase, y) is not { } saturatedX)
        {
            return uncorrected;
        }

        return
        [
            .. uncorrected.Where(x => IsInside(position, x, y)),
            .. RootsOutside(
                x => Value(property, position, x, y) - value,
                x => IsInside(position, x, y),
                uncorrected,
                table.Columns,
                position.Column,
                PositionChoice.LongestExtrapolation,
                saturatedX),
        ];
    }

    /// <inheritdoc/>
    public double[] SolveForY(Property property, double value, GridPosition position, double x)
    {
        double[] uncorrected = formulas.SolveForY(property, value, position, x);
        if (PhaseBeside(position) is not { } phase || HighestCorrectedPressure(phase, x) is not { } highest)
        {
            return uncorrected;
        }

        return
        [
            .. uncorrected.Where(y => IsInside(position, x, y)),
            .. RootsOutside(
                y => Value(property, position, x, y) - value,
                y => IsInside(position, x, y),
                uncorrected,
                table.Rows,
                position.Row,
                phase == saturation.Liquid
                    ? PositionChoice.LongestExtrapolationOfLiquidToLowerPressure
                    : PositionChoice.LongestExtrapolation,
                highest),
        ];
    }

    // ---- The correction. ----

    /// <summary>
    /// Returns what has to be added to a formula. It is zero in the place that the formula is made for.
    /// </summary>
    /// <remarks>
    /// The distance of a state from the curve is not measured along the way from the formula, so a state beside that way has a smaller
    /// share. It has less in common with the curve.
    /// </remarks>
    private double Correction(
        Property property,
        GridPosition position,
        SaturatedPhaseTable phase,
        double x,
        double y,
        Func<GridPosition, double, double, double, double> shareOfError)
    {
        // So far away, the formula is meaningless at the curve, and its error there says nothing about the state.
        const double MostColumns = 4;

        if (y < _lowestPressure
            || SaturatedPlaceBeside(phase, x, y) is not var (curveX, curveY)
            || formulas.ColumnDistance(position, curveX) > MostColumns)
        {
            return 0;
        }

        double errorAtCurve = formulas.Value(property, position, curveX, curveY) - phase.At(curveY, property);
        if (!double.IsFinite(errorAtCurve))
        {
            return 0;
        }

        double distanceToCurve = double.Hypot(
            table.Columns.PlaceOf(x) - table.Columns.PlaceOf(curveX), table.Rows.PlaceOf(y) - table.Rows.PlaceOf(curveY));
        bool isSuperheatedLiquid = phase == saturation.Liquid && (x > curveX || y < curveY);
        bool isSupercooledGas = phase == saturation.Vapour && (x < curveX || y > curveY);
        double share = isSuperheatedLiquid || isSupercooledGas
            ? ShareBeyondCurve(phase, Distance(position, x, y), distanceToCurve)
            : shareOfError(position, x, y, distanceToCurve);
        return -FadingAboveCriticalTemperature(x) * share * errorAtCurve;
    }

    /// <summary>
    /// Returns the share of the error for a superheated liquid or a supercooled gas. The laws for the other states would soon exaggerate.
    /// So for a gas the share goes on along the tangent, and for a liquid it stays as it is on the curve, which was measured to be better.
    /// </summary>
    private double ShareBeyondCurve(SaturatedPhaseTable phase, double distance, double distanceToCurve)
    {
        // Of the formula to the curve, in steps of the grid. On a shorter one the tangent would be too steep.
        const double ShortestWay = 0.5;

        // If the curve lies within the place of the formula, the correction begins only at the edge of that place.
        double beginning = Math.Min(1, distance / distanceToCurve);
        return phase == saturation.Liquid
            ? beginning
            : beginning * (1 + 2 * distanceToCurve / Math.Max(ShortestWay, distance - distanceToCurve));
    }

    /// <summary>
    /// Returns the factor by which the correction fades in a gas above the critical temperature. The curve at the same pressure is
    /// colder and tells less and less about it.
    /// </summary>
    private double FadingAboveCriticalTemperature(double x) => table.Variable == Property.Temperature
        ? Math.Clamp((EndOfFading - x / table.Limits.CriticalTemperature) / (EndOfFading - 1), 0, 1)
        : 1;

    /// <summary>Returns which part of the correction belongs to the slopes, from 0 to 1.</summary>
    /// <remarks>
    /// A cold liquid hardly changes with pressure. At the curve its formula is wrong by less than the rounding of the saturation table,
    /// which does not matter for a value, but is many times what one step of pressure changes. Its compressibility and speed of
    /// sound would then be wrong by orders of magnitude. Close to the critical point the error of the formula is real, and the
    /// corrected slope is the better one. docs/GRID-SEARCH.md has the measurements.
    /// </remarks>
    private double ShareInSlopes(SaturatedPhaseTable phase, double pressure)
    {
        // As fractions of the critical temperature.
        const double PlainSlopesBelow = 0.93;
        const double CorrectedSlopesAbove = 0.96;

        if (phase == saturation.Vapour || pressure >= table.Limits.CriticalPressure)
        {
            return 1;
        }

        if (!saturation.Contains(Property.Pressure, pressure))
        {
            return 0;
        }

        double boiling = phase.At(pressure, Property.Temperature) / table.Limits.CriticalTemperature;
        return Math.Clamp((boiling - PlainSlopesBelow) / (CorrectedSlopesAbove - PlainSlopesBelow), 0, 1);
    }

    /// <summary>Returns the place on the saturation curve with which a state is compared, or null if there is none.</summary>
    /// <remarks>
    /// In a table of enthalpy it is at the same pressure. In a table of temperature it is at the same temperature for a liquid, which
    /// gives the better pressures, and at the same pressure for a gas, which gives the better heat capacities.
    /// </remarks>
    private (double X, double Y)? SaturatedPlaceBeside(SaturatedPhaseTable phase, double x, double y)
    {
        bool isAtSameTemperature = table.Variable == Property.Temperature && phase == saturation.Liquid;
        return isAtSameTemperature
            ? SaturatedY(phase, x) is { } saturatedY ? (x, saturatedY) : null
            : SaturatedX(phase, y) is { } saturatedX ? (saturatedX, y) : null;
    }

    /// <summary>Returns the enthalpy or temperature of a saturated phase at a pressure, or null if nothing boils there.</summary>
    private double? SaturatedX(SaturatedPhaseTable phase, double pressure) =>
        pressure < table.Limits.CriticalPressure && saturation.Contains(Property.Pressure, pressure)
            ? phase.At(pressure, table.Variable)
            : null;

    /// <summary>
    /// Returns the pressure of a saturated phase at a temperature. It is null if nothing boils there, or if the table has no
    /// temperatures.
    /// </summary>
    private double? SaturatedY(SaturatedPhaseTable phase, double x) =>
        table.Variable == Property.Temperature
        && x < table.Limits.CriticalTemperature
        && saturation.Contains(Property.Temperature, x)
            ? phase.PressureAt(x)
            : null;

    /// <summary>
    /// Returns the highest pressure at which a formula is corrected at a temperature, or null if it is corrected at none. For a gas a
    /// little above the critical temperature, where nothing boils, it is the critical pressure.
    /// </summary>
    private double? HighestCorrectedPressure(SaturatedPhaseTable phase, double x)
    {
        double critical = table.Limits.CriticalTemperature;
        bool isFading = table.Variable == Property.Temperature && x >= critical && x < EndOfFading * critical;
        return isFading && phase == saturation.Vapour ? table.Limits.CriticalPressure : SaturatedY(phase, x);
    }

    /// <summary>
    /// Returns the phase at the curve on whose side all points of a formula lie. It is null if there are points on both sides, or
    /// if all of them belong to both because they are above the critical point.
    /// </summary>
    private SaturatedPhaseTable? PhaseBeside(GridPosition position)
    {
        GridPosition[] nodes = formulas.NodesOf(position);
        bool isLiquid = Array.TrueForAll(nodes, node => table.IsOnSide(node, FluidSide.Liquid));
        bool isGas = Array.TrueForAll(nodes, node => table.IsOnSide(node, FluidSide.Gas));
        return isLiquid == isGas ? null : isLiquid ? saturation.Liquid : saturation.Vapour;
    }

    private bool IsInside(GridPosition position, double x, double y) => Distance(position, x, y) == 0;

    /// <summary>How far a state is outside the place that a formula is made for, in steps of the grid.</summary>
    private double Distance(GridPosition position, double x, double y) =>
        double.Hypot(formulas.ColumnDistance(position, x), formulas.RowDistance(position, y));

    /// <summary>
    /// Returns two values a small step below and above another one. They do not cross the ends of the saturation curve.
    /// </summary>
    private static (double Lower, double Upper) Around(double value, double step, double firstOfCurve, double lastOfCurve)
    {
        double lower = value - step;
        double upper = value + step;
        foreach (double end in new[] { firstOfCurve, lastOfCurve })
        {
            if (value >= end)
            {
                lower = Math.Max(lower, end);
            }
            else
            {
                upper = Math.Min(upper, Math.BitDecrement(end));
            }
        }

        return (lower, upper);
    }

    // ---- The solutions of a corrected formula. ----

    /// <summary>
    /// Returns every root of a function that is not too far from a position: up to the saturation curve and one step beyond it, and as
    /// far as a formula may be used.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="isInside">Whether the root there is known already.</param>
    /// <param name="uncorrected">
    /// The roots without the correction. The function has about the same ones, so two of them do not hide each other if it is also
    /// evaluated in the middle between them. Cold water at its highest density is an example.
    /// </param>
    /// <param name="axis">The axis along which it is searched.</param>
    /// <param name="index">The place of the position on it.</param>
    /// <param name="stepsDown">How far the formula may be used towards lower values.</param>
    /// <param name="saturated">The value on the axis at the saturation curve.</param>
    private static IEnumerable<double> RootsOutside(
        Func<double, double> function,
        Func<double, bool> isInside,
        double[] uncorrected,
        GridAxis axis,
        int index,
        int stepsDown,
        double saturated)
    {
        const double Accuracy = 1e-12;

        // Where the saturation curve ends, the correction does, too. The value jumps there, and a jump is no root.
        const double LargestResidual = 1e-6;

        double curve = axis.PlaceOf(saturated);
        double[] landmarks =
        [
            index - stepsDown, index - 1, index, index + 1, index + 2, index + 1 + PositionChoice.LongestExtrapolation,
            curve, curve < index ? curve - 1 : curve + 1,
        ];
        double[] sorted = [.. uncorrected.Order()];
        IEnumerable<double> middles = sorted
            .Zip(sorted.Skip(1), (lower, upper) => axis.PlaceOf((lower + upper) / 2))
            .Where(middle => middle > landmarks.Min() && middle < landmarks.Max());
        double[] places = [.. landmarks.Concat(middles).Order()];

        CurvePoint previous = PointAt(places[0]);
        foreach (double place in places.Skip(1))
        {
            CurvePoint next = PointAt(place);
            if (previous.Y * next.Y <= 0
                && BracketedRoot.Brent(function, previous, next, Accuracy * Math.Abs(next.X)) is { Found: true, Root: var root }
                && !isInside(root)
                && Math.Abs(function(root)) <= LargestResidual * Math.Abs(next.Y - previous.Y))
            {
                yield return root;
            }

            previous = next;
        }

        CurvePoint PointAt(double place)
        {
            double value = axis.ValueAt(place);
            return new CurvePoint(value, function(value));
        }
    }
}
