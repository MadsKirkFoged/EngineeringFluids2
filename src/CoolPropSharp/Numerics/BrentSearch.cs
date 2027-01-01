namespace CoolPropSharp.Numerics;

/// <summary>
/// The iteration behind Brent's method in <see cref="BracketedRoot"/>. It interpolates as long as that makes good
/// progress and halves the bracket otherwise.
/// </summary>
internal sealed class BrentSearch
{
    private readonly Func<double, double> _function;
    private readonly bool _isBold;

    /// <summary>The best estimate so far.</summary>
    private CurvePoint _best;

    /// <summary>The best estimate of the step before.</summary>
    private CurvePoint _previous;

    /// <summary>The other end of the bracket: here the function has the opposite sign of the best estimate.</summary>
    private CurvePoint _opposite;

    private double _lastStep;
    private double _stepBeforeLast;

    /// <param name="function">The function whose root is wanted.</param>
    /// <param name="start">One end of the bracket.</param>
    /// <param name="end">The other end of the bracket.</param>
    /// <param name="isBold">
    /// Brent interpolates only when the step is both small enough for the bracket and half as long as an earlier one.
    /// True means that one of the two is enough.
    /// </param>
    public BrentSearch(Func<double, double> function, CurvePoint start, CurvePoint end, bool isBold = false)
    {
        _function = function;
        _isBold = isBold;
        _best = end;
        _previous = start;
        _opposite = start;
        _lastStep = _stepBeforeLast = end.X - start.X;
    }

    public RootResult Run(double absoluteTolerance, int maximumEvaluations)
    {
        const int EvaluationsOfBothEnds = 2;
        for (int evaluations = EvaluationsOfBothEnds; ; evaluations++)
        {
            MakeSmallestResidualTheBest();

            double tolerance = (2 * DoublePrecision.MachineEpsilon * Math.Abs(_best.X)) + absoluteTolerance;
            double halfBracket = (_opposite.X - _best.X) / 2;
            if (Math.Abs(halfBracket) <= tolerance || _best.Y == 0)
            {
                return RootResult.At(_best.X, _best.Y);
            }

            if (evaluations >= maximumEvaluations)
            {
                return RootResult.NotFound(
                    $"Brent's method did not converge within {maximumEvaluations} evaluations; "
                    + $"the best estimate is {_best.X} with residual {_best.Y}.");
            }

            ChooseStep(halfBracket, tolerance);
            double x = _best.X + (Math.Abs(_lastStep) > tolerance ? _lastStep : Math.CopySign(tolerance, halfBracket));
            double y = _function(x);
            if (!double.IsFinite(y))
            {
                return RootResult.NotFound($"The function is not finite at {x}.");
            }

            ContinueFrom(new CurvePoint(x, y));
        }
    }

    private void MakeSmallestResidualTheBest()
    {
        if (Math.Abs(_opposite.Y) < Math.Abs(_best.Y))
        {
            _previous = _best;
            _best = _opposite;
            _opposite = _previous;
        }
    }

    private void ChooseStep(double halfBracket, double tolerance)
    {
        double interpolated = InterpolatedStep();
        double towardsOpposite = interpolated * Math.Sign(halfBracket);

        // Interpolation is trusted only while the residual falls, the step stays within three quarters of the
        // bracket, and the steps shrink by half every second time. The last rule guarantees convergence.
        bool staysInside = towardsOpposite >= 0 && 2 * towardsOpposite < (3 * Math.Abs(halfBracket)) - tolerance;
        bool shrinks = 2 * Math.Abs(interpolated) < Math.Abs(_stepBeforeLast);
        bool isTrusted = Math.Abs(_stepBeforeLast) >= tolerance
            && Math.Abs(_previous.Y) > Math.Abs(_best.Y)
            && (_isBold ? staysInside || shrinks : staysInside && shrinks);

        _stepBeforeLast = isTrusted ? _lastStep : halfBracket;
        _lastStep = isTrusted ? interpolated : halfBracket;
    }

    private double InterpolatedStep()
    {
        double estimate = _previous == _opposite
            ? CurvePoint.EstimateRoot(_best, _previous)
            : CurvePoint.EstimateRoot(_best, _previous, _opposite);
        return estimate - _best.X;
    }

    private void ContinueFrom(CurvePoint estimate)
    {
        _previous = _best;
        _best = estimate;
        if (Math.Sign(_best.Y) == Math.Sign(_opposite.Y))
        {
            // The root now lies between the last two estimates.
            _opposite = _previous;
            _lastStep = _stepBeforeLast = _best.X - _previous.X;
        }
    }
}
