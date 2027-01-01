namespace FluidFiles;

/// <summary>The sum of n·(1 - T/Tc)^t, which is a part of every ancillary equation.</summary>
/// <param name="Factors">The numbers n.</param>
/// <param name="Exponents">The numbers t.</param>
internal sealed record PowerSum(double[] Factors, double[] Exponents)
{
    /// <param name="theta">1 - T/Tc.</param>
    public double At(double theta) => Factors.Zip(Exponents, (n, t) => n * Math.Pow(theta, t)).Sum();
}

/// <summary>
/// Fits a sum of powers to points of the saturation curve. The exponents come from a list. One after the other, that exponent is added
/// which reduces the largest error most.
/// </summary>
internal static class AncillaryFit
{
    private const int NumberOfTerms = 6;

    /// <param name="points">Distance 1 - T/Tc and the wanted value of the sum.</param>
    /// <param name="weights">The size of a relative error of 1 in each value is the inverse of its weight.</param>
    /// <param name="first">Exponents that the sum always contains.</param>
    /// <param name="candidates">The other exponents to choose from.</param>
    public static PowerSum Fit(
        (double Theta, double Value)[] points, double[] weights, double[] first, IReadOnlyList<double> candidates)
    {
        List<double> exponents = [.. first];
        while (exponents.Count < NumberOfTerms)
        {
            exponents.Add(FindBest(points, weights, exponents, candidates));
        }

        // An early choice may not suit the later ones, so each is made again.
        for (int i = 0; i < 3 * NumberOfTerms; i++)
        {
            int index = i % NumberOfTerms;
            if (index >= first.Length)
            {
                exponents.RemoveAt(index);
                exponents.Insert(index, FindBest(points, weights, exponents, candidates));
            }
        }

        return Solve(points, weights, exponents);
    }

    private static double FindBest(
        (double Theta, double Value)[] points, double[] weights, List<double> exponents, IReadOnlyList<double> candidates) =>
        candidates.Except(exponents).MinBy(
            candidate => LargestError(points, weights, Solve(points, weights, [.. exponents, candidate])));

    private static double LargestError((double Theta, double Value)[] points, double[] weights, PowerSum sum) =>
        points.Zip(weights, (point, weight) => weight * Math.Abs(sum.At(point.Theta) - point.Value)).Max();

    /// <summary>The method of least squares. Its equations are nearly singular, which the many digits make up for.</summary>
    private static PowerSum Solve((double Theta, double Value)[] points, double[] weights, List<double> exponents)
    {
        int count = exponents.Count;
        var matrix = new DoubleDouble[count, count + 1];
        for (int i = 0; i < points.Length; i++)
        {
            double[] row = [.. exponents.Select(t => weights[i] * Math.Pow(points[i].Theta, t)), weights[i] * points[i].Value];
            for (int j = 0; j < count; j++)
            {
                for (int k = 0; k <= count; k++)
                {
                    matrix[j, k] += (DoubleDouble)row[j] * row[k];
                }
            }
        }

        return new PowerSum(SolveLinear(matrix), [.. exponents]);
    }

    /// <summary>Elimination without exchange of rows, which a symmetric positive matrix does not need.</summary>
    private static double[] SolveLinear(DoubleDouble[,] matrix)
    {
        int count = matrix.GetLength(0);
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                DoubleDouble factor = i == j ? 0 : matrix[j, i] / matrix[i, i];
                for (int k = i; k <= count; k++)
                {
                    matrix[j, k] -= factor * matrix[i, k];
                }
            }
        }

        return [.. Enumerable.Range(0, count).Select(i => (double)(matrix[i, count] / matrix[i, i]))];
    }
}
