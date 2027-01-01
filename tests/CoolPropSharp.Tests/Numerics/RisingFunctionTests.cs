using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class RisingFunctionTests
{
    [TestMethod]
    public void The_root_is_found_from_any_start()
    {
        foreach (double start in new[] { 0, 1, 2.5, 100 })
        {
            RisingRoot root = RisingFunction.FindRoot(x => (x * x * x - 8, 3 * x * x), 0, 100, start, 1e-10);

            Assert.AreEqual(RootPosition.InRange, root.Position);
            Assert.AreEqual(2, root.X, 1e-14);
        }
    }

    [TestMethod]
    public void A_step_that_would_leave_the_range_is_not_taken()
    {
        // From 3, Newton's method moves away from the root of the arc tangent faster and faster.
        double leftmost = double.PositiveInfinity;

        RisingRoot root = RisingFunction.FindRoot(
            x =>
            {
                leftmost = Math.Min(leftmost, x);
                return (Math.Atan(x), 1 / (1 + x * x));
            },
            -5,
            5,
            3,
            1e-12);

        Assert.AreEqual(0, root.X, 1e-14);
        Assert.IsTrue(leftmost >= -5);
    }

    [TestMethod]
    public void A_sudden_change_of_the_slope_does_not_stop_the_search()
    {
        // Energies do this where a fluid begins to boil.
        static (double, double) Function(double x) => x < 1 ? (x - 1.5, 1) : (100 * (x - 1.005), 100);

        Assert.AreEqual(1.005, RisingFunction.FindRoot(Function, 0, 10, 0.1, 1e-12).X, 1e-14);
        Assert.AreEqual(1.005, RisingFunction.FindRoot(Function, 0, 10, 9, 1e-12).X, 1e-14);
    }

    [TestMethod]
    [DataRow(-1, "BelowRange", 0)]
    [DataRow(11, "AboveRange", 10)]
    public void The_side_is_reported_when_the_root_is_out_of_range(double root, string position, double nearestEnd)
    {
        RisingRoot result = RisingFunction.FindRoot(x => (x - root, 1), 0, 10, 5, 1e-12);

        Assert.AreEqual(position, result.Position.ToString());
        Assert.AreEqual(nearestEnd, result.X);
    }

    [TestMethod]
    public void A_value_that_is_not_a_number_is_an_error()
    {
        Assert.ThrowsException<SolutionNotFoundException>(
            () => RisingFunction.FindRoot(_ => (double.NaN, 1), 0, 10, 5, 1e-12));
    }
}
