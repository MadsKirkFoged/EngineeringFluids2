using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

/// <summary>A bad estimate would only cost time, because a search follows it. So no other test would notice it.</summary>
[TestClass]
public sealed class InverseEstimateTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(-1)]
    public void An_x_that_is_a_cubic_polynomial_of_y_is_exact(int direction)
    {
        // x = y + y³/4 for a rising curve from y = 0 to 2, and its mirror image for a falling one.
        double X(double y) => direction * (y + y * y * y / 4);
        double Slope(double y) => direction / (1 + 3 * y * y / 4);
        (double first, double last) = direction > 0 ? (0.0, 2.0) : (2.0, 0.0);
        var estimate = new InverseEstimate(
            new CurvePoint(X(first), first), Slope(first), new CurvePoint(X(last), last), Slope(last));

        foreach (double y in new[] { 0, 0.3, 1, 1.7, 2 })
        {
            Assert.AreEqual(X(y), estimate.At(y), 1e-14);
        }
    }

    [TestMethod]
    [DataRow(0, 1, DisplayName = "The slope vanishes")]
    [DataRow(0.05, 1, DisplayName = "The polynomial would leave the range")]
    public void A_straight_line_replaces_a_polynomial_that_cannot_be_used(double slopeAtStart, double slopeAtEnd)
    {
        var estimate = new InverseEstimate(new CurvePoint(0, 0), slopeAtStart, new CurvePoint(1, 1), slopeAtEnd);

        Assert.AreEqual(0.3, estimate.At(0.3), 1e-15);
    }
}
