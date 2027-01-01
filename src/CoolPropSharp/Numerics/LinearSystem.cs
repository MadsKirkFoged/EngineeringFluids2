namespace CoolPropSharp.Numerics;

/// <summary>Solves small systems of linear equations.</summary>
internal static class LinearSystem
{
    /// <summary>
    /// Solves matrix * x = rightSide by Gaussian elimination, each time with the largest available pivot of the
    /// column. The arguments are not changed.
    /// </summary>
    /// <param name="matrix">Square matrix; the first index is the row.</param>
    /// <param name="rightSide">One value for each row.</param>
    /// <exception cref="SolutionNotFoundException">
    /// The matrix is singular, or it holds a value that is not finite.
    /// </exception>
    public static double[] Solve(double[,] matrix, ReadOnlySpan<double> rightSide) => TrySolve(matrix, rightSide)
        ?? throw new SolutionNotFoundException($"The system of {rightSide.Length} linear equations is singular.");

    /// <summary>
    /// The same for a search, in which a system without a solution is nothing unusual: returns null if the matrix is singular,
    /// or if it holds a value that is not finite.
    /// </summary>
    /// <inheritdoc cref="Solve"/>
    public static double[]? TrySolve(double[,] matrix, ReadOnlySpan<double> rightSide)
    {
        int size = rightSide.Length;
        if (matrix.GetLength(0) != size || matrix.GetLength(1) != size)
        {
            throw new ArgumentException(
                $"A {matrix.GetLength(0)} x {matrix.GetLength(1)} matrix does not fit {size} right-hand sides.");
        }

        var rows = (double[,])matrix.Clone();
        double[] solution = rightSide.ToArray();
        for (int column = 0; column < size; column++)
        {
            if (!TryMoveLargestPivotUp(rows, solution, column))
            {
                return null;
            }

            EliminateBelow(rows, solution, column);
        }

        SubstituteBack(rows, solution);
        return solution;
    }

    /// <summary>Returns false if there is no pivot, which means that the matrix is singular.</summary>
    private static bool TryMoveLargestPivotUp(double[,] rows, double[] rightSide, int column)
    {
        int pivotRow = column;
        for (int row = column + 1; row < rightSide.Length; row++)
        {
            if (Math.Abs(rows[row, column]) > Math.Abs(rows[pivotRow, column]))
            {
                pivotRow = row;
            }
        }

        double pivot = rows[pivotRow, column];
        if (pivot == 0 || !double.IsFinite(pivot))
        {
            return false;
        }

        for (int i = column; i < rightSide.Length; i++)
        {
            (rows[column, i], rows[pivotRow, i]) = (rows[pivotRow, i], rows[column, i]);
        }

        (rightSide[column], rightSide[pivotRow]) = (rightSide[pivotRow], rightSide[column]);
        return true;
    }

    private static void EliminateBelow(double[,] rows, double[] rightSide, int column)
    {
        for (int row = column + 1; row < rightSide.Length; row++)
        {
            double factor = rows[row, column] / rows[column, column];
            for (int i = column; i < rightSide.Length; i++)
            {
                rows[row, i] -= factor * rows[column, i];
            }

            rightSide[row] -= factor * rightSide[column];
        }
    }

    /// <summary>Turns the right-hand side into the solution, from the last unknown to the first.</summary>
    private static void SubstituteBack(double[,] rows, double[] rightSide)
    {
        for (int row = rightSide.Length - 1; row >= 0; row--)
        {
            for (int i = row + 1; i < rightSide.Length; i++)
            {
                rightSide[row] -= rows[row, i] * rightSide[i];
            }

            rightSide[row] /= rows[row, row];
        }
    }
}
