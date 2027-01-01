namespace CoolPropSharp.Numerics;

/// <summary>
/// Finds a root of a continuous function between two points where the function has opposite signs.
/// </summary>
/// <remarks>
/// These methods never leave the bracket and always converge once the signs differ, provided the function is finite.
/// Both need about ten evaluations for a smooth function. Brent's method takes an absolute accuracy and is the
/// usual choice. <see cref="Toms748"/> takes a relative one.
/// </remarks>
internal static class BracketedRoot
{
    private const int DefaultMaximumEvaluations = 100;

    /// <summary>
    /// Brent's method: R. P. Brent, Algorithms for Minimization without Derivatives (1973), chapter 4.
    /// </summary>
    /// <param name="function">The function whose root is wanted.</param>
    /// <param name="lower">One end of the bracket.</param>
    /// <param name="upper">The other end of the bracket.</param>
    /// <param name="absoluteTolerance">
    /// Accepted error of the root, in the unit of x. Zero asks for full machine precision.
    /// </param>
    /// <param name="endResidualTolerance">
    /// An end of the bracket counts as the root when the function there is not larger than this. It helps when the
    /// root is the end itself and rounding hides the change of sign.
    /// </param>
    /// <param name="maximumEvaluations">The search is given up after this number of evaluations.</param>
    public static RootResult Brent(
        Func<double, double> function,
        double lower,
        double upper,
        double absoluteTolerance = 0,
        double endResidualTolerance = 0,
        int maximumEvaluations = DefaultMaximumEvaluations) => Brent(
            function,
            new CurvePoint(lower, function(lower)),
            new CurvePoint(upper, function(upper)),
            absoluteTolerance,
            endResidualTolerance,
            maximumEvaluations);

    /// <summary>
    /// The same method for a bracket whose function values are already known, so that they are not calculated again.
    /// </summary>
    /// <param name="function">The function whose root is wanted.</param>
    /// <param name="start">One end of the bracket.</param>
    /// <param name="end">The other end of the bracket.</param>
    /// <param name="absoluteTolerance">Accepted error of the root, in the unit of x.</param>
    /// <param name="endResidualTolerance">
    /// An end of the bracket counts as the root when the function there is not larger than this.
    /// </param>
    /// <param name="maximumEvaluations">The search is given up after this number of evaluations.</param>
    public static RootResult Brent(
        Func<double, double> function,
        CurvePoint start,
        CurvePoint end,
        double absoluteTolerance = 0,
        double endResidualTolerance = 0,
        int maximumEvaluations = DefaultMaximumEvaluations) =>
        ResultWithoutSearch(start, end, endResidualTolerance)
        ?? new BrentSearch(function, start, end).Run(absoluteTolerance, maximumEvaluations);

    /// <summary>
    /// Brent's method as the original library has it. Where Brent demands that a step satisfies two conditions, it is
    /// content with one. Both forms find the only root of a function. If there are several, they may end at different
    /// ones, so this form is for the cases in which the same one as in the original is wanted.
    /// </summary>
    /// <param name="function">The function whose root is wanted.</param>
    /// <param name="lower">The end of the bracket that the original names first.</param>
    /// <param name="upper">The other end of the bracket.</param>
    public static RootResult BrentOfOriginal(Func<double, double> function, double lower, double upper)
    {
        var start = new CurvePoint(lower, function(lower));
        var end = new CurvePoint(upper, function(upper));
        return ResultWithoutSearch(start, end, endResidualTolerance: 0)
            ?? new BrentSearch(function, start, end, isBold: true).Run(absoluteTolerance: 0, DefaultMaximumEvaluations);
    }

    /// <summary>
    /// Algorithm 748: G. E. Alefeld, F. A. Potra and Y. Shi, ACM Trans. Math. Softw. 21 (1995) 327.
    /// </summary>
    /// <param name="function">The function whose root is wanted.</param>
    /// <param name="lower">One end of the bracket.</param>
    /// <param name="upper">The other end of the bracket.</param>
    /// <param name="significantBits">
    /// Relative accuracy of the root as a number of binary digits: 30 bits are 9 decimal digits, 50 bits are 15.
    /// </param>
    /// <param name="endResidualTolerance">
    /// An end of the bracket counts as the root when the function there is not larger than this.
    /// </param>
    /// <param name="maximumEvaluations">The search is given up after this number of evaluations.</param>
    /// <remarks>The accuracy is relative, so this method is not suited to a root at x = 0.</remarks>
    public static RootResult Toms748(
        Func<double, double> function,
        double lower,
        double upper,
        int significantBits = 50,
        double endResidualTolerance = 0,
        int maximumEvaluations = DefaultMaximumEvaluations)
    {
        var start = new CurvePoint(lower, function(lower));
        var end = new CurvePoint(upper, function(upper));
        return ResultWithoutSearch(start, end, endResidualTolerance)
            ?? new Toms748Search(function, start, end).Run(significantBits, maximumEvaluations);
    }

    /// <summary>Settles the cases that need no search. Returns null when the ends enclose a root.</summary>
    private static RootResult? ResultWithoutSearch(CurvePoint start, CurvePoint end, double endResidualTolerance)
    {
        if (!double.IsFinite(start.Y) || !double.IsFinite(end.Y))
        {
            return RootResult.NotFound(
                $"The function is not finite at the ends of the bracket: "
                + $"f({start.X}) = {start.Y}, f({end.X}) = {end.Y}.");
        }

        CurvePoint better = Math.Abs(start.Y) < Math.Abs(end.Y) ? start : end;
        if (Math.Abs(better.Y) <= endResidualTolerance)
        {
            return RootResult.At(better.X, better.Y);
        }

        return Math.Sign(start.Y) == Math.Sign(end.Y)
            ? RootResult.NotFound(
                $"The function has the same sign at both ends of the bracket: "
                + $"f({start.X}) = {start.Y}, f({end.X}) = {end.Y}.")
            : null;
    }
}
