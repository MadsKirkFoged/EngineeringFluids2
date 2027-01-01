using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium.Diagram;

/// <summary>
/// Solves the equations of a <see cref="TieLine"/> and goes along the curve of all tie lines of one temperature or pressure.
/// </summary>
/// <remarks>
/// A binary mixture at a given temperature or pressure has one more degree of freedom, so its tie lines form a curve. It is followed
/// like the phase envelope in <see cref="SaturationLine"/>: the next point is guessed with the tangent, and solved with that
/// coordinate held constant that changes fastest. So an azeotrope, where temperature and pressure turn back, is a point like any other.
/// </remarks>
/// <param name="equation">The equation of the two components.</param>
/// <param name="known">The temperature or the pressure of the diagram.</param>
internal sealed class TieLineCurve(IMixtureEquation equation, KnownCondition known)
{
    /// <summary>Phases that differ less than this must be told apart by the coordinate that is held constant.</summary>
    private const double SmallDifference = 1.2;

    /// <summary>
    /// The tangent of the curve at a point, in the direction in which a coordinate rises.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="rising">The number of a coordinate that shall rise.</param>
    /// <returns>The direction, or null if it is not defined.</returns>
    public TieLineDirection? Tangent(TieLine point, int rising) =>
        TangentAlong(point, rising) is { } variables ? TieLineDirection.Create(point, variables) : null;

    /// <summary>The tangent at a point in the direction in which the curve came from the last one.</summary>
    public TieLineDirection? TangentAwayFrom(TieLine last, TieLine point)
    {
        double[] change = [.. point.Coordinates.Zip(last.Coordinates, (now, before) => now - before)];
        int varied = BestToHold(point, change);
        return Tangent(point, varied) is { } direction
            ? change[varied] < 0 ? direction.Reversed() : direction
            : null;
    }

    /// <summary>Solves the equations for a guess whose value of one coordinate is right.</summary>
    /// <returns>The point, or null if the search fails.</returns>
    public TieLine? Improve(TieLine guess, int coordinate) => Solve(guess.Variables, coordinate, guess.Coordinates[coordinate]);

    /// <summary>Goes one step. If it fails, a shorter one is tried.</summary>
    /// <param name="now">The last point.</param>
    /// <param name="direction">The tangent there.</param>
    /// <param name="size">The size of the step in relation to the longest one.</param>
    /// <returns>The next point and the size that succeeded, or null.</returns>
    public (TieLine Next, double Size)? StepFrom(TieLine now, TieLineDirection direction, double size)
    {
        const double SmallestSize = 1e-3;
        const double LargestDeviation = 0.5;
        int held = BestToHold(now, direction.Coordinates);
        for (; size > SmallestSize; size /= 2)
        {
            double[] expected = [.. now.Coordinates.Zip(direction.Coordinates, (value, part) => value + size * part)];
            if (Solve(Advance(now, direction.Variables, size), held, expected[held]) is { } next
                && Distance(now, next.Coordinates, expected) < LargestDeviation * Distance(now, next.Coordinates, now.Coordinates))
            {
                return (next, size);
            }
        }

        return null;
    }

    /// <summary>
    /// Goes towards a critical point: the difference between both phases becomes smaller by a given factor. The tangent hardly
    /// matters, because all coordinates change little there.
    /// </summary>
    public TieLine? Approach(TieLine now, double factor)
    {
        int held = BestToHold(now, now.Coordinates);
        double change = (factor - 1) * now.Coordinates[held];
        return TangentAlong(now, held) is { } tangent
            ? Solve(Advance(now, tangent, change), held, now.Coordinates[held] + change)
            : null;
    }

    /// <summary>Finds a point between two neighbours that satisfies a condition.</summary>
    /// <param name="first">A point.</param>
    /// <param name="second">The next one.</param>
    /// <param name="condition">A function that is zero at the wanted point.</param>
    /// <returns>The point, or null if there is none.</returns>
    public TieLine? FindBetween(TieLine first, TieLine second, Func<TieLine, double> condition)
    {
        const double Precision = 1e-13;
        RootResult root = BracketedRoot.Brent(
            share => Between(first, second, share) is { } point ? condition(point) : double.NaN,
            new CurvePoint(0, condition(first)),
            new CurvePoint(1, condition(second)),
            Precision);
        return root.Found ? Between(first, second, root.Root) : null;
    }

    /// <summary>Finds the point between two neighbours at which a coordinate turns back.</summary>
    /// <param name="first">A point.</param>
    /// <param name="second">The next one.</param>
    /// <param name="coordinate">The number of the coordinate.</param>
    /// <returns>The point, or null if there is none.</returns>
    public TieLine? FindTurningPoint(TieLine first, TieLine second, int coordinate)
    {
        // The change of the coordinate that changes most has the same sign on the whole way, so it is a measure for the way.
        int measure = BestToHold(first, [.. second.Coordinates.Zip(first.Coordinates, (after, before) => after - before)]);
        double Slope(TieLine point) => Tangent(point, measure)?.Coordinates[coordinate] ?? double.NaN;
        return Slope(first) * Slope(second) < 0 ? FindBetween(first, second, Slope) : null;
    }

    /// <summary>The point that lies at a share of the way between two neighbours.</summary>
    /// <param name="first">A point.</param>
    /// <param name="second">The next one.</param>
    /// <param name="share">From 0 to 1, measured along the coordinate that changes most.</param>
    /// <returns>The point, or null if the search fails.</returns>
    public TieLine? Between(TieLine first, TieLine second, double share)
    {
        double[] change = [.. second.Coordinates.Zip(first.Coordinates, (after, before) => after - before)];
        int held = BestToHold(first, change);
        double wanted = first.Coordinates[held] + share * change[held];
        return share is 0 ? first
            : share is 1 ? second
            : Solve(Interpolate(first, second, share), held, wanted) ?? AlongTangent(first) ?? AlongTangent(second);

        TieLine? AlongTangent(TieLine start) => TangentAlong(start, held) is { } tangent
            ? Solve(Advance(start, tangent, wanted - start.Coordinates[held]), held, wanted)
            : null;
    }

    /// <summary>How many of the longest steps two points are apart.</summary>
    public static double Distance(TieLine one, TieLine other) => Distance(one, one.Coordinates, other.Coordinates);

    private static double Distance(TieLine near, double[] one, double[] other) =>
        one.Zip(other).Select((pair, i) => Math.Abs(pair.First - pair.Second) / near.LongestStepOf(i)).Max();

    /// <summary>Newton's method for all variables, with one coordinate held constant.</summary>
    /// <param name="guess">The variables of the first guess.</param>
    /// <param name="held">The number of the coordinate.</param>
    /// <param name="value">Its value.</param>
    private TieLine? Solve(double[] guess, int held, double value)
    {
        const double Tolerance = 1e-9;
        const double NoFurtherProgress = 0.5;
        const double Perfect = 1e-13;
        const double LongestCorrection = 5; // of any variable; more means that the search is lost
        const int MaximumSteps = 15;
        var now = new TieLine(equation, known, guess);
        double errorBefore = double.PositiveInfinity;
        for (int i = 0; i < MaximumSteps; i++)
        {
            double[] errors = [.. now.Errors(), now.Coordinates[held] - value];
            double error = LargestOf(errors);
            if (error <= Perfect || (error <= Tolerance && error > NoFurtherProgress * errorBefore))
            {
                return IsTrivial(now) ? null : now;
            }

            double[]? step = double.IsFinite(error) ? LinearSystem.TrySolve(now.Slopes(held), errors) : null;
            if (step is null || !(LargestOf(step) < LongestCorrection))
            {
                return null;
            }

            now = new TieLine(equation, known, [.. now.Variables.Zip(step, (variable, part) => variable - part)]);
            errorBefore = error;
        }

        return null;
    }

    /// <summary>The change of all variables along the curve when one coordinate changes by 1.</summary>
    private static double[]? TangentAlong(TieLine point, int coordinate)
    {
        var rightSide = new double[TieLine.VariableCount];
        rightSide[^1] = 1;
        return LinearSystem.TrySolve(point.Slopes(coordinate), rightSide) is { } tangent && tangent.All(double.IsFinite)
            ? tangent
            : null;
    }

    /// <summary>
    /// The coordinate that changes most, in the units of the longest steps. Where both phases are similar, it must be one that tells
    /// them apart. Otherwise the solver would find two equal phases.
    /// </summary>
    private static int BestToHold(TieLine point, double[] change) =>
        Enumerable.Range(0, point.Difference < SmallDifference ? TieLine.DifferenceCount : change.Length)
            .MaxBy(i => Math.Abs(change[i]) / point.LongestStepOf(i));

    /// <summary>
    /// Goes along a tangent. The variables are logarithms, but a small fraction itself changes in proportion to the way. So it can grow by
    /// many powers of ten in one step, and it never becomes negative.
    /// </summary>
    private static double[] Advance(TieLine from, double[] tangent, double length)
    {
        const int Fractions = 4;
        return [.. from.Variables.Select((variable, i) =>
        {
            double change = length * tangent[i];
            return variable + (i < Fractions && change > 0 ? Math.Log(1 + change) : change);
        })];
    }

    /// <summary>Fractions lie on a straight line between two points, and so do the logarithms of the other variables.</summary>
    private static double[] Interpolate(TieLine first, TieLine second, double share)
    {
        const int Fractions = 4;
        return [.. first.Variables.Zip(second.Variables, (a, b) => (A: a, B: b)).Select((pair, i) => i < Fractions
            ? Math.Log((1 - share) * Math.Exp(pair.A) + share * Math.Exp(pair.B))
            : (1 - share) * pair.A + share * pair.B)];
    }

    /// <summary>The largest size of a number, or NaN if one of them is not finite, which <c>Max</c> would overlook.</summary>
    private static double LargestOf(double[] numbers) =>
        numbers.All(double.IsFinite) ? numbers.Max(Math.Abs) : double.NaN;

    /// <summary>Whether both phases are the same, which satisfies all equations.</summary>
    private static bool IsTrivial(TieLine point)
    {
        const double Same = 1e-5;
        return point.Difference < Same;
    }
}

/// <summary>A direction along the curve of the tie lines. Its length is one of the longest steps.</summary>
/// <param name="Variables">The change of the variables.</param>
/// <param name="Coordinates">The change of the coordinates.</param>
internal sealed record TieLineDirection(double[] Variables, double[] Coordinates)
{
    /// <summary>Creates a direction of the right length.</summary>
    /// <param name="point">The point.</param>
    /// <param name="tangent">The tangent there in the variables, of any length.</param>
    public static TieLineDirection Create(TieLine point, double[] tangent)
    {
        double[] coordinates = [.. Enumerable.Range(0, TieLine.CoordinateCount)
            .Select(i => point.SlopesOf(i).Zip(tangent, (slope, part) => slope * part).Sum())];
        double length = coordinates.Select((part, i) => Math.Abs(part) / point.LongestStepOf(i)).Max();
        return new TieLineDirection(
            [.. tangent.Select(part => part / length)], [.. coordinates.Select(part => part / length)]);
    }

    /// <summary>The opposite direction.</summary>
    public TieLineDirection Reversed() =>
        new([.. Variables.Select(part => -part)], [.. Coordinates.Select(part => -part)]);
}
