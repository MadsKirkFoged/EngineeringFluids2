using CoolPropSharp.PcSaft;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.PcSaft.Differentiable;

namespace CoolPropSharp.Tests.PcSaft;

[TestClass]
public class DifferentiableTests
{
    /// <summary>Functions with their first and second derivatives, found by hand.</summary>
    private static readonly
        (string Name, Func<Differentiable, Differentiable> F, Func<double, (double, double, double)> ByHand)[] s_functions =
    [
        ("sum", x => 3 + x - 2, x => (x + 1, 1, 0)),
        ("minus", x => -x, x => (-x, -1, 0)),
        ("product", x => x * (2 * x), x => (2 * x * x, 4 * x, 4)),
        ("quotient", x => 1 / x, x => (1 / x, -1 / (x * x), 2 / (x * x * x))),
        ("quotient of two", x => x / (1 + x), x => (x / (1 + x), 1 / ((1 + x) * (1 + x)), -2 / Math.Pow(1 + x, 3))),
        ("exponential", x => Exp(2 * x), x => (Math.Exp(2 * x), 2 * Math.Exp(2 * x), 4 * Math.Exp(2 * x))),
        ("logarithm", Log, x => (Math.Log(x), 1 / x, -1 / (x * x))),
        ("logarithm of 1 + x", LogOnePlus, x => (Math.Log(1 + x), 1 / (1 + x), -1 / ((1 + x) * (1 + x)))),
        ("root", Sqrt, x => (Math.Sqrt(x), 0.5 / Math.Sqrt(x), -0.25 / (x * Math.Sqrt(x)))),
        ("square", Square, x => (x * x, 2 * x, 2)),
        ("cube", Cube, x => (x * x * x, 3 * x * x, 6 * x)),
        ("polynomial", x => Polynomial([1, 2, 3], x), x => (1 + 2 * x + 3 * x * x, 2 + 6 * x, 6)),
    ];

    [TestMethod]
    public void Every_operation_has_the_derivatives_that_are_found_by_hand()
    {
        const double Tolerance = 1e-14;
        foreach (double x in new[] { 0.3, 1.7 })
        {
            foreach (var (name, function, byHand) in s_functions)
            {
                Differentiable actual = function(Variable(x));
                (double value, double first, double second) = byHand(x);
                Assert.AreEqual(value, actual.Value, Tolerance * Math.Abs(value), $"{name} at {x}");
                Assert.AreEqual(first, actual.First, Tolerance * Math.Abs(first), $"slope of {name} at {x}");
                Assert.AreEqual(second, actual.Second, 4 * Tolerance * Math.Abs(second), $"curvature of {name} at {x}");
            }
        }
    }

    [TestMethod]
    public void The_logarithm_of_almost_1_keeps_all_digits()
    {
        // ln(1 + x) = x - x²/2 + ...
        Differentiable actual = LogOnePlus(Variable(1e-12));

        Assert.AreEqual(1e-12 - 0.5e-24, actual.Value, 1e-27);
    }

    [TestMethod]
    public void A_constant_has_no_derivatives()
    {
        Differentiable constant = 4.2;

        Assert.AreEqual(4.2, constant.Value);
        Assert.AreEqual(0, constant.First);
        Assert.AreEqual(0, constant.Second);
    }
}
