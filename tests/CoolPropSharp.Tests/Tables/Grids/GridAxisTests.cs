using CoolPropSharp.Tables.Grids;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Tables.Grids;

[TestClass]
public sealed class GridAxisTests
{
    /// <summary>exp(ln p) is one digit lower for the triple point pressure of water, where the saturation curve starts.</summary>
    [TestMethod]
    public void A_logarithmic_axis_starts_exactly_at_its_minimum()
    {
        const double TriplePressure = 611.65480089686844;
        Assert.AreNotEqual(TriplePressure, Math.Exp(Math.Log(TriplePressure)));

        Assert.AreEqual(TriplePressure, GridAxis.Logarithmic(TriplePressure, 1e9, 200).Minimum);
    }

    [TestMethod]
    public void A_linear_axis_has_equal_distances()
    {
        GridAxis axis = GridAxis.Linear(10, 50, 5);

        CollectionAssert.AreEqual(
            new double[] { 10, 20, 30, 40, 50 }, Enumerable.Range(0, axis.Count).Select(i => axis[i]).ToArray());
        Close.AssertAreClose(2.5, axis.PlaceOf(35), 1e-15);
    }

    [TestMethod]
    public void A_logarithmic_axis_has_equal_ratios()
    {
        GridAxis axis = GridAxis.Logarithmic(1, 10_000, 5);

        Close.AssertAreClose(100, axis[2], 1e-14);
        Close.AssertAreClose(1000, axis[3], 1e-14);
        Close.AssertAreClose(2.5, axis.PlaceOf(Math.Sqrt(1e5)), 1e-14);
    }

    [TestMethod]
    [DataRow(-5, 0)]
    [DataRow(10, 0)]
    [DataRow(19.9, 0)]
    [DataRow(20, 1)]
    [DataRow(50, 3)]
    [DataRow(99, 3)]
    public void Every_value_has_an_interval_that_exists(double value, int expected) =>
        Assert.AreEqual(expected, GridAxis.Linear(10, 50, 5).IntervalOf(value));

    [TestMethod]
    public void The_nearest_value_is_the_nearest_on_the_scale_of_the_axis()
    {
        // The middle between 10 and 100 is 55, but 31.6 on a logarithmic scale.
        Assert.AreEqual(1, GridAxis.Logarithmic(1, 100, 3).NearestTo(31));
        Assert.AreEqual(2, GridAxis.Logarithmic(1, 100, 3).NearestTo(32));
        Assert.AreEqual(1, GridAxis.Linear(0, 20, 3).NearestTo(14));
        Assert.AreEqual(2, GridAxis.Linear(0, 20, 3).NearestTo(16));
    }

    [TestMethod]
    public void A_number_without_a_logarithm_is_not_on_a_logarithmic_axis()
    {
        GridAxis pressures = GridAxis.Logarithmic(1, 100, 3);

        Assert.IsFalse(pressures.Contains(0));
        Assert.IsFalse(pressures.Contains(-10));
        Assert.IsFalse(pressures.Contains(double.NaN));
        Assert.IsTrue(pressures.Contains(1));
        Assert.IsTrue(pressures.Contains(100));
        Assert.IsFalse(pressures.Contains(100.01));
    }
}
