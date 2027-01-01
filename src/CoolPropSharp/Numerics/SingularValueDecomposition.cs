using System.Numerics;

namespace CoolPropSharp.Numerics;

/// <summary>
/// Writes a matrix as a sum of simple ones: M[i, j] = sum over k of s[k] * u[k][i] * v[k][j], with the largest s first. The first
/// few terms are the best approximation of the matrix that so few terms can give.
/// </summary>
/// <remarks>
/// <para>
/// The method is that of Hestenes, called one-sided Jacobi rotation: G. H. Golub and C. F. Van Loan, Matrix Computations (2013),
/// section 8.6.3. Pairs of rows are turned within their plane until all rows are perpendicular to each other. The lengths of
/// the rows are then the singular values, and their directions the v.
/// </para>
/// <para>
/// It is simple, and small singular values come out as well as large ones. That matters for tables, whose singular values
/// span more than ten decades. The shorter way over the eigenvalues of M times its transpose would lose all below 1e-8.
/// </para>
/// </remarks>
internal sealed class SingularValueDecomposition
{
    /// <summary>Ten rounds are usual, whatever the matrix is.</summary>
    private const int MaximumRounds = 60;

    /// <summary>Distance from 1 to the next number.</summary>
    private const double Rounding = DoublePrecision.MachineEpsilon;

    /// <summary>
    /// Rows shorter than this, relative to the longest one, consist of rounding errors only. Each turn of a long row changes
    /// them, so they never come to rest.
    /// </summary>
    private const double Negligible = Rounding / 2;

    private SingularValueDecomposition(double[] values, double[][] columnVectors, double[][] rowVectors)
    {
        Values = values;
        ColumnVectors = columnVectors;
        RowVectors = rowVectors;
    }

    /// <summary>The singular values s in descending order. None is negative.</summary>
    public double[] Values { get; }

    /// <summary>
    /// The vectors u. Each has the length 1 and one element per row of the matrix.
    /// </summary>
    public double[][] ColumnVectors { get; }

    /// <summary>
    /// The vectors v. Each has one element per column of the matrix and the length 1, or 0 if it belongs to a singular value 0.
    /// </summary>
    public double[][] RowVectors { get; }

    /// <param name="rows">The rows of the matrix. They are not changed.</param>
    /// <exception cref="SolutionNotFoundException">
    /// The matrix holds a value that is not finite, or the rows do not become perpendicular.
    /// </exception>
    public static SingularValueDecomposition Of(double[][] rows)
    {
        if (rows.Any(row => row.Any(element => !double.IsFinite(element))))
        {
            throw new SolutionNotFoundException("A matrix with values that are not finite cannot be decomposed.");
        }

        if (rows.Length <= rows[0].Length)
        {
            return OfWide(Array.ConvertAll(rows, row => (double[])row.Clone()));
        }

        // More rows than there are dimensions cannot all be perpendicular, so the matrix is turned on its side.
        SingularValueDecomposition transposed = OfWide(Transpose(rows));
        return new SingularValueDecomposition(transposed.Values, transposed.RowVectors, transposed.ColumnVectors);
    }

    /// <param name="rows">A matrix with at least as many columns as rows. It is overwritten.</param>
    private static SingularValueDecomposition OfWide(double[][] rows)
    {
        TurnedRow[] turned = [.. rows.Select((row, index) => new TurnedRow(row, UnitVector(rows.Length, index)))];
        for (int round = 0; round < MaximumRounds; round++)
        {
            Array.Sort(turned, (a, b) => b.SquaredLength.CompareTo(a.SquaredLength));
            if (!TurnAllPairs(turned))
            {
                return CollectVectors(turned);
            }
        }

        throw new SolutionNotFoundException(
            $"The decomposition of a matrix with {rows.Length} x {rows[0].Length} elements did not come to an end.");
    }

    /// <summary>Returns false when all rows were perpendicular already.</summary>
    private static bool TurnAllPairs(TurnedRow[] rows)
    {
        double negligible = rows[0].SquaredLength * Negligible * Negligible;

        // The rounding errors of the product of two rows grow with the square root of the number of elements.
        double perpendicular = Rounding * Math.Sqrt(rows[0].Values.Length);
        bool hasTurned = false;
        for (int p = 0; p < rows.Length; p++)
        {
            for (int q = p + 1; q < rows.Length; q++)
            {
                if (rows[p].SquaredLength > negligible && rows[q].SquaredLength > negligible)
                {
                    hasTurned |= TurnedRow.MakePerpendicular(rows[p], rows[q], perpendicular);
                }
            }
        }

        return hasTurned;
    }

    private static SingularValueDecomposition CollectVectors(TurnedRow[] rows)
    {
        double[] lengths = [.. rows.Select(row => Math.Sqrt(row.SquaredLength))];
        double[][] directions =
        [
            .. rows.Select((row, k) => Array.ConvertAll(row.Values, value => lengths[k] > 0 ? value / lengths[k] : 0)),
        ];
        return new SingularValueDecomposition(lengths, [.. rows.Select(row => row.Origin)], directions);
    }

    private static double[] UnitVector(int size, int index)
    {
        var vector = new double[size];
        vector[index] = 1;
        return vector;
    }

    private static double[][] Transpose(double[][] rows) =>
        [.. Enumerable.Range(0, rows[0].Length).Select(j => Array.ConvertAll(rows, row => row[j]))];


    /// <summary>A row of the matrix on its way to become perpendicular to all others.</summary>
    private sealed class TurnedRow(double[] values, double[] origin)
    {
        public double[] Values { get; } = values;

        /// <summary>How the row is composed of the rows of the original matrix.</summary>
        public double[] Origin { get; } = origin;

        public double SquaredLength { get; private set; } = Product(values, values);

        /// <summary>
        /// Turns two rows within their plane so that they become perpendicular. Returns false when they are already.
        /// </summary>
        /// <param name="a">The longer row.</param>
        /// <param name="b">The shorter row.</param>
        /// <param name="tolerance">The cosine of the angle between two rows that count as perpendicular.</param>
        public static bool MakePerpendicular(TurnedRow a, TurnedRow b, double tolerance)
        {
            double product = Product(a.Values, b.Values);
            if (Math.Abs(product) <= tolerance * Math.Sqrt(a.SquaredLength * b.SquaredLength))
            {
                return false;
            }

            // Of the two possible angles the smaller one is taken, which makes the rounds converge.
            double cotangentOfDouble = (b.SquaredLength - a.SquaredLength) / (2 * product);
            double tangent = (cotangentOfDouble >= 0 ? 1 : -1)
                / (Math.Abs(cotangentOfDouble) + Math.Sqrt(1 + cotangentOfDouble * cotangentOfDouble));
            double cosine = 1 / Math.Sqrt(1 + tangent * tangent);
            double sine = tangent * cosine;

            (a.SquaredLength, b.SquaredLength) = Turn(a.Values, b.Values, cosine, sine);
            Turn(a.Origin, b.Origin, cosine, sine);
            return true;
        }

        /// <summary>Turns two vectors within their plane and returns the squares of their new lengths.</summary>
        private static (double A, double B) Turn(double[] a, double[] b, double cosine, double sine)
        {
            Vector<double> squaresOfA = Vector<double>.Zero;
            Vector<double> squaresOfB = Vector<double>.Zero;
            int i = 0;
            for (; i <= a.Length - Vector<double>.Count; i += Vector<double>.Count)
            {
                var first = new Vector<double>(a, i);
                var second = new Vector<double>(b, i);
                Vector<double> turnedA = first * cosine - second * sine;
                Vector<double> turnedB = first * sine + second * cosine;
                turnedA.CopyTo(a, i);
                turnedB.CopyTo(b, i);
                squaresOfA += turnedA * turnedA;
                squaresOfB += turnedB * turnedB;
            }

            (double sumA, double sumB) = (Vector.Sum(squaresOfA), Vector.Sum(squaresOfB));
            for (; i < a.Length; i++)
            {
                (a[i], b[i]) = (a[i] * cosine - b[i] * sine, a[i] * sine + b[i] * cosine);
                sumA += a[i] * a[i];
                sumB += b[i] * b[i];
            }

            return (sumA, sumB);
        }

        private static double Product(double[] a, double[] b)
        {
            Vector<double> sums = Vector<double>.Zero;
            int i = 0;
            for (; i <= a.Length - Vector<double>.Count; i += Vector<double>.Count)
            {
                sums += new Vector<double>(a, i) * new Vector<double>(b, i);
            }

            double sum = Vector.Sum(sums);
            for (; i < a.Length; i++)
            {
                sum += a[i] * b[i];
            }

            return sum;
        }
    }
}
