using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class BracketedRootTests
{
    /// <summary>
    /// Test functions with their brackets and roots. The first two are classics: Wallis' cubic, whose root is
    /// tabulated, and problem 1 of Alefeld, Potra and Shi (1995). The other roots follow from the inverse function.
    /// </summary>
    private static readonly (string Name, Func<double, double> Function, double Lower, double Upper, double Root)[]
        s_problems =
        [
            ("Wallis", x => (x * x * x) - (2 * x) - 5, 2, 3, 2.0945514815423265),
            ("sin x = x/2", x => Math.Sin(x) - (x / 2), Math.PI / 2, Math.PI, 1.8954942670339809),
            ("exponential", x => Math.Exp(-x) - 0.01, 0, 20, Math.Log(100)),
            ("wide bracket", x => (1 / x) - 1e-3, 1, 1e6, 1000),
            ("flat", x => Math.Pow(x - 1, 9) + 1e-3, 0, 3, 1 - Math.Pow(1e-3, 1.0 / 9)),
            ("steep", x => Math.Tanh(100 * (x - 1.234)), 0.1, 9, 1.234),
            ("falling", x => 2 - (x * x), 0, 10, Math.Sqrt(2)),
            ("negative root", x => (x * x) - 2, -10, 0, -Math.Sqrt(2)),
            ("jump", x => x < 1.7 ? -1 : 1, 0.5, 4, 1.7),
        ];

    [TestMethod]
    public void Brent_finds_the_known_roots_to_machine_precision()
    {
        foreach (var problem in s_problems)
        {
            RootResult result = BracketedRoot.Brent(problem.Function, problem.Lower, problem.Upper);

            Assert.AreEqual(problem.Root, result.Root, 2e-15 * Math.Abs(problem.Root), problem.Name);
        }
    }

    [TestMethod]
    public void Brent_does_not_calculate_known_ends_again_and_finds_the_same_root()
    {
        foreach (var problem in s_problems)
        {
            var points = new List<double>();
            double Function(double x)
            {
                points.Add(x);
                return problem.Function(x);
            }

            RootResult result = BracketedRoot.Brent(
                Function,
                new CurvePoint(problem.Lower, problem.Function(problem.Lower)),
                new CurvePoint(problem.Upper, problem.Function(problem.Upper)));

            RootResult expected = BracketedRoot.Brent(problem.Function, problem.Lower, problem.Upper);
            Assert.AreEqual(expected.Root, result.Root, problem.Name);
            Assert.AreEqual(expected.Residual, result.Residual, problem.Name);
            CollectionAssert.DoesNotContain(points, problem.Lower, problem.Name);
            CollectionAssert.DoesNotContain(points, problem.Upper, problem.Name);
        }
    }

    [TestMethod]
    public void Toms748_finds_the_known_roots_to_the_requested_number_of_bits()
    {
        foreach (var problem in s_problems)
        {
            foreach (int bits in new[] { 20, 30, 50 })
            {
                RootResult result =
                    BracketedRoot.Toms748(problem.Function, problem.Lower, problem.Upper, significantBits: bits);

                double tolerance = Math.Pow(2, 1 - bits) * Math.Abs(problem.Root);
                Assert.AreEqual(problem.Root, result.Root, tolerance, $"{problem.Name}, {bits} bits");
            }
        }
    }

    [TestMethod]
    public void The_order_of_the_ends_does_not_matter()
    {
        static double Function(double x) => Math.Exp(x) - 3;

        Assert.AreEqual(Math.Log(3), BracketedRoot.Brent(Function, 5, 0).Root, 1e-15);
        Assert.AreEqual(Math.Log(3), BracketedRoot.Toms748(Function, 5, 0).Root, 2e-15);
    }

    [TestMethod]
    public void Brent_finds_a_root_at_zero_when_an_absolute_accuracy_is_given()
    {
        RootResult result = BracketedRoot.Brent(x => Math.Sin(x) + (x * x), -0.5, 0.7, absoluteTolerance: 1e-14);

        Assert.AreEqual(0, result.Root, 1e-14);
    }

    [TestMethod]
    public void An_end_that_is_a_root_is_returned_directly()
    {
        Assert.AreEqual(2, BracketedRoot.Brent(x => x - 2, 2, 5).Root);
        Assert.AreEqual(5, BracketedRoot.Toms748(x => x - 5, 2, 5).Root);
    }

    [TestMethod]
    public void An_end_with_a_small_residual_counts_as_root_only_when_allowed()
    {
        static double AlmostZeroAtOne(double x) => x - 1 + 1e-13;

        Assert.IsFalse(BracketedRoot.Brent(AlmostZeroAtOne, 1, 2).Found);
        Assert.AreEqual(1, BracketedRoot.Brent(AlmostZeroAtOne, 1, 2, endResidualTolerance: 1e-12).Root);
        Assert.AreEqual(1, BracketedRoot.Toms748(AlmostZeroAtOne, 1, 2, endResidualTolerance: 1e-12).Root);
    }

    [TestMethod]
    public void Equal_signs_at_both_ends_are_reported_with_the_function_values()
    {
        RootResult result = BracketedRoot.Brent(x => x + 1, 2, 3);

        Assert.IsFalse(result.Found);
        StringAssert.Contains(result.Failure, "f(2) = 3");
        StringAssert.Contains(result.Failure, "f(3) = 4");
    }

    [TestMethod]
    public void A_function_that_is_not_finite_is_reported()
    {
        static double UndefinedInside(double x) => x is > 1.2 and < 1.8 ? double.NaN : x - 1.5;

        Assert.IsFalse(BracketedRoot.Brent(UndefinedInside, 1, 2).Found);
        Assert.IsFalse(BracketedRoot.Toms748(UndefinedInside, 1, 2).Found);
        Assert.IsFalse(BracketedRoot.Brent(Math.Log, 0, 2).Found);
    }

    [TestMethod]
    public void The_limit_on_evaluations_is_kept()
    {
        foreach (var solver in new Func<Func<double, double>, RootResult>[]
        {
            f => BracketedRoot.Brent(f, 0, 20, maximumEvaluations: 6),
            f => BracketedRoot.Toms748(f, 0, 20, maximumEvaluations: 6),
        })
        {
            int evaluations = 0;
            RootResult result = solver(x =>
            {
                evaluations++;
                return Math.Exp(-x) - 0.01;
            });

            Assert.IsFalse(result.Found);
            Assert.AreEqual(6, evaluations);
        }
    }

    [TestMethod]
    public void A_smooth_function_needs_few_evaluations()
    {
        int evaluations = 0;
        double Counted(double x)
        {
            evaluations++;
            return (x * x * x) - (2 * x) - 5;
        }

        BracketedRoot.Brent(Counted, 2, 3);
        Assert.IsTrue(evaluations <= 10, $"Brent used {evaluations} evaluations.");

        evaluations = 0;
        BracketedRoot.Toms748(Counted, 2, 3);
        Assert.IsTrue(evaluations <= 10, $"Algorithm 748 used {evaluations} evaluations.");
    }

    [TestMethod]
    public void The_form_of_the_original_finds_the_known_root_too()
    {
        RootResult result = BracketedRoot.BrentOfOriginal(x => x * x * x - 2 * x - 5, 2, 3);

        Assert.AreEqual(2.0945514815423265, result.Root, 1e-14); // The cubic of Wallis.
    }
}
