namespace CoolPropSharp.Numerics;

/// <summary>
/// The iteration behind <see cref="BracketedRoot.Toms748"/>. Each round narrows the bracket with two interpolations
/// and one long secant step, and halves it when those three together did not.
/// </summary>
internal sealed class Toms748Search
{
    private readonly Func<double, double> _function;

    /// <summary>The bracket. The function has opposite signs at the two ends.</summary>
    private CurvePoint _left;
    private CurvePoint _right;

    /// <summary>The end that was dropped last, and the one before it. They still help the interpolation.</summary>
    private CurvePoint? _dropped;
    private CurvePoint? _droppedBefore;

    private double _relativeTolerance;
    private int _evaluationsLeft;
    private string? _failure;

    public Toms748Search(Func<double, double> function, CurvePoint start, CurvePoint end)
    {
        _function = function;
        (_left, _right) = start.X < end.X ? (start, end) : (end, start);
    }

    private double Width => _right.X - _left.X;

    private double Midpoint => _left.X + (Width / 2);

    private double AcceptedWidth => _relativeTolerance * Math.Min(Math.Abs(_left.X), Math.Abs(_right.X));

    private bool IsFinished => _failure is not null || Width <= AcceptedWidth;

    private CurvePoint BetterEnd => Math.Abs(_left.Y) < Math.Abs(_right.Y) ? _left : _right;

    public RootResult Run(int significantBits, int maximumEvaluations)
    {
        const double SmallestSensibleTolerance = 4 * DoublePrecision.MachineEpsilon;
        _relativeTolerance = Math.Max(Math.Pow(2, 1 - significantBits), SmallestSensibleTolerance);
        _evaluationsLeft = maximumEvaluations - 2;

        NarrowAt(CurvePoint.EstimateRoot(_left, _right));
        while (!IsFinished)
        {
            double widthBefore = Width;
            NarrowAt(InterpolatedRoot(newtonSteps: 2));
            NarrowAt(InterpolatedRoot(newtonSteps: 3));
            NarrowAt(LongSecantRoot());
            if (Width > widthBefore / 2)
            {
                NarrowAt(Midpoint);
            }
        }

        return _failure is null ? RootResult.At(BetterEnd.X, BetterEnd.Y) : RootResult.NotFound(_failure);
    }

    /// <summary>Evaluates the function at an estimate and keeps the part of the bracket with the root.</summary>
    private void NarrowAt(double estimate)
    {
        if (IsFinished)
        {
            return;
        }

        if (_evaluationsLeft-- == 0)
        {
            _failure = InvariantText.Of($"The search did not converge; the root lies between {_left.X} and {_right.X}.");
            return;
        }

        double x = KeepAwayFromEnds(estimate);
        var point = new CurvePoint(x, _function(x));
        if (!double.IsFinite(point.Y))
        {
            _failure = InvariantText.Of($"The function is not finite at {x}.");
        }
        else if (point.Y == 0)
        {
            _left = _right = point;
        }
        else if (Math.Sign(point.Y) == Math.Sign(_left.Y))
        {
            Remember(_left);
            _left = point;
        }
        else
        {
            Remember(_right);
            _right = point;
        }
    }

    private void Remember(CurvePoint dropped)
    {
        _droppedBefore = _dropped;
        _dropped = dropped;
    }

    /// <summary>
    /// An estimate next to an end is moved inwards by a little less than the accepted error. The new point then
    /// falls beyond the root and closes the bracket, instead of creeping towards the root from one side.
    /// </summary>
    private double KeepAwayFromEnds(double x)
    {
        double margin = 0.7 * AcceptedWidth;
        bool hasRoom = Width > 4 * margin && double.IsFinite(x);
        return hasRoom ? Math.Clamp(x, _left.X + margin, _right.X - margin) : Midpoint;
    }

    private double InterpolatedRoot(int newtonSteps)
    {
        if (_dropped is not { } third)
        {
            return Midpoint;
        }

        if (_droppedBefore is { } fourth)
        {
            // Two equal function values make the estimate infinite or NaN, which is not inside the bracket either.
            double estimate = CurvePoint.EstimateRoot(_left, _right, third, fourth);
            if (estimate > _left.X && estimate < _right.X)
            {
                return estimate;
            }
        }

        return RootOfParabola(third, newtonSteps);
    }

    /// <summary>Approaches the root of the parabola through both ends and a third point with Newton steps.</summary>
    private double RootOfParabola(CurvePoint third, int newtonSteps)
    {
        double slope = Slope(_left, _right);
        double curvature = (Slope(_right, third) - slope) / (third.X - _left.X);
        if (curvature == 0)
        {
            return CurvePoint.EstimateRoot(_left, _right);
        }

        // Started from the end where the parabola curves away from zero, Newton's method cannot overshoot.
        double x = curvature * _left.Y > 0 ? _left.X : _right.X;
        for (int i = 0; i < newtonSteps; i++)
        {
            double value = _left.Y + ((slope + (curvature * (x - _right.X))) * (x - _left.X));
            double derivative = slope + (curvature * ((2 * x) - _left.X - _right.X));
            x -= value / derivative;
        }

        return x;
    }

    /// <summary>
    /// A secant step of double length from the better end. It usually jumps just over the root, which brings the
    /// far end of the bracket close.
    /// </summary>
    private double LongSecantRoot()
    {
        CurvePoint start = BetterEnd;
        double step = -2 * start.Y / Slope(_left, _right);
        return Math.Abs(step) > Width / 2 ? Midpoint : start.X + step;
    }

    private static double Slope(CurvePoint from, CurvePoint to) => (to.Y - from.Y) / (to.X - from.X);
}
