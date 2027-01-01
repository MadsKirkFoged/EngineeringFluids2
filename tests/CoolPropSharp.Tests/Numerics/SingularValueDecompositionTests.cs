using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class SingularValueDecompositionTests
{
    [TestMethod]
    public void The_singular_values_of_a_small_matrix_are_those_found_on_paper()
    {
        // M times its transpose is {{25, 20}, {20, 25}} with the eigenvalues 45 and 5.
        SingularValueDecomposition result = SingularValueDecomposition.Of([[3, 4], [0, 5]]);

        Assert.AreEqual(Math.Sqrt(45), result.Values[0], 1e-14);
        Assert.AreEqual(Math.Sqrt(5), result.Values[1], 1e-14);
    }

    [TestMethod]
    [DataRow(12, 31, DisplayName = "more columns than rows")]
    [DataRow(31, 12, DisplayName = "more rows than columns")]
    [DataRow(17, 17, DisplayName = "square")]
    [DataRow(1, 5, DisplayName = "one row")]
    public void All_terms_together_give_back_the_matrix(int rowCount, int columnCount)
    {
        var random = new Random(41);
        double[][] rows = Matrix(rowCount, columnCount, (_, _) => random.NextDouble() - 0.5);

        SingularValueDecomposition result = SingularValueDecomposition.Of(rows);

        Assert.AreEqual(Math.Min(rowCount, columnCount), result.Values.Length);
        AssertArePerpendicularUnitVectors(result.ColumnVectors);
        AssertArePerpendicularUnitVectors(result.RowVectors);
        AssertAreClose(rows, Sum(result, result.Values.Length), 1e-14);
    }

    [TestMethod]
    public void Singular_values_over_many_decades_are_all_found()
    {
        // The terms are products of cosines of different frequencies, which are perpendicular to each other on this grid.
        const int Size = 24;
        double Wave(int k, int i) => Math.Sqrt(2.0 / Size) * Math.Cos(Math.PI * (k + 1) * (i + 0.5) / Size);
        double[] expected = [.. Enumerable.Range(0, 13).Select(k => Math.Pow(10, -k))];
        double[][] rows = Matrix(
            Size, Size, (i, j) => expected.Select((value, k) => value * Wave(k, i) * Wave(12 - k, j)).Sum());

        SingularValueDecomposition result = SingularValueDecomposition.Of(rows);

        for (int k = 0; k < expected.Length; k++)
        {
            Assert.AreEqual(expected[k], result.Values[k], 1e-15);
        }
    }

    [TestMethod]
    public void The_first_terms_leave_an_error_as_large_as_the_first_neglected_singular_value()
    {
        double[][] rows = Matrix(20, 30, (i, j) => 1 / (1 + i + 0.7 * j));

        SingularValueDecomposition result = SingularValueDecomposition.Of(rows);

        // By the theorem of Eckart and Young. No element of a matrix is larger than its largest singular value.
        AssertAreClose(rows, Sum(result, 5), result.Values[5]);
        Assert.IsTrue(result.Values[5] < 1e-3 * result.Values[0]);
    }

    [TestMethod]
    public void A_matrix_with_equal_rows_has_a_single_term()
    {
        double[][] rows = Matrix(3, 4, (_, j) => j + 1);

        SingularValueDecomposition result = SingularValueDecomposition.Of(rows);

        Assert.AreEqual(Math.Sqrt(90), result.Values[0], 1e-14);
        Assert.AreEqual(0, result.Values[1], 1e-15);
        AssertAreClose(rows, Sum(result, 1), 1e-14);
    }

    [TestMethod]
    public void The_matrix_is_not_changed()
    {
        double[][] rows = [[1, 2, 3], [4, 5, 7]];

        SingularValueDecomposition.Of(rows);

        CollectionAssert.AreEqual(new double[] { 1, 2, 3 }, rows[0]);
        CollectionAssert.AreEqual(new double[] { 4, 5, 7 }, rows[1]);
    }

    [TestMethod]
    public void A_matrix_with_a_value_that_is_not_finite_is_refused()
    {
        Assert.ThrowsException<SolutionNotFoundException>(
            () => SingularValueDecomposition.Of([[1, double.NaN], [2, 3]]));
    }

    private static double[][] Matrix(int rowCount, int columnCount, Func<int, int, double> element) =>
    [
        .. Enumerable.Range(0, rowCount).Select(
            i => Enumerable.Range(0, columnCount).Select(j => element(i, j)).ToArray()),
    ];

    private static double[][] Sum(SingularValueDecomposition terms, int count) => Matrix(
        terms.ColumnVectors[0].Length,
        terms.RowVectors[0].Length,
        (i, j) => Enumerable.Range(0, count)
            .Sum(k => terms.Values[k] * terms.ColumnVectors[k][i] * terms.RowVectors[k][j]));

    private static void AssertAreClose(double[][] expected, double[][] actual, double tolerance)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            for (int j = 0; j < expected[i].Length; j++)
            {
                Assert.AreEqual(expected[i][j], actual[i][j], tolerance, $"[{i}, {j}]");
            }
        }
    }

    private static void AssertArePerpendicularUnitVectors(double[][] vectors)
    {
        for (int k = 0; k < vectors.Length; k++)
        {
            for (int l = 0; l <= k; l++)
            {
                double product = vectors[k].Zip(vectors[l], (a, b) => a * b).Sum();
                Assert.AreEqual(k == l ? 1 : 0, product, 1e-14, $"{k} and {l}");
            }
        }
    }
}
