namespace CoolPropSharp.Numerics;

/// <summary>
/// The smoothest curve through given points: a cubic polynomial between each pair of neighbours, with continuous slope
/// and curvature, and without curvature at both ends.
/// </summary>
/// <remarks>
/// C. de Boor, A Practical Guide to Splines (2001), chapter IV. With only two points it is a straight line. Outside of
/// the points the first or last polynomial is continued, which is only safe very close to them.
/// </remarks>
internal sealed class NaturalCubicSpline
{
    private readonly double[] _x;
    private readonly double[] _y;

    /// <summary>The second derivative at each point.</summary>
    private readonly double[] _curvatures;

    /// <param name="x">At least two ascending values.</param>
    /// <param name="y">The value of the curve at each x.</param>
    public NaturalCubicSpline(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        if (x.Length < 2 || x.Length != y.Length)
        {
            throw new ArgumentException($"A spline needs at least two points, but got {x.Length} x and {y.Length} y.");
        }

        for (int i = 1; i < x.Length; i++)
        {
            if (!(x[i] > x[i - 1]))
            {
                throw new ArgumentException(
                    InvariantText.Of($"The x of a spline must ascend, but {x[i - 1]} is followed by {x[i]}."));
            }
        }

        _x = x.ToArray();
        _y = y.ToArray();
        _curvatures = CurvaturesOf(_x, _y);
    }

    /// <summary>Returns the spline through points of a function.</summary>
    public static NaturalCubicSpline Through(Func<double, double> function, double[] x) =>
        new(x, Array.ConvertAll(x, point => function(point)));

    /// <summary>The value of the curve at x.</summary>
    public double At(double x)
    {
        int i = SortedValues.IntervalOf(_x, x);
        double width = _x[i + 1] - _x[i];
        double right = (x - _x[i]) / width;
        double left = (_x[i + 1] - x) / width;
        double bend = (left * left * left - left) * _curvatures[i] + (right * right * right - right) * _curvatures[i + 1];
        return left * _y[i] + right * _y[i + 1] + bend * width * width / 6;
    }

    /// <summary>The slope dy/dx at each of the given points.</summary>
    public double[] Slopes()
    {
        var slopes = new double[_x.Length];
        for (int i = 0; i < _x.Length - 1; i++)
        {
            double width = _x[i + 1] - _x[i];
            slopes[i] = (_y[i + 1] - _y[i]) / width - width * (2 * _curvatures[i] + _curvatures[i + 1]) / 6;
        }

        double last = _x[^1] - _x[^2];
        slopes[^1] = (_y[^1] - _y[^2]) / last + last * (_curvatures[^2] + 2 * _curvatures[^1]) / 6;
        return slopes;
    }


    /// <summary>
    /// The slope must be continuous at each inner point. This gives one equation for each of them, in which only the
    /// curvatures of the point and its two neighbours occur. Such a system is solved by one pass forward and one back.
    /// </summary>
    private static double[] CurvaturesOf(double[] x, double[] y)
    {
        int last = x.Length - 1;
        var curvatures = new double[x.Length];

        // After the forward pass: curvature[i] = constant[i] - factor[i] * curvature[i + 1].
        var factors = new double[x.Length];
        var constants = new double[x.Length];
        for (int i = 1; i < last; i++)
        {
            double before = x[i] - x[i - 1];
            double after = x[i + 1] - x[i];
            double changeOfSlope = (y[i + 1] - y[i]) / after - (y[i] - y[i - 1]) / before;

            double diagonal = (before + after) / 3 - before / 6 * factors[i - 1];
            factors[i] = after / 6 / diagonal;
            constants[i] = (changeOfSlope - before / 6 * constants[i - 1]) / diagonal;
        }

        for (int i = last - 1; i > 0; i--)
        {
            curvatures[i] = constants[i] - factors[i] * curvatures[i + 1];
        }

        return curvatures;
    }
}
