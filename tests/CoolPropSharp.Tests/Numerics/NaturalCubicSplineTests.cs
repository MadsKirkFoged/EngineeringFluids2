using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class NaturalCubicSplineTests
{
    private static readonly double[] s_x = [0, 1, 2.5, 3, 4.75, 6];

    private static readonly NaturalCubicSpline s_sine = NaturalCubicSpline.Through(Math.Sin, s_x);

    [TestMethod]
    public void The_curve_goes_through_its_points()
    {
        foreach (double x in s_x)
        {
            Assert.AreEqual(Math.Sin(x), s_sine.At(x), 1e-15);
        }
    }

    [TestMethod]
    public void The_spline_of_three_points_is_the_one_found_on_paper()
    {
        // The curvature in the middle follows from 1/6 * 0 + 2/3 * m + 1/6 * 0 = -2, so it is -3.
        var spline = new NaturalCubicSpline([0, 1, 2], [0, 1, 0]);

        Assert.AreEqual(0.6875, spline.At(0.5), 1e-15);
        CollectionAssert.AreEqual(new[] { 1.5, 0, -1.5 }, spline.Slopes());
    }

    [TestMethod]
    public void Two_points_give_a_straight_line()
    {
        var line = new NaturalCubicSpline([1, 3], [5, 9]);

        Assert.AreEqual(6, line.At(1.5), 1e-15);
        Assert.AreEqual(11, line.At(4), 1e-14);
        CollectionAssert.AreEqual(new[] { 2.0, 2.0 }, line.Slopes());
    }

    [TestMethod]
    public void The_slopes_are_those_of_the_curve_on_both_sides_of_each_point()
    {
        const double Step = 1e-6;
        double[] slopes = s_sine.Slopes();
        for (int i = 0; i < s_x.Length; i++)
        {
            Assert.AreEqual(slopes[i], (s_sine.At(s_x[i] + Step) - s_sine.At(s_x[i])) / Step, 1e-5);
            Assert.AreEqual(slopes[i], (s_sine.At(s_x[i]) - s_sine.At(s_x[i] - Step)) / Step, 1e-5);
        }
    }

    [TestMethod]
    public void Points_that_do_not_ascend_or_do_not_match_are_refused()
    {
        Assert.ThrowsException<ArgumentException>(() => new NaturalCubicSpline([1, 1], [2, 3]));
        Assert.ThrowsException<ArgumentException>(() => new NaturalCubicSpline([1, double.NaN], [2, 3]));
        Assert.ThrowsException<ArgumentException>(() => new NaturalCubicSpline([1], [2]));
        Assert.ThrowsException<ArgumentException>(() => new NaturalCubicSpline([1, 2, 3], [2, 3]));
    }
}
