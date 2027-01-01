using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class RealRootsTests
{
    [TestMethod]
    [DataRow(1.0, 2.0, 3.0)]
    [DataRow(-5.0, 3.0, 3.5)]
    [DataRow(-3.0, 0.0, 3.0)]
    [DataRow(-7.0, -2.0, -1.0)]
    [DataRow(1e-5, 2e-3, 0.99)]
    [DataRow(1e-9, 1.0, 1e6)]
    [DataRow(-1e8, 1.0, 2.0)]
    public void Three_real_roots_are_found_to_nearly_full_precision(double first, double second, double third)
    {
        foreach (double scale in new[] { 1.0, -3e-12, 1e10 })
        {
            double[] roots = RealRoots.OfCubic(
                scale,
                -scale * (first + second + third),
                scale * ((first * second) + (second * third) + (third * first)),
                -scale * first * second * third);

            AssertRoots([first, second, third], roots, 1e-13);
        }
    }

    [TestMethod]
    [DataRow(2.0, 1.0, 5.0)]
    [DataRow(-0.001, 3.0, 10.0)]
    [DataRow(1000.0, 0.01, 1.0)]
    [DataRow(1.0, 1.0, 0.3)]
    public void A_single_real_root_is_found_beside_a_complex_pair(double root, double realPart, double imaginaryPart)
    {
        // (x - root) times the quadratic with the roots realPart +- i imaginaryPart.
        double product = (realPart * realPart) + (imaginaryPart * imaginaryPart);
        double[] roots = RealRoots.OfCubic(
            1, -(2 * realPart) - root, product + (2 * realPart * root), -product * root);

        AssertRoots([root], roots, 1e-13);
    }

    [TestMethod]
    public void Triple_roots_are_returned_three_times()
    {
        AssertRoots([2, 2, 2], RealRoots.OfCubic(1, -6, 12, -8), 1e-15);
        AssertRoots([0, 0, 0], RealRoots.OfCubic(5, 0, 0, 0), 1e-15);
    }

    [TestMethod]
    public void A_double_root_in_exact_numbers_is_found()
    {
        // (x - 1)(x - 2)^2. Half of all digits are lost at a double root, whatever the method.
        AssertRoots([1, 2, 2], RealRoots.OfCubic(1, -5, 8, -4), 1e-7);
    }

    [TestMethod]
    public void A_small_liquid_volume_keeps_its_digits_beside_a_large_gas_volume()
    {
        // The Soave-Redlich-Kwong equation Z^3 - Z^2 + (A - B - B^2) Z - A B = 0 at a very low pressure.
        const double A = 2.5e-9;
        const double B = 2.0e-10;
        double[] roots = RealRoots.OfCubic(1, -1, A - B - (B * B), -A * B);

        Assert.AreEqual(3, roots.Length);
        foreach (double z in roots)
        {
            double residual = (((((z - 1) * z) + (A - B - (B * B))) * z) - (A * B)) / (A * B);
            double slope = (((3 * z) - 2) * z) + A - B - (B * B);
            Assert.AreEqual(0, residual * A * B / (slope * z), 1e-14, $"Z = {z}");
        }
    }

    [TestMethod]
    public void Lower_degrees_are_solved_when_leading_coefficients_are_zero()
    {
        AssertRoots([-3, 0.5], RealRoots.OfCubic(0, 2, 5, -3), 1e-15);
        AssertRoots([4], RealRoots.OfCubic(0, 0, 2, -8), 1e-15);
        AssertRoots([], RealRoots.OfCubic(0, 0, 0, 1), 0);
    }

    [TestMethod]
    public void Quadratic_equations_do_not_lose_digits_when_the_roots_differ_much()
    {
        AssertRoots([1e-9, 1e9], RealRoots.OfQuadratic(1, -(1e9 + 1e-9), 1), 1e-15);
        AssertRoots([-2, 2], RealRoots.OfQuadratic(1, 0, -4), 1e-15);
        AssertRoots([0, 0], RealRoots.OfQuadratic(3, 0, 0), 0);
        AssertRoots([], RealRoots.OfQuadratic(1, 0, 4), 0);
    }

    private static void AssertRoots(double[] expected, double[] actual, double relativeTolerance)
    {
        Assert.AreEqual(expected.Length, actual.Length, $"Roots found: {string.Join(", ", actual)}");
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], actual[i], relativeTolerance * Math.Abs(expected[i]), $"Root {i + 1}");
        }
    }
}
