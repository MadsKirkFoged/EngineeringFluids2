using System.Collections.Immutable;

namespace CoolPropSharp.HighPressureWater;

/// <summary>
/// The B-splines of degree 5 on a list of knots: bell-shaped functions, each of which is a polynomial between two
/// knots and zero beyond the sixth interval. A curve is a weighted sum of them.
/// </summary>
/// <remarks>
/// C. de Boor, A Practical Guide to Splines (1978), chapter X. Functions of one degree are combinations of two
/// neighbours of the degree below, and so are their derivatives.
/// </remarks>
/// <param name="knots">In rising order. The first and the last knot are repeated six times.</param>
internal sealed class SplineBasis(ImmutableArray<double> knots)
{
    private const int Degree = 5;

    /// <summary>The number of functions that differ from zero at a point.</summary>
    public const int Count = Degree + 1;

    /// <summary>Returns the functions that differ from zero at a point, with their derivatives.</summary>
    /// <param name="x">Must lie between the first and the last knot.</param>
    public SplineFunctions At(double x)
    {
        int interval = IntervalAt(x);
        double[] functions = [1]; // The only function of degree 0.
        for (int degree = 1; degree <= Degree - 2; degree++)
        {
            functions = Raise(functions, degree, interval, x);
        }

        double[] third = functions;
        double[] fourth = Raise(third, Degree - 1, interval, x);
        double[] slopesOfFourth = Differentiate(third, Degree - 1, interval);
        return new SplineFunctions(
            interval - Degree,
            Raise(fourth, Degree, interval, x),
            Differentiate(fourth, Degree, interval),
            Differentiate(slopesOfFourth, Degree, interval));
    }

    /// <summary>
    /// Returns the index of the last knot that is not larger than x. The last knot belongs to the interval before it.
    /// </summary>
    private int IntervalAt(double x)
    {
        int interval = Degree;
        while (interval < knots.Length - Count - 1 && x >= knots[interval + 1])
        {
            interval++;
        }

        return interval;
    }

    /// <summary>Returns the functions of a degree from those of the degree below.</summary>
    /// <param name="lower">The functions of the degree below that differ from zero, in order.</param>
    /// <param name="degree">The degree of the result.</param>
    /// <param name="interval">The interval that contains x.</param>
    /// <param name="x">The point.</param>
    private double[] Raise(double[] lower, int degree, int interval, double x)
    {
        // Between knots i and i + degree the left neighbour is blended in, and the right one is blended out.
        var raised = new double[degree + 1];
        for (int k = 0; k < lower.Length; k++)
        {
            double left = knots[interval - degree + 1 + k];
            double right = knots[interval + 1 + k];
            double share = (x - left) / (right - left);
            raised[k] += (1 - share) * lower[k];
            raised[k + 1] += share * lower[k];
        }

        return raised;
    }

    /// <summary>
    /// Returns the derivatives of the functions of a degree, from the functions of the degree below. Given the
    /// derivatives of the degree below, it returns the next higher derivatives.
    /// </summary>
    private double[] Differentiate(double[] lower, int degree, int interval)
    {
        var slopes = new double[degree + 1];
        for (int k = 0; k < lower.Length; k++)
        {
            double left = knots[interval - degree + 1 + k];
            double right = knots[interval + 1 + k];
            double slope = degree / (right - left) * lower[k];
            slopes[k] -= slope;
            slopes[k + 1] += slope;
        }

        return slopes;
    }
}

/// <summary>The B-splines that differ from zero at a point.</summary>
/// <param name="First">Index of the first of them.</param>
/// <param name="Values">Their values.</param>
/// <param name="Slopes">Their first derivatives.</param>
/// <param name="Curvatures">Their second derivatives.</param>
internal sealed record SplineFunctions(int First, double[] Values, double[] Slopes, double[] Curvatures);
