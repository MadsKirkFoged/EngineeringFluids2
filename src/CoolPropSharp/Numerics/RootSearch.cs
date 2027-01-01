namespace CoolPropSharp.Numerics;

/// <summary>
/// Finds a root of a function that may have no value in a part of its range, for example because there is no gas so
/// cold and dense.
/// </summary>
/// <param name="function">
/// The function. A <see cref="FluidPropertyException"/> or a result that is not finite means that it has no value.
/// </param>
/// <param name="isSolution">
/// Tells a root from a jump, given x and the function value there. A <see cref="FluidPropertyException"/> means that it
/// is no root. Without this function every change of sign is a root.
/// </param>
/// <param name="halvings">
/// How exactly the end of the range is located in which the function has a value. Each halving evaluates the function once.
/// </param>
internal sealed class RootSearch(
    Func<double, double> function, Func<double, double, bool>? isSolution = null, int halvings = 40)
{
    private const int IntervalsOfSpread = 100;

    private static readonly CurvePoint s_undefined = new(double.NaN, double.NaN);

    /// <summary>
    /// Searches between two points that usually have a single root between them. Where the function has no value at one
    /// of them, the point moves towards the other one.
    /// </summary>
    /// <returns>The root, or null if there is none or if the function has the same sign at both ends.</returns>
    public double? Between(double first, double second) =>
        FindDefined(first, second) is { } start && FindDefined(second, first) is { } end
            ? Refine(start, end)
            : null;

    /// <summary>The value of the function, or NaN where it has none.</summary>
    public double ValueAt(double point) => Evaluate(point).Y;

    /// <summary>Returns a certain point if it counts as a solution, otherwise null.</summary>
    public double? At(double point) => IsSolution(Evaluate(point)) ? point : null;

    /// <summary>Follows the slope of the function from one end of a range.</summary>
    /// <param name="start">The first point.</param>
    /// <param name="firstStep">Distance to the second point.</param>
    /// <returns>A root, not always the closest one and perhaps outside of the range, or null if none is
    /// found.</returns>
    public double? From(double start, double firstStep)
    {
        RootResult root = RootNearGuess.Secant(x => Evaluate(x).Y, start, firstStep);
        return root.Found && IsSolution(Evaluate(root.Root)) ? root.Root : null;
    }

    /// <summary>
    /// Follows a list of points and returns the first root between them, or null if there is none. It also finds a pair
    /// of roots between two points, where the function has a minimum or a maximum on the other side of zero.
    /// </summary>
    public double? Among(IEnumerable<double> points)
    {
        CurvePoint a = s_undefined;
        CurvePoint b = s_undefined;
        foreach (CurvePoint c in WithEdges(points, (defined, undefined) => [LastDefined(defined, undefined)]).Append(s_undefined))
        {
            if ((Refine(b, c) ?? SearchNearTurn(a, b, c)) is { } root)
            {
                return root;
            }

            (a, b) = (b, c);
        }

        return null;
    }

    /// <summary>
    /// Follows a list of points and returns all roots between them. A pair of roots between two points is found if the function
    /// has its closest approach to zero there and is not far away from it.
    /// </summary>
    /// <param name="points">Rising numbers.</param>
    /// <returns>The roots in rising order.</returns>
    public IReadOnlyList<double> AllAmong(IEnumerable<double> points)
    {
        CurvePoint[] curve = [.. WithEdges(points, CompleteEdge)];
        curve = [.. curve.Concat(TurnsBehindZero(curve)).OrderBy(point => point.X)];
        return [.. curve.Zip(curve.Skip(1), Refine).OfType<double>().Distinct()];
    }

    /// <summary>Finds the points at which a curve turns back just after it has crossed zero between two known points.</summary>
    private IEnumerable<CurvePoint> TurnsBehindZero(CurvePoint[] curve)
    {
        for (int i = 1; i < curve.Length - 1; i++)
        {
            (CurvePoint a, CurvePoint b, CurvePoint c) = (curve[i - 1], curve[i], curve[i + 1]);
            int side = b.Y < 0 ? -1 : 1;
            if (MayTurnBehindZero(a, b, c, side))
            {
                CurvePoint turn = Evaluate(Minimum.Golden(x => side * Evaluate(x).Y, a.X, c.X));
                if (side * turn.Y < 0)
                {
                    yield return turn;
                }
            }
        }
    }

    /// <summary>Whether the middle one of three points is so close to zero that the function may cross it nearby.</summary>
    private static bool MayTurnBehindZero(CurvePoint a, CurvePoint b, CurvePoint c, int side)
    {
        const double Nearby = 3; // times the change from one point to the next
        double changeBefore = side * (a.Y - b.Y);
        double changeAfter = side * (c.Y - b.Y);
        return b.Y != 0 && changeBefore >= 0 && changeAfter >= 0
            && Math.Abs(b.Y) <= Nearby * Math.Max(changeBefore, changeAfter);
    }

    /// <summary>
    /// The same as <see cref="Among"/> for a function that always rises or always falls. It has a single root at most. So the
    /// search can end where the function has changed its sign, and it looks closely at an end of the function only if the root
    /// can lie there.
    /// </summary>
    public double? AmongSteady(IEnumerable<double> points) => AmongSteady(points.Select(Evaluate));

    /// <inheritdoc cref="AmongSteady(IEnumerable{double})"/>
    /// <param name="points">Points whose values are known already.</param>
    public double? AmongSteady(IEnumerable<CurvePoint> points)
    {
        CurvePoint first = s_undefined; // The first and the last point that have a value,
        CurvePoint last = s_undefined;
        double beforeFirst = double.NaN; // and their neighbours outside, if they have none.
        double afterLast = double.NaN;
        double lastWithoutValue = double.NaN;
        foreach (CurvePoint point in points)
        {
            if (!double.IsFinite(point.Y))
            {
                lastWithoutValue = point.X;
                afterLast = double.IsNaN(afterLast) ? point.X : afterLast;
                continue;
            }

            if (first.Y * point.Y <= 0)
            {
                return double.IsNaN(afterLast)
                    ? RefineSteady(last, point)
                    : RefineTowards(last, afterLast) ?? RefineTowards(point, lastWithoutValue);
            }

            (first, beforeFirst) = double.IsNaN(first.Y) ? (point, lastWithoutValue) : (first, beforeFirst);
            (last, afterLast) = (point, double.NaN);
        }

        return RefineTowards(last, afterLast) ?? RefineTowards(first, beforeFirst);
    }

    /// <summary>
    /// Searches between two points with different signs. If the function has no value somewhere between them, the root can
    /// lie on either side of the gap.
    /// </summary>
    private double? RefineSteady(CurvePoint a, CurvePoint b)
    {
        double? root = Refine(a, b);
        for (int i = 0; i < halvings && root is null; i++)
        {
            CurvePoint middle = Evaluate((a.X + b.X) / 2);
            if (!double.IsFinite(middle.Y))
            {
                return RefineTowards(a, middle.X) ?? RefineTowards(b, middle.X);
            }

            (a, b) = middle.Y * a.Y > 0 ? (middle, b) : (a, middle);
        }

        // The function may have had no value at one of the points in between. Now both points are so close that this is unlikely.
        return root ?? Refine(a, b);
    }

    /// <summary>Searches from a point with a value towards one without, if there is such a pair.</summary>
    private double? RefineTowards(CurvePoint defined, double undefined) =>
        double.IsFinite(defined.Y) && double.IsFinite(undefined)
            ? Refine(defined, LastDefined(defined, undefined))
            : null;

    /// <summary>Finds the end of a range at which the function is closer to zero.</summary>
    /// <returns>
    /// The end, or a point next to it if the function has no value there. When the function has no values at all, it is
    /// the first end.
    /// </returns>
    public (double X, bool IsFirst) CloserEnd(double first, double second)
    {
        CurvePoint? atFirst = FindDefined(first, second);
        CurvePoint? atSecond = FindDefined(second, first);
        return atFirst is null || atSecond is null || Math.Abs(atFirst.Value.Y) <= Math.Abs(atSecond.Value.Y)
            ? (atFirst?.X ?? first, true)
            : (atSecond.Value.X, false);
    }

    /// <summary>Evenly spaced points from one number to another, including both.</summary>
    public static IEnumerable<double> Spread(double from, double to) =>
        Enumerable.Range(0, IntervalsOfSpread + 1).Select(i => from + (to - from) * i / IntervalsOfSpread);

    /// <summary>Searches between two points if the function changes its sign there.</summary>
    private double? Refine(CurvePoint a, CurvePoint b)
    {
        // The comparison is false for points without a value.
        bool signChanges = a.Y * b.Y <= 0;
        if (!signChanges)
        {
            return null;
        }

        RootResult root = BracketedRoot.Brent(x => Evaluate(x).Y, a, b);
        return root.Found && IsSolution(new CurvePoint(root.Root, root.Residual)) ? root.Root : null;
    }

    /// <summary>
    /// Searches a root next to a point where the function is closer to zero than at the neighbours, which may be
    /// undefined. Of a pair of roots it returns the one on the side of <paramref name="a"/>.
    /// </summary>
    private double? SearchNearTurn(CurvePoint a, CurvePoint middle, CurvePoint b)
    {
        int side = middle.Y < 0 ? -1 : 1;
        double DistanceFromZero(double x) => side * Evaluate(x).Y;

        bool isClosest = double.IsFinite(middle.Y)
            && !(side * a.Y < side * middle.Y)
            && !(side * b.Y < side * middle.Y);
        double from = double.IsFinite(a.Y) ? a.X : middle.X;
        double to = double.IsFinite(b.Y) ? b.X : middle.X;
        if (!isClosest || from == to)
        {
            return null;
        }

        CurvePoint turn = Evaluate(Minimum.Golden(DistanceFromZero, Math.Min(from, to), Math.Max(from, to)));
        return Refine(a, turn) ?? Refine(middle, turn);
    }

    /// <summary>
    /// Evaluates the function at some points, and adds points wherever the function starts or ceases to have a value.
    /// </summary>
    /// <param name="points">The points.</param>
    /// <param name="edge">Finds the points to be added between a point with a value and one without.</param>
    private IEnumerable<CurvePoint> WithEdges(
        IEnumerable<double> points, Func<CurvePoint, double, IEnumerable<CurvePoint>> edge)
    {
        CurvePoint? previous = null;
        foreach (CurvePoint point in points.Select(Evaluate))
        {
            if (previous is { } last && double.IsFinite(last.Y) != double.IsFinite(point.Y))
            {
                foreach (CurvePoint added in double.IsFinite(last.Y) ? edge(last, point.X) : edge(point, last.X).Reverse())
                {
                    yield return added;
                }
            }

            yield return point;
            previous = point;
        }
    }

    /// <summary>
    /// Returns the last point before the function loses its value, and one behind every change of sign that was seen on the way there.
    /// </summary>
    private IEnumerable<CurvePoint> CompleteEdge(CurvePoint defined, double undefined)
    {
        const int MostChanges = 5;
        for (int i = 0; i < MostChanges; i++)
        {
            CurvePoint last = LastDefined(defined, undefined);
            yield return last;
            if (last.Y * defined.Y >= 0)
            {
                yield break;
            }

            defined = last;
        }
    }

    private bool IsSolution(CurvePoint point)
    {
        try
        {
            return double.IsFinite(point.Y) && (isSolution is null || isSolution(point.X, point.Y));
        }
        catch (FluidPropertyException)
        {
            return false;
        }
    }

    /// <summary>Goes in steps of 5 % from one point towards another one until the function has a value.</summary>
    private CurvePoint? FindDefined(double start, double other)
    {
        const double Step = 0.05;
        const int LargestNumberOfSteps = 60;
        double x = start;
        for (int i = 0; i < LargestNumberOfSteps; i++)
        {
            CurvePoint point = Evaluate(x);
            if (double.IsFinite(point.Y))
            {
                return point;
            }

            x += Step * (other - x);
        }

        return null;
    }

    /// <summary>
    /// Returns the last point before the function loses its value, on the way from a point where it has one. If the function
    /// changes its sign before, a point behind this change is enough.
    /// </summary>
    private CurvePoint LastDefined(CurvePoint defined, double undefined)
    {
        double sign = defined.Y;
        for (int i = 0; i < halvings && defined.Y * sign >= 0; i++)
        {
            CurvePoint middle = Evaluate((defined.X + undefined) / 2);
            if (double.IsFinite(middle.Y))
            {
                defined = middle;
            }
            else
            {
                undefined = middle.X;
            }
        }

        return defined;
    }

    private CurvePoint Evaluate(double x)
    {
        try
        {
            return new CurvePoint(x, function(x));
        }
        catch (FluidPropertyException)
        {
            return new CurvePoint(x, double.NaN);
        }
    }
}
