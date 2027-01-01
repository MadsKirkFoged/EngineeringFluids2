namespace CoolPropSharp.Numerics;

/// <summary>
/// Eigenvalues and eigenvectors of a symmetric matrix, found with the method of Jacobi: rotations remove the elements beside
/// the diagonal one after the other until only the diagonal is left.
/// </summary>
/// <remarks>
/// W. H. Press et al., Numerical Recipes (2007), section 11.1. For the small matrices of a mixture this simple method is fast
/// enough, and small eigenvalues come out as exactly as large ones.
/// </remarks>
internal sealed class SymmetricEigensystem
{
    /// <summary>Six to ten rounds are usual, whatever the matrix is.</summary>
    private const int MaximumRounds = 50;

    private SymmetricEigensystem(double[] values, double[,] vectors)
    {
        Values = values;
        Vectors = vectors;
        Smallest = Array.IndexOf(values, values.Min());
    }

    /// <summary>The eigenvalues, in no particular order.</summary>
    public double[] Values { get; }

    /// <summary>
    /// The component i of the eigenvector that belongs to <see cref="Values"/>[k] at [i, k]. All have the length 1.
    /// </summary>
    public double[,] Vectors { get; }

    /// <summary>The index of the smallest eigenvalue.</summary>
    public int Smallest { get; }

    /// <summary>Returns one eigenvector.</summary>
    /// <param name="k">Its index in <see cref="Values"/>.</param>
    public double[] Vector(int k)
    {
        var vector = new double[Values.Length];
        for (int i = 0; i < vector.Length; i++)
        {
            vector[i] = Vectors[i, k];
        }

        return vector;
    }

    /// <param name="matrix">A symmetric matrix. It is not changed.</param>
    /// <exception cref="SolutionNotFoundException">The matrix holds a value that is not finite.</exception>
    public static SymmetricEigensystem Of(double[,] matrix)
    {
        if (matrix.Cast<double>().Any(element => !double.IsFinite(element)))
        {
            throw new SolutionNotFoundException("The eigenvalues of a matrix with values that are not finite do not exist.");
        }

        int size = matrix.GetLength(0);
        var a = (double[,])matrix.Clone();
        var vectors = new double[size, size];
        for (int i = 0; i < size; i++)
        {
            vectors[i, i] = 1;
        }

        for (int round = 0; round < MaximumRounds; round++)
        {
            bool isDiagonal = true;
            for (int p = 0; p < size; p++)
            {
                for (int q = p + 1; q < size; q++)
                {
                    if (!IsNegligible(a, p, q))
                    {
                        Rotate(a, vectors, p, q);
                        isDiagonal = false;
                    }
                }
            }

            if (isDiagonal)
            {
                double[] values = [.. Enumerable.Range(0, size).Select(i => a[i, i])];
                return new SymmetricEigensystem(values, vectors);
            }
        }

        throw new SolutionNotFoundException($"The eigenvalues of a matrix were not found within {MaximumRounds} rounds.");
    }

    private static bool IsNegligible(double[,] a, int p, int q)
    {
        const double Rounding = 1e-17;

        // Without products of two elements, which can be too large or too small for a double.
        return Math.Abs(a[p, q]) <= Rounding * Math.Sqrt(Math.Abs(a[p, p])) * Math.Sqrt(Math.Abs(a[q, q]));
    }

    /// <summary>Turns the axes p and q by the angle that makes the element [p, q] zero.</summary>
    private static void Rotate(double[,] a, double[,] vectors, int p, int q)
    {
        double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
        double tangent = (theta >= 0 ? 1 : -1) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
        double cosine = 1 / Math.Sqrt(tangent * tangent + 1);
        double sine = tangent * cosine;

        double change = tangent * a[p, q];
        a[p, p] -= change;
        a[q, q] += change;
        a[p, q] = a[q, p] = 0;
        for (int i = 0; i < a.GetLength(0); i++)
        {
            (vectors[i, p], vectors[i, q]) = Turn(vectors[i, p], vectors[i, q]);
            if (i != p && i != q)
            {
                (double first, double second) = Turn(a[i, p], a[i, q]);
                a[i, p] = a[p, i] = first;
                a[i, q] = a[q, i] = second;
            }
        }

        (double, double) Turn(double first, double second) =>
            (cosine * first - sine * second, sine * first + cosine * second);
    }
}
