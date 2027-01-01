using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class ChebyshevTests
{
    [TestMethod]
    public void A_series_equals_the_polynomial_written_out()
    {
        // 1 T0 + 2 T1 + 3 T2 + 4 T3 with T2 = 2u^2 - 1 and T3 = 4u^3 - 3u, on the interval from 10 to 14.
        var series = new ChebyshevSeries(10, 14, 1, 2, 3, 4);

        foreach (double u in new[] { -1, -0.4, 0, 0.3, 1 })
        {
            double expected = 1 + (2 * u) + (3 * ((2 * u * u) - 1)) + (4 * ((4 * u * u * u) - (3 * u)));
            Assert.AreEqual(expected, series.At(12 + (2 * u)), 1e-14);
        }
    }

    [TestMethod]
    public void Interpolation_represents_a_smooth_function_and_its_derivative()
    {
        ChebyshevSeries sine = ChebyshevSeries.Interpolate(Math.Sin, 1, 3, degree: 16);
        ChebyshevSeries cosine = sine.Derivative();

        for (double x = 1; x <= 3; x += 0.125)
        {
            Assert.AreEqual(Math.Sin(x), sine.At(x), 2e-15);
            Assert.AreEqual(Math.Cos(x), cosine.At(x), 1e-13);
        }
    }

    [TestMethod]
    public void Interpolation_passes_through_both_ends()
    {
        // The value at an end is the sum of 13 rounded coefficients, so a few units in the last place are lost.
        ChebyshevSeries series = ChebyshevSeries.Interpolate(Math.Exp, 0.1, 0.7, degree: 12);

        Assert.AreEqual(Math.Exp(0.1), series.At(0.1), 2e-15);
        Assert.AreEqual(Math.Exp(0.7), series.At(0.7), 2e-15);
    }

    [TestMethod]
    public void The_derivative_of_a_constant_is_zero()
    {
        Assert.AreEqual(0, new ChebyshevSeries(0, 1, 5).Derivative().At(0.5));
    }

    [TestMethod]
    public void All_roots_inside_the_interval_are_found()
    {
        // The Chebyshev polynomial T12 has the roots cos((k - 1/2) pi / 12).
        var coefficients = new double[13];
        coefficients[12] = 1;
        IReadOnlyList<double> roots = new ChebyshevSeries(-1, 1, coefficients).Roots();

        Assert.AreEqual(12, roots.Count);
        for (int i = 0; i < 12; i++)
        {
            Assert.AreEqual(Math.Cos((11.5 - i) * Math.PI / 12), roots[i], 1e-15);
        }
    }

    /// <summary>Roots that lie close together can only be told apart by the extremum between them.</summary>
    [TestMethod]
    [DataRow(1e-2)]
    [DataRow(1e-4)]
    [DataRow(1e-6)]
    public void Two_roots_close_together_are_both_found(double distance)
    {
        // The parabola has the roots 0.3 and 0.3 + distance. The other factor has another root at 0.9.
        double Function(double x) => (x - 0.3) * (x - 0.3 - distance) * (x - 0.9) * Math.Exp(x);
        IReadOnlyList<double> roots = ChebyshevSeries.Interpolate(Function, -1, 2, degree: 24).Roots();

        // The rounding of the coefficients moves roots further if the curve is almost level there.
        double tolerance = 1e-14 / distance;
        Assert.AreEqual(3, roots.Count);
        Assert.AreEqual(0.3, roots[0], tolerance);
        Assert.AreEqual(0.3 + distance, roots[1], tolerance);
        Assert.AreEqual(0.9, roots[2], 1e-13);
    }

    [TestMethod]
    public void A_curve_that_comes_close_to_zero_has_no_root_there()
    {
        ChebyshevSeries above = ChebyshevSeries.Interpolate(x => (x - 0.3) * (x - 0.3) + 1e-12, -1, 2, degree: 12);

        Assert.AreEqual(0, above.Roots().Count);
        Assert.AreEqual(0, new ChebyshevSeries(-1, 1, 0, 0, 0, 0).Roots().Count);
    }

    [TestMethod]
    public void A_root_in_the_middle_of_the_interval_is_found_once()
    {
        // The search halves the interval there. T13 is an odd function, so its value at zero is exactly zero.
        var coefficients = new double[14];
        coefficients[13] = 1;
        IReadOnlyList<double> roots = new ChebyshevSeries(-1, 1, coefficients).Roots();

        Assert.AreEqual(13, roots.Count);
        Assert.AreEqual(0, roots[6]);
    }

    /// <summary>The roots of many polynomials with random coefficients, compared with the changes of sign on a fine grid.</summary>
    [TestMethod]
    public void No_change_of_sign_of_a_random_polynomial_is_missed()
    {
        const int Steps = 3000;
        var random = new Random(1);
        for (int trial = 0; trial < 300; trial++)
        {
            // Polynomials whose coefficients fall quickly look like a fitted function, the others wind through zero.
            double decay = random.NextDouble();
            double[] coefficients =
                [.. Enumerable.Range(0, 16).Select(k => (random.NextDouble() - 0.5) * Math.Pow(decay, k))];
            var series = new ChebyshevSeries(-1, 1, coefficients);
            IReadOnlyList<double> roots = series.Roots();

            CollectionAssert.AreEqual(roots.Order().ToArray(), roots.ToArray());
            for (int i = 0; i < Steps; i++)
            {
                double from = -1 + 2.0 * i / Steps;
                double to = -1 + 2.0 * (i + 1) / Steps;
                bool changesSign = series.At(from) * series.At(to) < 0;
                int found = roots.Count(root => root > from && root <= to);
                Assert.AreEqual(changesSign, found % 2 == 1, $"trial {trial} between {from} and {to}");
            }
        }
    }

    [TestMethod]
    public void Adaptive_fitting_follows_a_function_that_changes_over_many_orders_of_magnitude()
    {
        ChebyshevCurve curve = ChebyshevCurve.Fit(x => 1 / x, 1e-3, 1e3, degree: 12, tolerance: 1e-12);

        for (double x = 1e-3; x <= 1e3; x *= 1.07)
        {
            Assert.AreEqual(1 / x, curve.At(x), 2e-11 / x, $"x = {x}");
        }
    }

    [TestMethod]
    public void Adaptive_fitting_gives_up_on_a_jump()
    {
        Assert.ThrowsException<SolutionNotFoundException>(
            () => ChebyshevCurve.Fit(x => x < 0.3 ? 1 : 2, 0, 1, degree: 8, tolerance: 1e-10));
        Assert.ThrowsException<SolutionNotFoundException>(
            () => ChebyshevCurve.Fit(_ => double.NaN, 0, 1, degree: 8, tolerance: 1e-10));
    }

    [TestMethod]
    public void Every_x_with_the_same_y_is_found_in_ascending_order()
    {
        ChebyshevCurve sine = ChebyshevCurve.Fit(Math.Sin, 0, 19, degree: 12, tolerance: 1e-13);

        IReadOnlyList<double> results = sine.FindAll(0.5);

        double[] expected = [Math.PI / 6, Math.PI * 5 / 6, Math.PI * 13 / 6, Math.PI * 17 / 6, Math.PI * 25 / 6,
            Math.PI * 29 / 6];
        Assert.AreEqual(expected.Length, results.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], results[i], 1e-12);
        }
    }

    [TestMethod]
    public void A_value_at_an_extremum_is_found_once_and_one_beyond_it_not_at_all()
    {
        ChebyshevCurve sine = ChebyshevCurve.Fit(Math.Sin, 0, 3, degree: 12, tolerance: 1e-13);
        double top = sine.At(sine.Pieces.SelectMany(piece => piece.Derivative().Roots()).Single());

        Assert.AreEqual(Math.PI / 2, sine.FindAll(top).Single(), 1e-7);
        Assert.AreEqual(Math.PI / 2, sine.FindAll(top * (1 + 1e-15)).Single(), 1e-7);
        Assert.AreEqual(0, sine.FindAll(top * (1 + 1e-12)).Count);
        Assert.AreEqual(2, sine.FindAll(top * (1 - 1e-12)).Count);
    }

    [TestMethod]
    public void A_value_exactly_at_a_joint_is_found_once()
    {
        ChebyshevCurve curve = ChebyshevCurve.Fit(Math.Exp, 0, 40, degree: 8, tolerance: 1e-13);
        Assert.IsTrue(curve.Pieces.Count > 4);

        foreach (double joint in curve.Pieces.Select(piece => piece.Upper).Prepend(curve.Lower))
        {
            Assert.AreEqual(joint, curve.FindAll(curve.At(joint)).Single());
        }
    }

    [TestMethod]
    public void The_end_of_a_curve_is_found_beside_another_solution_in_spite_of_rounding()
    {
        // The parabola has the value 1 at its start and once more at 2.
        ChebyshevCurve parabola = ChebyshevCurve.Fit(x => (x - 1) * (x - 1), 0, 3, degree: 8, tolerance: 1e-13);

        IReadOnlyList<double> results = parabola.FindAll(parabola.At(0) * (1 + 1e-15));

        Assert.AreEqual(2, results.Count);
        Assert.AreEqual(0, results[0]);
        Assert.AreEqual(2, results[1], 1e-12);
    }

    [TestMethod]
    public void A_curve_with_a_gap_between_two_pieces_is_refused()
    {
        Assert.ThrowsException<ArgumentException>(
            () => new ChebyshevCurve([new ChebyshevSeries(0, 1, 1, 2), new ChebyshevSeries(1.5, 2, 3, 4)]));
    }

    [TestMethod]
    public void A_steep_and_a_flat_part_of_a_curve_are_inverted_to_the_last_digits()
    {
        // The slope of this function is zero at 1, where Newton's method alone would fail.
        ChebyshevCurve curve = ChebyshevCurve.Fit(x => Math.Pow(x - 1, 2) * Math.Exp(3 * x), 1, 4, degree: 16, 1e-14);

        foreach (double x in new[] { 1.0001, 1.01, 1.5, 2.3, 3.999 })
        {
            Assert.AreEqual(x, curve.FindAll(curve.At(x)).Single(), 1e-9);
        }
    }

    [TestMethod]
    public void The_highest_solution_is_the_last_one_of_all()
    {
        ChebyshevCurve sine = ChebyshevCurve.Fit(Math.Sin, 0.5, 19, degree: 12, tolerance: 1e-13);
        ChebyshevCurve rising = ChebyshevCurve.Fit(Math.Exp, 0, 40, degree: 8, tolerance: 1e-13);
        ChebyshevCurve falling = ChebyshevCurve.Fit(x => Math.Exp(-x), 0, 40, degree: 8, tolerance: 1e-13);

        foreach (ChebyshevCurve curve in new[] { sine, rising, falling })
        {
            // The ends and the joints are the places where one solution could be mistaken for another.
            double[] places = [curve.Lower, 0.7, 3, 11, .. curve.Pieces.Select(piece => piece.Upper)];
            foreach (double y in places.Select(curve.At))
            {
                foreach (double nearby in new[] { y, y * (1 + 3e-15), y * (1 - 3e-15), y * (1 + 1e-12), y * (1 - 1e-12) })
                {
                    IReadOnlyList<double> all = curve.FindAll(nearby);
                    Assert.AreEqual(all.Count > 0 ? all[^1] : null, curve.FindHighest(nearby), $"y = {nearby:R}");
                }
            }

            Assert.IsNull(curve.FindHighest(1e20));
        }

        Assert.AreEqual(Math.PI * 29 / 6, sine.FindHighest(0.5)!.Value, 1e-12);
    }

    /// <summary>
    /// Where two pieces of a fitted curve meet, their values differ in the last digits. A value between them belongs to neither, but
    /// it is a value of the curve all the same.
    /// </summary>
    [TestMethod]
    public void A_value_in_the_tiny_gap_between_two_pieces_belongs_to_the_joint()
    {
        const double Gap = 1e-9;
        foreach (int direction in new[] { 1, -1 })
        {
            // y = 1 + x up to 2, and then a straight line that starts higher by the gap. In the second case both fall.
            var curve = new ChebyshevCurve(
            [
                new ChebyshevSeries(0, 2, direction * 2, direction * 1),
                new ChebyshevSeries(2, 4, direction * (4 + Gap), direction * 1),
            ]);
            double y = direction * (3 + Gap / 2);

            Assert.AreEqual(2, curve.FindAll(y).Single(), Gap);
            Assert.AreEqual(2, curve.FindHighest(y)!.Value, Gap);
        }
    }
}
