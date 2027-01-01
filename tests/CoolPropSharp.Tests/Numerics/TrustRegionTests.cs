using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class TrustRegionTests
{
    [TestMethod]
    [DataRow(3.0, 3.0)]
    [DataRow(0.1, 2.0)]
    public void The_minimum_at_the_end_of_a_curved_valley_is_found(double x, double y)
    {
        // The function of H. H. Rosenbrock (1960) has its minimum at (1, 1), at the end of a flat, curved valley.
        Valley end = TrustRegion.Minimise(
            new Valley(x, y), (_, position) => new Valley(position[0], position[1]), IsMinimum, radius: 0.5);

        Assert.AreEqual(1, end.Position[0], 1e-8);
        Assert.AreEqual(1, end.Position[1], 1e-8);
    }

    [TestMethod]
    public void A_region_without_values_is_avoided()
    {
        Valley end = TrustRegion.Minimise(
            new Valley(3, 3),
            (_, position) => position[1] < 1.2 ? null : new Valley(position[0], position[1]),
            IsMinimum,
            radius: 0.5);

        Assert.IsTrue(end.Position[1] >= 1.2);
        Assert.IsTrue(end.Value < new Valley(3, 3).Value);
    }

    private static bool IsMinimum(Valley point) => point.Gradient.Max(Math.Abs) < 1e-10;

    /// <summary>(1 - x)² + 100·(y - x²)².</summary>
    private sealed class Valley(double x, double y) : ISmoothPoint
    {
        public double[] Position => [x, y];

        public double Value => (1 - x) * (1 - x) + 100 * (y - x * x) * (y - x * x);

        public double[] Gradient => [-2 * (1 - x) - 400 * x * (y - x * x), 200 * (y - x * x)];

        public double[,] Hessian => new[,] { { 2 - 400 * y + 1200 * x * x, -400 * x }, { -400 * x, 200 } };

        public double[] Scale => [1, 1];
    }
}
