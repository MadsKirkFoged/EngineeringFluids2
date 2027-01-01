using CoolPropSharp.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Numerics;

[TestClass]
public sealed class SymmetricEigensystemTests
{
    [TestMethod]
    public void The_eigenvalues_of_a_small_matrix_are_those_found_on_paper()
    {
        SymmetricEigensystem system = SymmetricEigensystem.Of(new double[,] { { 2, 1 }, { 1, 2 } });

        double[] axis = system.Vector(system.Smallest);
        Assert.AreEqual(1, system.Values.Min(), 1e-15);
        Assert.AreEqual(3, system.Values.Max(), 1e-15);
        Assert.AreEqual(-axis[0], axis[1], 1e-15);
    }

    [TestMethod]
    public void Eigenvectors_and_eigenvalues_give_back_the_matrix()
    {
        const int Size = 6;
        var random = new Random(1);
        var matrix = new double[Size, Size];
        for (int i = 0; i < Size; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                matrix[i, j] = matrix[j, i] = random.NextDouble() - 0.5;
            }
        }

        SymmetricEigensystem system = SymmetricEigensystem.Of(matrix);

        for (int i = 0; i < Size; i++)
        {
            for (int j = 0; j < Size; j++)
            {
                double element = Enumerable.Range(0, Size)
                    .Sum(k => system.Vectors[i, k] * system.Values[k] * system.Vectors[j, k]);
                Assert.AreEqual(matrix[i, j], element, 1e-14);
            }
        }
    }

    [TestMethod]
    public void A_matrix_with_a_value_that_is_not_finite_is_refused()
    {
        Assert.ThrowsException<SolutionNotFoundException>(
            () => SymmetricEigensystem.Of(new double[,] { { 1, double.NaN }, { double.NaN, 1 } }));
    }

    /// <summary>The products of two of these elements are too large or too small for a double.</summary>
    [TestMethod]
    [DataRow(1e200)]
    [DataRow(1e-200)]
    public void The_size_of_the_elements_does_not_matter(double scale)
    {
        // The eigenvalues of {{2, 1, 0}, {1, 2, 1}, {0, 1, 2}} are 2 - sqrt(2), 2 and 2 + sqrt(2).
        double[,] matrix = { { 2 * scale, scale, 0 }, { scale, 2 * scale, scale }, { 0, scale, 2 * scale } };

        double[] values = [.. SymmetricEigensystem.Of(matrix).Values.Order()];

        Assert.AreEqual(2 - Math.Sqrt(2), values[0] / scale, 1e-14);
        Assert.AreEqual(2, values[1] / scale, 1e-14);
        Assert.AreEqual(2 + Math.Sqrt(2), values[2] / scale, 1e-14);
    }
}
