using CoolPropSharp.Tables.Surfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>The parts that tables consist of: scales, nodes, filled holes and decomposed values.</summary>
[TestClass]
public sealed class SurfaceTableTests
{
    [TestMethod]
    public void Scales_run_from_0_to_1_and_back()
    {
        AxisScale[] scales =
        [
            AxisScale.Linear(2, 50), AxisScale.Logarithmic(2, 50),
            AxisScale.DenseAtLowerEnd(2, 50), AxisScale.DenseAtUpperEnd(2, 50),
        ];
        foreach (AxisScale scale in scales)
        {
            Assert.AreEqual(0, scale.ToUnit(2), 1e-15);
            Assert.AreEqual(1, scale.ToUnit(50), 1e-15);
            Assert.AreEqual(17, scale.FromUnit(scale.ToUnit(17)), 1e-13);
            Assert.IsTrue(scale.Contains(2) && scale.Contains(50) && !scale.Contains(50.001) && !scale.Contains(1.999));
        }
    }

    [TestMethod]
    public void Each_scale_puts_the_middle_where_its_nodes_shall_be_dense()
    {
        Assert.AreEqual(10, AxisScale.Logarithmic(1, 100).FromUnit(0.5), 1e-13);
        Assert.AreEqual(1 + 99 / 8.0, AxisScale.DenseAtLowerEnd(1, 100).FromUnit(0.5), 1e-13);
        Assert.AreEqual(100 - 99 / 8.0, AxisScale.DenseAtUpperEnd(1, 100).FromUnit(0.5), 1e-13);
    }

    [TestMethod]
    public void A_range_must_ascend() =>
        Assert.ThrowsException<ArgumentException>(() => AxisScale.Logarithmic(5, 5));

    [TestMethod]
    public void Nodes_are_even_or_crowd_at_the_borders()
    {
        CollectionAssert.AreEqual(new[] { 0, 0.25, 0.5, 0.75, 1 }, NodeLine.Even(5).Positions.ToArray());

        double[] dense = NodeLine.DenseAtBorders(5).Positions.ToArray();

        Assert.AreEqual(0.001, dense[0], 1e-15);
        Assert.AreEqual(0.5, dense[2], 1e-15);
        Assert.AreEqual(0.999, dense[4], 1e-15);
        Assert.IsTrue(dense[1] - dense[0] < dense[2] - dense[1]);
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(0.0005, 0, DisplayName = "in the margin before the first node")]
    [DataRow(0.6, 2)]
    [DataRow(1, 3)]
    public void The_cell_of_a_position_is_found(double position, int expected) =>
        Assert.AreEqual(expected, NodeLine.DenseAtBorders(5).Locate(position).Index);

    [TestMethod]
    public void Holes_are_filled_from_their_neighbours()
    {
        const double Hole = double.NaN;
        double[][] rows = [[Hole, 1, Hole, Hole, 4, Hole], [Hole, Hole, Hole, Hole, Hole, Hole], [5, 5, 5, 5, 5, 5]];

        Assert.IsTrue(HoleFiller.TryFill(rows, WithoutEstimates(rows)));

        CollectionAssert.AreEqual(new double[] { 1, 1, 2, 3, 4, 4 }, rows[0]);
        CollectionAssert.AreEqual(new double[] { 5, 5, 5, 5, 5, 5 }, rows[1], "An empty row gets the median.");
    }

    [TestMethod]
    public void A_table_of_nothing_but_holes_cannot_be_filled() =>
        Assert.IsFalse(HoleFiller.TryFill([[double.NaN, double.NaN]], [[double.NaN, double.NaN]]));

    [TestMethod]
    public void Estimates_give_holes_their_shape_and_meet_the_values_beside_them()
    {
        const double Hole = double.NaN;
        double[][] rows = [[Hole, Hole, 32, Hole, 55, Hole], [Hole, Hole, Hole, Hole, Hole, Hole]];
        double[][] estimates = [[10, 20, 30, 40, 50, Hole], [1, 2, 3, 4, 5, 6]];

        Assert.IsTrue(HoleFiller.TryFill(rows, estimates));

        // The estimate is 2 too low at the third value and 5 too low at the fifth. At the start it is taken as right.
        double[] expected = [10 + 2 / 3.0, 20 + 4 / 3.0, 32, 40 + 3.5, 55, 55];
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], rows[0][i], 1e-12);
        }

        CollectionAssert.AreEqual(new double[] { 1, 2, 3, 4, 5, 6 }, rows[1]);
    }

    [TestMethod]
    public void Estimates_are_used_even_if_some_are_missing()
    {
        const double Hole = double.NaN;
        double[][] rows = [[Hole, Hole, Hole, Hole], [Hole, Hole, Hole, 7]];
        double[][] estimates = [[1, 2, Hole, Hole], [1, 2, Hole, Hole]];

        Assert.IsTrue(HoleFiller.TryFill(rows, estimates));

        CollectionAssert.AreEqual(new double[] { 1, 2, 2, 2 }, rows[0]);
        CollectionAssert.AreEqual(new double[] { 1, 2, 4.5, 7 }, rows[1]);
    }

    private static double[][] WithoutEstimates(double[][] rows) =>
        Array.ConvertAll(rows, row => Array.ConvertAll(row, _ => double.NaN));

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void A_decomposed_table_gives_back_a_smooth_function(bool isLogarithmic)
    {
        static double Function(double across, double along) => 2 + Math.Sin(2 * across + along) + across * along;
        NodeLine across = NodeLine.DenseAtBorders(40);
        NodeLine along = NodeLine.Even(60);
        double[][] values =
        [
            .. across.Positions.ToArray().Select(
                u => along.Positions.ToArray().Select(v => Function(u, v)).ToArray()),
        ];

        DecomposedTable table = DecomposedTable.Of(values, isLogarithmic, across, along, rank: 5);

        foreach ((double u, double v) in new[] { (0.31, 0.77), (0.5, 0.5), (0.93, 0.12) })
        {
            double expected = isLogarithmic ? Math.Exp(Function(u, v)) : Function(u, v);
            Assert.AreEqual(expected, table.At(across.Locate(u), along.Locate(v)), 1e-5 * expected);
        }
    }

    [TestMethod]
    [DataRow("Water", typeof(PolynomialSaturation))]
    [DataRow("R410A", typeof(PolynomialSaturation))]
    [DataRow("R22", typeof(ModelSaturation), DisplayName = "R22, whose curve starts with a kink")]
    public void The_saturation_curve_is_that_of_the_equations(string fluid, Type expectedType)
    {
        FluidModel model = Fluid.LoadPure(fluid);
        ISaturation saturation = SurfaceSource.Of(model).Saturation;
        double triple = model.Constant(Property.TriplePointTemperature);
        double critical = model.Constant(Property.CriticalTemperature);

        Assert.IsInstanceOfType(saturation, expectedType);
        foreach (double fraction in new[] { 0.01, 0.3, 0.7, 0.95 })
        {
            double temperature = triple + fraction * (critical - triple);
            FluidState liquid = model.StateAt(Property.Temperature, temperature, Property.MassQuality, 0);
            FluidState vapour = model.StateAt(Property.Temperature, temperature, Property.MassQuality, 1);

            SaturatedPair atTemperature = saturation.AtTemperature(temperature)!;
            SaturatedPhase vapourAtPressure = saturation.AtPressure(vapour.Pressure)!.Vapour;

            Assert.AreEqual(1, atTemperature.Liquid.Pressure / liquid.Pressure, 1e-11);
            Assert.AreEqual(1, atTemperature.Vapour.Pressure / vapour.Pressure, 1e-11);
            Assert.AreEqual(1, atTemperature.Liquid.Density / liquid.MassDensity, 1e-11);
            Assert.AreEqual(1, vapourAtPressure.Temperature / temperature, 1e-11);
            Assert.AreEqual(1, vapourAtPressure.Density / vapour.MassDensity, 1e-10);
            Assert.AreEqual(vapour[Property.MassEnthalpy], atTemperature.Vapour.Enthalpy, 1e-5);
            Assert.AreEqual(liquid[Property.MassEntropy], atTemperature.Liquid.Entropy, 1e-8);
        }
    }
}
