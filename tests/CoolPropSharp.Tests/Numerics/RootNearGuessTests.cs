using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class RootNearGuessTests
{
    /// <summary>The tabulated root of Wallis' cubic x^3 - 2 x - 5.</summary>
    private const double Root = 2.0945514815423265;

    [TestMethod]
    public void Every_method_finds_the_root()
    {
        Assert.AreEqual(Root, RootNearGuess.Secant(x => WithSlope(x).Item1, 2.5, 0.1).Root, 1e-15);
        Assert.AreEqual(Root, RootNearGuess.Newton(WithSlope, 2.5).Root, 1e-15);
        Assert.AreEqual(Root, RootNearGuess.Halley(WithTwoDerivatives, 2.5).Root, 1e-15);
        Assert.AreEqual(Root, RootNearGuess.Householder(WithThreeDerivatives, 2.5).Root, 1e-15);
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void One_step_reduces_the_error_with_the_order_of_the_method(int order)
    {
        // An order n turns an error of e into about c e^n, so ten times less error becomes 10^n times less.
        double coarse = ErrorAfterOneStep(order, 0.1);
        double fine = ErrorAfterOneStep(order, 0.01);

        Assert.AreEqual(order, Math.Log10(coarse / fine), 0.1);
    }

    [TestMethod]
    public void The_step_from_the_last_point_is_still_taken_so_the_root_is_better_than_the_tolerance()
    {
        RootResult result = RootNearGuess.Newton(WithSlope, 2.2, residualTolerance: 1e-2);

        Assert.IsTrue(Math.Abs(result.Residual) is > 1e-6 and < 1e-2, $"Residual {result.Residual}");
        Assert.AreEqual(Root, result.Root, 1e-6);
    }

    [TestMethod]
    public void A_start_at_the_root_is_returned_even_when_the_slope_is_zero()
    {
        Assert.AreEqual(0, RootNearGuess.Newton(x => (x * x, 2 * x), 0).Root);
        Assert.AreEqual(1, RootNearGuess.Secant(x => x - 1, 0.5, 0.5).Root);
    }

    [TestMethod]
    public void A_flat_function_is_reported()
    {
        Assert.IsFalse(RootNearGuess.Newton(_ => (1, 0), 5).Found);
        Assert.IsFalse(RootNearGuess.Secant(_ => 1, 5, 1).Found);
    }

    /// <summary>
    /// Beside the minimum, the first line is almost level and leads very far away. The line back from there is so steep that
    /// the next step vanishes. This is not a root: the curve never comes below 1.
    /// </summary>
    [TestMethod]
    public void A_vanishing_step_on_a_line_to_a_distant_point_is_no_root()
    {
        RootResult result = RootNearGuess.Secant(x => 1 + Math.Pow(x - 1, 4), start: 1, firstStep: 1e-3);

        Assert.IsFalse(result.Found);
    }

    [TestMethod]
    public void Leaving_the_allowed_range_is_reported_and_not_followed()
    {
        // Newton's method jumps from 3 to a negative x, where the logarithm does not exist.
        RootResult result = RootNearGuess.Newton(x => (Math.Log(x), 1 / x), 3, lowest: 0);

        Assert.IsFalse(result.Found);
        StringAssert.Contains(result.Failure, "allowed range from 0 to");
    }

    [TestMethod]
    public void A_search_that_goes_round_in_circles_is_given_up()
    {
        // Newton's method alternates between 0 and 1 for this function.
        RootResult result = RootNearGuess.Newton(x => ((x * x * x) - (2 * x) + 2, (3 * x * x) - 2), 0);

        Assert.IsFalse(result.Found);
        StringAssert.Contains(result.Failure, "100 steps");
    }

    [TestMethod]
    public void Reading_the_root_of_a_failed_search_throws_the_reason()
    {
        RootResult result = RootNearGuess.Newton(_ => (1, 0), 5);

        Assert.ThrowsException<SolutionNotFoundException>(() => result.Root);
        var error = Assert.ThrowsException<SolutionNotFoundException>(() => result.Require("the boiling temperature"));
        StringAssert.StartsWith(error.Message, "Could not find the boiling temperature.");
        StringAssert.EndsWith(error.Message, result.Failure);
    }

    private static double ErrorAfterOneStep(int order, double startError)
    {
        // A huge tolerance ends the search after the first step.
        const double AnyResidual = 1e9;
        double start = Root + startError;
        RootResult result = order switch
        {
            2 => RootNearGuess.Newton(WithSlope, start, AnyResidual),
            3 => RootNearGuess.Halley(WithTwoDerivatives, start, AnyResidual),
            _ => RootNearGuess.Householder(WithThreeDerivatives, start, AnyResidual),
        };
        return Math.Abs(result.Root - Root);
    }

    private static (double, double) WithSlope(double x) => ((x * x * x) - (2 * x) - 5, (3 * x * x) - 2);

    private static (double, double, double) WithTwoDerivatives(double x) =>
        (WithSlope(x).Item1, WithSlope(x).Item2, 6 * x);

    private static (double, double, double, double) WithThreeDerivatives(double x) =>
        (WithSlope(x).Item1, WithSlope(x).Item2, 6 * x, 6);
}
