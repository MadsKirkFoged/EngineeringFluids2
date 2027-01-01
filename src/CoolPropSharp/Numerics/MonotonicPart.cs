namespace CoolPropSharp.Numerics;

/// <summary>A part of a <see cref="ChebyshevSeries"/> that only rises or only falls, for the search of an x that belongs to a y.</summary>
internal sealed class MonotonicPart
{
    private readonly ChebyshevSeries _series;
    private readonly ChebyshevSeries _slope;

    /// <summary>
    /// Whether y is positive on the whole part. Then the start of the search is estimated over ln(y), because the temperature is a
    /// smooth function of the logarithm of the saturation pressure.
    /// </summary>
    private readonly bool _isLogarithmic;

    private readonly InverseEstimate _estimate;

    /// <param name="series">The series.</param>
    /// <param name="slope">Its derivative.</param>
    /// <param name="left">Where the part starts.</param>
    /// <param name="right">Where it ends.</param>
    public MonotonicPart(ChebyshevSeries series, ChebyshevSeries slope, CurvePoint left, CurvePoint right)
    {
        _series = series;
        _slope = slope;
        Left = left;
        Right = right;
        _isLogarithmic = left.Y > 0 && right.Y > 0;
        _estimate = new InverseEstimate(
            left with { Y = Scale(left.Y) }, ScaledSlopeAt(left), right with { Y = Scale(right.Y) }, ScaledSlopeAt(right));

        // The slope of the logarithm is that of y, divided by y.
        double ScaledSlopeAt(CurvePoint end) => slope.At(end.X) / (_isLogarithmic ? end.Y : 1);
    }

    public CurvePoint Left { get; }

    public CurvePoint Right { get; }

    /// <summary>Whether y lies between the ends of the part.</summary>
    public bool Passes(double y) => (Left.Y < y) != (Right.Y < y);

    /// <summary>
    /// The x at which this part has the value y. Newton's method is many times faster than a search without the slope. It fails
    /// close to an extremum, where the slope vanishes.
    /// </summary>
    public double RootAt(double y)
    {
        const int MaximumSteps = 10;
        const double Rounding = 1e-15;
        const double NegligibleStep = 1e-17; // As a fraction of x. This is far below rounding.

        // The rounding errors of a series with a dozen summands can keep the last steps this large, as a fraction of x. Where
        // the curve is very steep or bent, steps also stop shrinking far away from the root. They are much larger.
        const double LargestStepByRounding = 100 * Rounding;

        double x = Math.Clamp(_estimate.At(Scale(y)), Left.X, Right.X);
        double lastSize = double.PositiveInfinity;
        for (int i = 0; i < MaximumSteps; i++)
        {
            double step = (y - _series.At(x)) / _slope.At(x);
            x += step;
            if (!(x >= Left.X && x <= Right.X))
            {
                break;
            }

            // Until only rounding is left, step = c·lastStep². So two steps show c, and the next one will be
            // c·step² = step·(step / lastStep)². It need not be taken if it is negligible.
            double size = Math.Abs(step);
            double nextSize = size * (size / lastSize) * (size / lastSize);
            bool isOnlyRounding = size <= LargestStepByRounding * Math.Abs(x) && size >= lastSize;
            if (size <= Rounding * Math.Abs(x) || isOnlyRounding || (i > 0 && nextSize <= NegligibleStep * Math.Abs(x)))
            {
                return x;
            }

            lastSize = size;
        }

        // The part starts with the last value of the series before it, which differs from the first one of this series in the last
        // digits. If y lies between these two, only the known values of the ends have different signs.
        return BracketedRoot.Brent(
            position => _series.At(position) - y,
            Left with { Y = Left.Y - y },
            Right with { Y = Right.Y - y }).Root;
    }

    private double Scale(double y) => _isLogarithmic ? Math.Log(y) : y;
}
