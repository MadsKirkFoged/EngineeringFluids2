using CoolPropSharp.Numerics;

namespace CoolPropSharp.Tables.Grids;

/// <summary>Interpolates in a column of numbers with the polynomial of third degree through four neighbours (Lagrange).</summary>
internal static class FourPointInterpolation
{
    private const int PointCount = 4;

    /// <summary>
    /// Returns the index of the first of the four points that are used for a value. Three are below it and one above, except
    /// near the ends. Two on each side would be a little better, but these are the numbers of the original.
    /// </summary>
    /// <param name="x">Ascending numbers.</param>
    /// <param name="value">A number between the first and the last one.</param>
    public static int FirstPointFor(double[] x, double value) =>
        Math.Clamp(SortedValues.IntervalOf(x, value) - 2, 0, x.Length - PointCount);

    /// <summary>Returns y at a value of x.</summary>
    public static double Value(double[] x, double[] y, int first, double at)
    {
        double sum = 0;
        for (int i = first; i < first + PointCount; i++)
        {
            double weight = 1;
            for (int j = first; j < first + PointCount; j++)
            {
                weight *= i == j ? 1 : (at - x[j]) / (x[i] - x[j]);
            }

            sum += weight * y[i];
        }

        return sum;
    }

    /// <summary>Returns dy/dx at a value of x.</summary>
    public static double Slope(double[] x, double[] y, int first, double at)
    {
        double sum = 0;
        for (int i = first; i < first + PointCount; i++)
        {
            for (int varied = first; varied < first + PointCount; varied++)
            {
                sum += varied == i ? 0 : SlopeOfWeight(i, varied) * y[i];
            }
        }

        return sum;

        // The weight of a point is a product of three factors. This is the term of its derivative in which one of them is
        // derived.
        double SlopeOfWeight(int i, int varied)
        {
            double slope = 1 / (x[i] - x[varied]);
            for (int j = first; j < first + PointCount; j++)
            {
                slope *= j == i || j == varied ? 1 : (at - x[j]) / (x[i] - x[j]);
            }

            return slope;
        }
    }
}
