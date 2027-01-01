using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public class PolynomialTests
{
    [TestMethod]
    public void The_first_coefficient_belongs_to_the_power_zero() =>
        Assert.AreEqual(5 - 2 * 3 + 7 * 9, Polynomial.At(3, 5, -2, 7));

    [TestMethod]
    public void The_slope_is_the_derivative() => Assert.AreEqual(-2 + 2 * 7 * 3, Polynomial.SlopeAt(3, 5, -2, 7));

    [TestMethod]
    public void A_sum_without_terms_is_zero() => Assert.AreEqual(0, Polynomial.At(3) + Polynomial.SlopeAt(3));
}
