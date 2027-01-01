namespace CoolPropSharp.Numerics;

/// <summary>
/// Finds a root of a function by following its slope from a starting value.
/// </summary>
/// <remarks>
/// <para>
/// The more derivatives are known, the fewer steps are needed: near the root each step doubles the number of correct
/// digits with Newton's method, triples it with Halley's and quadruples it with Householder's. None of them is
/// certain to converge from a poor starting value. Keep a <see cref="BracketedRoot"/> as the second choice.
/// </para>
/// <para>
/// All methods stop after the step that was taken from a point with a residual within the tolerance, or after a step
/// that no longer changes x. The result is therefore clearly better than the residual tolerance suggests. Householder's method
/// also stops after a very short step along a nearly straight curve. That saves the last evaluation, which would only confirm
/// the result.
/// </para>
/// <para>
/// The steps of Halley and Householder also vanish where the slope is zero, at a maximum or a minimum. Such a point is
/// not taken for a root.
/// </para>
/// </remarks>
internal static class RootNearGuess
{
    private const int DefaultMaximumIterations = 100;

    /// <summary>A step smaller than this fraction of x no longer changes the result noticeably.</summary>
    private const double NegligibleRelativeStep = 1e-12;

    /// <summary>
    /// At a root the slope leads no further away than this fraction of x. It leaves room for rounding errors.
    /// </summary>
    private const double LargestDistanceToRoot = 1e-6;

    /// <summary>
    /// After a step of Householder's method that is smaller than this fraction of x, over a part of the curve that is this
    /// straight, no further step is needed.
    /// </summary>
    /// <remarks>
    /// On a smooth curve the error that is left is far below rounding. But the equations of water and carbon dioxide have terms
    /// whose higher derivatives grow without limit at the critical density. Next to it the curvature can be another one at the
    /// end of the step, and then the whole correction for it may be wrong. That is at most the product of both numbers,
    /// 1e-11 of x. Longer steps lost more digits.
    /// </remarks>
    private const double AlmostExactStep = 1e-7;

    private const double AlmostStraight = 1e-4;

    /// <summary>The secant method, for a function without known derivatives.</summary>
    /// <param name="function">The function whose root is wanted.</param>
    /// <param name="start">First point.</param>
    /// <param name="firstStep">Distance from the first to the second point. Must not be zero.</param>
    /// <param name="residualTolerance">The function value that is small enough.</param>
    /// <param name="maximumIterations">The search is given up after this number of steps.</param>
    /// <param name="lowest">The search fails when it goes below this value.</param>
    /// <param name="highest">The search fails when it goes above this value.</param>
    public static RootResult Secant(
        Func<double, double> function,
        double start,
        double firstStep,
        double residualTolerance = 0,
        int maximumIterations = DefaultMaximumIterations,
        double lowest = double.NegativeInfinity,
        double highest = double.PositiveInfinity)
    {
        // The first evaluation of the iteration below is at the second point.
        var previous = new CurvePoint(start, function(start));

        Step NextStep(double x)
        {
            var current = new CurvePoint(x, function(x));
            double step = CurvePoint.EstimateRoot(current, previous) - x;
            if (Math.Abs(step) <= NegligibleRelativeStep * Math.Abs(x)
                && Math.Abs(previous.X - x) > LargestDistanceToRoot * Math.Abs(x))
            {
                // The line to a distant point can be so steep that the step vanishes far from a root. A close point shows
                // the slope here.
                double close = x * (1 + LargestDistanceToRoot);
                step = CurvePoint.EstimateRoot(current, new CurvePoint(close, function(close))) - x;
            }

            previous = current;
            return new Step(current.Y, step, AlongSlope: step);
        }

        return Iterate(new RuleByDelegate(NextStep), start + firstStep, residualTolerance, maximumIterations, lowest, highest);
    }

    /// <summary>Newton's method.</summary>
    /// <param name="function">Returns the function value and its first derivative.</param>
    /// <param name="start">Starting value.</param>
    /// <param name="residualTolerance">The function value that is small enough.</param>
    /// <param name="maximumIterations">The search is given up after this number of steps.</param>
    /// <param name="lowest">The search fails when it goes below this value.</param>
    /// <param name="highest">The search fails when it goes above this value.</param>
    public static RootResult Newton(
        Func<double, (double Value, double First)> function,
        double start,
        double residualTolerance = 0,
        int maximumIterations = DefaultMaximumIterations,
        double lowest = double.NegativeInfinity,
        double highest = double.PositiveInfinity)
    {
        Step NextStep(double x)
        {
            (double value, double first) = function(x);
            return new Step(value, -value / first, AlongSlope: -value / first);
        }

        return Iterate(new RuleByDelegate(NextStep), start, residualTolerance, maximumIterations, lowest, highest);
    }

    /// <summary>Halley's method.</summary>
    /// <param name="function">Returns the function value and its first two derivatives.</param>
    /// <param name="start">Starting value.</param>
    /// <param name="residualTolerance">The function value that is small enough.</param>
    /// <param name="maximumIterations">The search is given up after this number of steps.</param>
    /// <param name="lowest">The search fails when it goes below this value.</param>
    /// <param name="highest">The search fails when it goes above this value.</param>
    /// <param name="relativeStepTolerance">
    /// The last step may not be larger than this fraction of x. It matters where the curve is so flat that the function
    /// is nearly zero in a wide range.
    /// </param>
    public static RootResult Halley(
        Func<double, (double Value, double First, double Second)> function,
        double start,
        double residualTolerance = 0,
        int maximumIterations = DefaultMaximumIterations,
        double lowest = double.NegativeInfinity,
        double highest = double.PositiveInfinity,
        double relativeStepTolerance = double.PositiveInfinity) => Halley(
            new TwiceDifferentiable(function),
            start,
            residualTolerance,
            maximumIterations,
            lowest,
            highest,
            relativeStepTolerance);

    /// <summary>Halley's method for a function that is called without a delegate.</summary>
    /// <inheritdoc cref="Halley(Func{double, ValueTuple{double, double, double}}, double, double, int, double, double, double)" path="/param"/>
    public static RootResult Halley<TFunction>(
        TFunction function,
        double start,
        double residualTolerance = 0,
        int maximumIterations = DefaultMaximumIterations,
        double lowest = double.NegativeInfinity,
        double highest = double.PositiveInfinity,
        double relativeStepTolerance = double.PositiveInfinity)
        where TFunction : struct, ISmoothFunction => Iterate(
            new HalleyRule<TFunction>(function),
            start,
            residualTolerance,
            maximumIterations,
            lowest,
            highest,
            relativeStepTolerance);

    /// <summary>
    /// Householder's method of third order: A. S. Householder, The Numerical Treatment of a Single Nonlinear
    /// Equation (1970).
    /// </summary>
    /// <param name="function">Returns the function value and its first three derivatives.</param>
    /// <param name="start">Starting value.</param>
    /// <param name="residualTolerance">The function value that is small enough.</param>
    /// <param name="maximumIterations">The search is given up after this number of steps.</param>
    /// <param name="lowest">The search fails when it goes below this value.</param>
    /// <param name="highest">The search fails when it goes above this value.</param>
    /// <param name="relativeStepTolerance">
    /// The last step may not be larger than this fraction of x. It matters where the curve is so flat that the function
    /// is nearly zero in a wide range.
    /// </param>
    public static RootResult Householder(
        Func<double, (double Value, double First, double Second, double Third)> function,
        double start,
        double residualTolerance = 0,
        int maximumIterations = DefaultMaximumIterations,
        double lowest = double.NegativeInfinity,
        double highest = double.PositiveInfinity,
        double relativeStepTolerance = double.PositiveInfinity) => Householder(
            new ThriceDifferentiable(function),
            start,
            residualTolerance,
            maximumIterations,
            lowest,
            highest,
            relativeStepTolerance);

    /// <summary>Householder's method for a function that is called without a delegate.</summary>
    /// <inheritdoc cref="Householder(Func{double, ValueTuple{double, double, double, double}}, double, double, int, double, double, double)" path="/param"/>
    public static RootResult Householder<TFunction>(
        TFunction function,
        double start,
        double residualTolerance = 0,
        int maximumIterations = DefaultMaximumIterations,
        double lowest = double.NegativeInfinity,
        double highest = double.PositiveInfinity,
        double relativeStepTolerance = double.PositiveInfinity)
        where TFunction : struct, ISmoothFunction => Iterate(
            new HouseholderRule<TFunction>(function),
            start,
            residualTolerance,
            maximumIterations,
            lowest,
            highest,
            relativeStepTolerance);

    private readonly struct TwiceDifferentiable(Func<double, (double Value, double First, double Second)> function)
        : ISmoothFunction
    {
        public (double Value, double First, double Second, double Third) At(double x)
        {
            (double value, double first, double second) = function(x);
            return (value, first, second, double.NaN);
        }
    }

    private readonly struct ThriceDifferentiable(
        Func<double, (double Value, double First, double Second, double Third)> function) : ISmoothFunction
    {
        public (double Value, double First, double Second, double Third) At(double x) => function(x);
    }

    /// <summary>The rule by which a method takes its next step.</summary>
    private interface IStepRule
    {
        Step From(double x);
    }

    private readonly struct RuleByDelegate(Func<double, Step> nextStep) : IStepRule
    {
        public Step From(double x) => nextStep(x);
    }

    private readonly struct HalleyRule<TFunction>(TFunction function) : IStepRule
        where TFunction : struct, ISmoothFunction
    {
        public Step From(double x)
        {
            (double value, double first, double second, _) = function.At(x);
            double step = -2 * value * first / ((2 * first * first) - (value * second));
            return new Step(value, step, AlongSlope: -value / first);
        }
    }

    private readonly struct HouseholderRule<TFunction>(TFunction function) : IStepRule
        where TFunction : struct, ISmoothFunction
    {
        public Step From(double x)
        {
            (double value, double first, double second, double third) = function.At(x);
            double numerator = (first * first) - (value * second / 2);
            double denominator = (first * first * first) - (value * first * second) + (third * value * value / 6);
            double step = -value * numerator / denominator;
            double alongSlope = -value / first;

            // The two steps differ by the influence of the curvature. On a smooth curve the error that is left is about the
            // third power of this relative difference, multiplied by the step.
            bool isExact = Math.Abs(step) <= AlmostExactStep * Math.Abs(x)
                && Math.Abs(step - alongSlope) <= AlmostStraight * Math.Abs(step);
            return new Step(value, step, alongSlope, isExact);
        }
    }

    /// <param name="Value">The function value at the point where the step starts.</param>
    /// <param name="Size">The step of the method.</param>
    /// <param name="AlongSlope">The step that follows the slope alone.</param>
    /// <param name="IsExact">Whether the point after the step can be taken for the root.</param>
    private readonly record struct Step(double Value, double Size, double AlongSlope, bool IsExact = false);

    private static RootResult Iterate<TRule>(
        TRule rule,
        double start,
        double residualTolerance,
        int maximumIterations,
        double lowest,
        double highest,
        double relativeStepTolerance = double.PositiveInfinity)
        where TRule : struct, IStepRule
    {
        double x = start;
        double value = double.NaN;
        for (int i = 0; i < maximumIterations; i++)
        {
            (value, double step, double alongSlope, bool isExact) = rule.From(x);
            if (value == 0)
            {
                return RootResult.At(x, value);
            }

            if (!double.IsFinite(value) || !double.IsFinite(step))
            {
                return RootResult.NotFound($"No next step can be taken from {x}, where the function value is {value}.");
            }

            x += step;
            if (x < lowest || x > highest)
            {
                return RootResult.NotFound($"The search left the allowed range from {lowest} to {highest}.");
            }

            double relativeStep = Math.Abs(step / x);
            if (isExact || (Math.Abs(value) <= residualTolerance && relativeStep <= relativeStepTolerance))
            {
                return RootResult.At(x, value);
            }

            if (relativeStep <= NegligibleRelativeStep)
            {
                return Math.Abs(alongSlope) <= LargestDistanceToRoot * Math.Abs(x)
                    ? RootResult.At(x, value)
                    : RootResult.NotFound($"The curve is level at {x}, where the function value is {value}.");
            }
        }

        // Rounding errors can keep the steps from becoming small enough, although the function is nearly zero.
        if (Math.Abs(value) <= residualTolerance)
        {
            return RootResult.At(x, value);
        }

        return RootResult.NotFound(
            $"The search did not converge within {maximumIterations} steps; it ended at {x} with residual {value}.");
    }
}
