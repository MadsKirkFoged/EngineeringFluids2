using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class LinearSystemTests
{
    [TestMethod]
    public void A_system_with_a_known_solution_is_solved()
    {
        double[,] matrix =
        {
            { 2, 1, -1 },
            { -3, -1, 2 },
            { -2, 1, 2 },
        };

        double[] solution = LinearSystem.Solve(matrix, [8, -11, -3]);

        AssertClose([2, 3, -1], solution, 1e-14);
    }

    [TestMethod]
    public void A_zero_or_tiny_pivot_is_avoided_by_exchanging_rows()
    {
        AssertClose([5, 3], LinearSystem.Solve(new double[,] { { 0, 1 }, { 1, 0 } }, [3, 5]), 0);
        AssertClose([1, 1], LinearSystem.Solve(new[,] { { 1e-20, 1 }, { 1, 1 } }, [1, 2]), 1e-15);
    }

    [TestMethod]
    public void The_arguments_stay_unchanged()
    {
        double[,] matrix = { { 1, 2 }, { 3, 4 } };
        double[] rightSide = [5, 6];

        LinearSystem.Solve(matrix, rightSide);

        CollectionAssert.AreEqual(new double[,] { { 1, 2 }, { 3, 4 } }, matrix);
        CollectionAssert.AreEqual(new double[] { 5, 6 }, rightSide);
    }

    [TestMethod]
    public void A_singular_matrix_is_an_error()
    {
        Assert.ThrowsException<SolutionNotFoundException>(
            () => LinearSystem.Solve(new double[,] { { 1, 2 }, { 2, 4 } }, [1, 2]));
        Assert.ThrowsException<SolutionNotFoundException>(
            () => LinearSystem.Solve(new[,] { { double.NaN } }, [1]));
    }

    [TestMethod]
    public void A_search_gets_nothing_for_a_singular_matrix_or_one_that_is_not_finite()
    {
        Assert.IsNull(LinearSystem.TrySolve(new double[,] { { 1, 2 }, { 2, 4 } }, [1, 2]));
        Assert.IsNull(LinearSystem.TrySolve(new double[,] { { 1, double.NaN }, { 2, 4 } }, [1, 2]));
        CollectionAssert.AreEqual(new[] { 1.0, 2.0 }, LinearSystem.TrySolve(new double[,] { { 1, 0 }, { 0, 1 } }, [1, 2]));
    }

    [TestMethod]
    public void A_matrix_of_the_wrong_size_is_an_error()
    {
        Assert.ThrowsException<ArgumentException>(() => LinearSystem.Solve(new double[2, 3], [1, 2]));
    }

    private static void AssertClose(double[] expected, double[] actual, double tolerance)
    {
        Assert.AreEqual(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], actual[i], tolerance, $"Unknown {i + 1}");
        }
    }
}
