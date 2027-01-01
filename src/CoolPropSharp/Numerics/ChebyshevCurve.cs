namespace CoolPropSharp.Numerics;

/// <summary>
/// A continuous function given by <see cref="ChebyshevSeries"/> on adjoining intervals, with fast evaluation and a
/// search for every x that belongs to a given y.
/// </summary>
/// <remarks>An x outside the range extrapolates the first or last piece, which is only safe very close to it.</remarks>
internal sealed class ChebyshevCurve
{
    /// <summary>
    /// A y value beyond the end or beyond an extremum by no more than this fraction still counts as lying on the
    /// curve. It covers the rounding of a value that was calculated from the curve and converted to other units.
    /// </summary>
    private const double RoundingAllowance = 1e-14;

    private readonly ChebyshevSeries[] _pieces;
    private readonly double[] _upperEnds;

    /// <summary>
    /// The parts of the curve that only rise or only fall, in ascending order. Found on first use, because many curves
    /// are evaluated but never inverted.
    /// </summary>
    private readonly Lazy<MonotonicPart[]> _monotonicParts;

    /// <summary>The y values where each part ends, if all of them rise, or null.</summary>
    private readonly Lazy<double[]?> _risingEnds;

    /// <param name="pieces">The pieces in ascending order. Each starts exactly where the one before ends.</param>
    public ChebyshevCurve(IEnumerable<ChebyshevSeries> pieces)
    {
        _pieces = pieces.ToArray();
        if (_pieces.Length == 0)
        {
            throw new ArgumentException("A curve needs at least one piece.", nameof(pieces));
        }

        for (int i = 1; i < _pieces.Length; i++)
        {
            if (_pieces[i].Lower != _pieces[i - 1].Upper)
            {
                throw new ArgumentException(
                    InvariantText.Of($"Piece {i + 1} starts at {_pieces[i].Lower}, but the one before ends at "
                        + $"{_pieces[i - 1].Upper}."),
                    nameof(pieces));
            }
        }

        _upperEnds = _pieces.Select(piece => piece.Upper).ToArray();
        _monotonicParts = new Lazy<MonotonicPart[]>(DivideAtExtrema);
        _risingEnds = new Lazy<double[]?>(() => _monotonicParts.Value.All(part => part.Right.Y > part.Left.Y)
            ? [.. _monotonicParts.Value.Select(part => part.Right.Y)]
            : null);
    }

    public double Lower => _pieces[0].Lower;

    public double Upper => _pieces[^1].Upper;

    public IReadOnlyList<ChebyshevSeries> Pieces => _pieces;

    /// <summary>
    /// Approximates a smooth function. An interval is halved until the last coefficients of its series are negligible.
    /// </summary>
    /// <param name="function">The function to approximate.</param>
    /// <param name="lower">Start of the range.</param>
    /// <param name="upper">End of the range.</param>
    /// <param name="degree">Degree of every piece, at least 5.</param>
    /// <param name="tolerance">
    /// Accepted size of the last three coefficients relative to the first three. This is close to the relative error
    /// of the result, but not a guaranteed bound.
    /// </param>
    /// <exception cref="SolutionNotFoundException">The function is not smooth enough for this tolerance.</exception>
    public static ChebyshevCurve Fit(
        Func<double, double> function, double lower, double upper, int degree, double tolerance)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(degree, 5);
        return Fit((from, to) => ChebyshevSeries.Interpolate(function, from, to, degree), lower, upper, tolerance);
    }

    /// <summary>The same for a function whose series are calculated in another way than from its values.</summary>
    /// <param name="seriesOn">
    /// Returns the series between two values of x, always with the same degree, which is at least 5.
    /// </param>
    /// <param name="lower">Start of the range.</param>
    /// <param name="upper">End of the range.</param>
    /// <param name="tolerance">As for the other method.</param>
    /// <exception cref="SolutionNotFoundException">The function is not smooth enough for this tolerance.</exception>
    public static ChebyshevCurve Fit(
        Func<double, double, ChebyshevSeries> seriesOn, double lower, double upper, double tolerance)
    {
        const int MaximumHalvings = 26;
        var pieces = new List<ChebyshevSeries>();
        AddPieces(lower, upper, MaximumHalvings);
        return new ChebyshevCurve(pieces);

        void AddPieces(double from, double to, int halvingsLeft)
        {
            ChebyshevSeries piece = seriesOn(from, to);
            if (Norm(piece.Coefficients[^3..]) <= tolerance * Norm(piece.Coefficients[..3]))
            {
                pieces.Add(piece);
                return;
            }

            if (halvingsLeft == 0)
            {
                throw new SolutionNotFoundException(
                    $"No Chebyshev series of degree {piece.Degree} represents the function near {from} "
                    + $"with a relative error of {tolerance}.");
            }

            double middle = from + ((to - from) / 2);
            AddPieces(from, middle, halvingsLeft - 1);
            AddPieces(middle, to, halvingsLeft - 1);
        }
    }

    /// <summary>
    /// Approximates a function g(x, y) along this curve, piece by piece with the same intervals and degrees.
    /// </summary>
    public ChebyshevCurve Transform(Func<double, double, double> function) =>
        new(_pieces.Select(piece =>
            ChebyshevSeries.Interpolate(x => function(x, piece.At(x)), piece.Lower, piece.Upper, piece.Degree)));

    /// <summary>The value of the curve at x.</summary>
    public double At(double x) => _pieces[IndexOf(x)].At(x);

    /// <summary>The piece that x belongs to. One at a joint belongs to the lower one.</summary>
    private int IndexOf(double x)
    {
        int index = Array.BinarySearch(_upperEnds, x);

        // A negative result is the complement of the position of the next larger end.
        return index >= 0 ? index : Math.Min(~index, _pieces.Length - 1);
    }

    /// <summary>
    /// Every x within the range where the curve has the value y, in ascending order. Empty when there is none.
    /// </summary>
    public IReadOnlyList<double> FindAll(double y)
    {
        MonotonicPart[] parts = _monotonicParts.Value;
        var results = new List<double>();
        if (IsAtEnd(parts[0].Left, y))
        {
            results.Add(Lower);
        }

        for (int i = 0; i < parts.Length; i++)
        {
            if (FindIn(parts, i, y) is { } x)
            {
                results.Add(x);
            }
        }

        return results.Count > 0 ? results : FindJustBeyondAnExtremum(y) is { } extremum ? [extremum] : [];
    }

    /// <summary>
    /// The highest x that <see cref="FindAll"/> would return, or null when there is none. This is faster, above all if the curve
    /// rises everywhere: then bisection finds the right part.
    /// </summary>
    public double? FindHighest(double y)
    {
        MonotonicPart[] parts = _monotonicParts.Value;
        (CurvePoint start, CurvePoint end) = (parts[0].Left, parts[^1].Right);
        if (_risingEnds.Value is { } ends && y > start.Y && y < end.Y && !IsAtEnd(start, y) && !IsAtEnd(end, y))
        {
            int index = Array.BinarySearch(ends, y);
            return index >= 0 ? parts[index].Right.X : parts[~index].RootAt(y);
        }

        for (int i = parts.Length - 1; i >= 0; i--)
        {
            if (FindIn(parts, i, y) is { } x)
            {
                return x;
            }
        }

        return IsAtEnd(start, y) ? Lower : FindJustBeyondAnExtremum(y);
    }

    /// <summary>
    /// The x that belongs to y in one part, or null when there is none. A solution at the joint of two parts counts for the lower
    /// one, and the start of the curve for none.
    /// </summary>
    private static double? FindIn(MonotonicPart[] parts, int index, double y)
    {
        MonotonicPart part = parts[index];
        bool isLast = index == parts.Length - 1;
        if (isLast ? IsAtEnd(part.Right, y) : part.Right.Y == y)
        {
            return part.Right.X;
        }

        bool startsAtSolution = index == 0 ? IsAtEnd(part.Left, y) : part.Left.Y == y;
        return !startsAtSolution && part.Passes(y) ? part.RootAt(y) : null;
    }

    /// <summary>
    /// Whether an end of the curve has the value y. Rounding may move a value just beyond it, where no change of sign would show
    /// it.
    /// </summary>
    private static bool IsAtEnd(CurvePoint end, double y) => end.Y == y || IsSameButRounded(end.Y, y);

    private double? FindJustBeyondAnExtremum(double y)
    {
        IEnumerable<CurvePoint> ends = _monotonicParts.Value.Select(part => part.Right).Prepend(_monotonicParts.Value[0].Left);
        CurvePoint nearest = ends.MinBy(point => Math.Abs(point.Y - y));
        return IsSameButRounded(nearest.Y, y) ? nearest.X : null;
    }

    private static bool IsSameButRounded(double a, double b) => Math.Abs(a - b) <= RoundingAllowance * Math.Abs(b);

    private MonotonicPart[] DivideAtExtrema()
    {
        var parts = new List<MonotonicPart>();
        var left = new CurvePoint(Lower, At(Lower));
        foreach (ChebyshevSeries piece in _pieces)
        {
            ChebyshevSeries slope = piece.Derivative();
            foreach (double x in slope.Roots().Append(piece.Upper))
            {
                var right = new CurvePoint(x, At(x));
                parts.Add(new MonotonicPart(piece, slope, left, right));
                left = right;
            }
        }

        return [.. parts];
    }

    private static double Norm(ReadOnlySpan<double> values)
    {
        double sumOfSquares = 0;
        foreach (double value in values)
        {
            sumOfSquares += value * value;
        }

        return Math.Sqrt(sumOfSquares);
    }
}
