using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class MinimumTests
{
    [TestMethod]
    public void The_smallest_value_is_found()
    {
        Assert.AreEqual(1, Minimum.Golden(x => (x - 1) * (x - 1), -3, 10), 1e-6);
        Assert.AreEqual(Math.PI, Minimum.Golden(Math.Cos, 2, 5), 1e-6);
        Assert.AreEqual(0.3, Minimum.Golden(x => Math.Abs(x - 0.3), 0, 1), 1e-7);
    }

    [TestMethod]
    public void It_may_lie_at_an_end()
    {
        Assert.AreEqual(2, Minimum.Golden(x => x, 2, 5), 1e-6);
        Assert.AreEqual(5, Minimum.Golden(x => -x, 2, 5), 1e-6);
    }
}
