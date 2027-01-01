using CoolPropSharp.Helmholtz;
using CoolPropSharp.Tables.Grids;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Grids;

/// <summary>The methods are exact for polynomials up to their own degree.</summary>
[TestClass]
public sealed class InterpolationTests
{
    private const Property Density = Property.MolarDensity;

    [TestMethod]
    public void Bicubic_interpolation_is_exact_for_a_polynomial_of_third_degree()
    {
        UniformTable table = TableOf(CubicFunction);
        var interpolation = new BicubicInterpolation(table);

        AssertIsExact(interpolation, CubicFunction, x: 23.7, y: 5.1);
        AssertIsExact(interpolation, CubicFunction, x: 11.0, y: 1.2);
        AssertIsExact(interpolation, CubicFunction, x: 30.0, y: 8.0); // A point of the grid.
    }

    [TestMethod]
    public void A_Taylor_series_is_exact_for_a_polynomial_of_second_degree()
    {
        UniformTable table = TableOf(QuadraticFunction);
        var interpolation = new TaylorInterpolation(table);

        AssertIsExact(interpolation, QuadraticFunction, x: 23.7, y: 5.1);
        AssertIsExact(interpolation, QuadraticFunction, x: 28.0, y: 7.0);
    }

    [TestMethod]
    [DataRow(TableInterpolation.Bicubic)]
    [DataRow(TableInterpolation.TaylorSeries)]
    public void A_formula_can_be_solved_for_both_variables(TableInterpolation method)
    {
        IGridInterpolation interpolation = method == TableInterpolation.Bicubic
            ? new BicubicInterpolation(TableOf(QuadraticFunction))
            : new TaylorInterpolation(TableOf(QuadraticFunction));
        const double X = 23.7;
        const double Y = 5.1;
        GridPosition position = interpolation.PositionOf(X, Y);
        double value = QuadraticFunction(X, Y).Value;

        double x = interpolation.SolveForX(Density, value, position, Y).MinBy(root => Math.Abs(root - X));
        double y = interpolation.SolveForY(Density, value, position, X).MinBy(root => Math.Abs(root - Y));

        Close.AssertAreClose(X, x, 1e-12);
        Close.AssertAreClose(Y, y, 1e-12);
    }

    [TestMethod]
    public void A_Taylor_series_is_not_solved_for_a_pressure_at_which_it_falls_instead_of_rising()
    {
        // The parabola 1 + 0.2 x² + 3 y² + x y has its other solution at a negative y, where it falls.
        var interpolation = new TaylorInterpolation(TableOf(QuadraticFunction));
        GridPosition position = interpolation.PositionOf(23.7, 5.1);

        double[] solutions = interpolation.SolveForY(Density, QuadraticFunction(23.7, 5.1).Value, position, 23.7);

        Assert.AreEqual(1, solutions.Length);
        Close.AssertAreClose(5.1, solutions[0], 1e-12);
    }

    [TestMethod]
    public void A_cell_reaches_to_its_corners_and_a_series_half_way_to_the_next_point()
    {
        UniformTable table = TableOf(QuadraticFunction);
        var cells = new BicubicInterpolation(table);
        var points = new TaylorInterpolation(table);

        Assert.AreEqual(new GridPosition(1, 2), cells.PositionOf(28, 5));
        Assert.AreEqual(new GridPosition(2, 2), points.PositionOf(28, 5));
        Assert.AreEqual(0, cells.ColumnDistance(new GridPosition(1, 2), 30), 1e-12);
        Assert.AreEqual(0.5, points.ColumnDistance(new GridPosition(1, 2), 30), 1e-12);
        Assert.AreEqual(1, cells.RowDistance(new GridPosition(1, 2), 2), 1e-12); // The pressures are 1, 2, 4, 8 and 16.
        Assert.AreEqual(4, cells.NodesOf(new GridPosition(1, 2)).Length);
        Assert.AreEqual(1, points.NodesOf(new GridPosition(1, 2)).Length);
    }

    [TestMethod]
    public void Four_points_determine_a_polynomial_of_third_degree_and_its_slope()
    {
        double[] x = [0, 1, 3, 4, 7, 9];
        double[] y = Array.ConvertAll(x, at => 2 + at * (1 - at * (3 - 0.5 * at)));

        int first = FourPointInterpolation.FirstPointFor(x, 5);

        Assert.AreEqual(1, first); // Three points below, one above.
        Close.AssertAreClose(2 + 5 * (1 - 5 * 0.5), FourPointInterpolation.Value(x, y, first, 5), 1e-13);
        Close.AssertAreClose(1 - 6 * 5 + 1.5 * 25, FourPointInterpolation.Slope(x, y, first, 5), 1e-13);
        Assert.AreEqual(0, FourPointInterpolation.FirstPointFor(x, 0));
        Assert.AreEqual(2, FourPointInterpolation.FirstPointFor(x, 9));
    }

    private static NodeValues CubicFunction(double x, double y) => new(
        Value: 1 + 0.2 * x * x * x * y * y + 3 * y * y * y - x * y,
        X: 0.6 * x * x * y * y - y,
        Y: 0.4 * x * x * x * y + 9 * y * y - x,
        XX: 1.2 * x * y * y,
        XY: 1.2 * x * x * y - 1,
        YY: 0.4 * x * x * x + 18 * y);

    private static NodeValues QuadraticFunction(double x, double y) => new(
        Value: 1 + 0.2 * x * x + 3 * y * y + x * y,
        X: 0.4 * x + y,
        Y: 6 * y + x,
        XX: 0.4,
        XY: 1,
        YY: 6);

    private static UniformTable TableOf(Func<double, double, NodeValues> function)
    {
        var limits = new TableLimits(10, 50, 1, 16, 30, 4, 1, 0);
        var table = new UniformTable(
            Property.Temperature, GridAxis.Linear(10, 50, 5), GridAxis.Logarithmic(1, 16, 5), limits);
        for (int column = 0; column < table.Columns.Count; column++)
        {
            for (int row = 0; row < table.Rows.Count; row++)
            {
                table.AllValuesOf(Density)[table.IndexOf(new GridPosition(column, row))] =
                    function(table.Columns[column], table.Rows[row]);
            }
        }

        return table;
    }

    private static void AssertIsExact(
        IGridInterpolation interpolation, Func<double, double, NodeValues> function, double x, double y)
    {
        GridPosition position = interpolation.PositionOf(x, y);
        NodeValues expected = function(x, y);

        Gradient slopes = interpolation.Slopes(Density, position, x, y);

        Close.AssertAreClose(expected.Value, interpolation.Value(Density, position, x, y), 1e-12);
        Close.AssertAreClose(expected.X, Gradient.Derivative(slopes, new Gradient(1, 0), new Gradient(0, 1)), 1e-12);
        Close.AssertAreClose(expected.Y, Gradient.Derivative(slopes, new Gradient(0, 1), new Gradient(1, 0)), 1e-12);
    }
}
