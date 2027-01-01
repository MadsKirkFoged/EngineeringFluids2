using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.Equilibrium.Diagram;

/// <summary>Follows the curve of the tie lines from one point to its end.</summary>
/// <remarks>
/// The curve satisfies the equations of equilibrium. It can lead through states that are not stable, for example between two liquids
/// that do not mix, and become stable again behind them. So nothing is decided here about stability.
/// </remarks>
/// <param name="curve">Goes along the curve.</param>
/// <param name="isInRange">Whether the equations may be used at a point.</param>
internal sealed class TieLineTracer(TieLineCurve curve, Func<TieLine, bool> isInRange)
{
    /// <summary>
    /// The smallest difference between both phases, as in <see cref="TieLine.Difference"/>. Closer to the critical point, the
    /// existing checks take two phases for one.
    /// </summary>
    private const double Closest = 0.01;

    /// <summary>Usually, there are less than 100.</summary>
    private const int MostPoints = 1000;

    /// <summary>Follows the curve.</summary>
    /// <param name="start">Its first point.</param>
    /// <param name="direction">The direction there.</param>
    /// <param name="target">
    /// The other end with a trace of the second component, if this component boils at the given condition too, or null.
    /// </param>
    public TieLineTrace Follow(TieLine start, TieLineDirection direction, TieLine? target)
    {
        const double Growth = 1.5;
        ImmutableArray<TieLine>.Builder points = ImmutableArray.CreateBuilder<TieLine>();
        points.Add(start);
        TieLine[] targets = target is null ? [] : [target, target.Exchanged()];
        double size = 1;
        while (points.Count < MostPoints)
        {
            TieLine now = points[^1];
            if (IsNextToCriticalPoint(now, direction) && ApproachCriticalPoint(now) is { } way)
            {
                points.AddRange(way);
                return new TieLineTrace(points.ToImmutable(), PhaseDiagramEnd.CriticalPoint);
            }

            if (curve.StepFrom(now, direction, Math.Min(size, LongestSizeAt(now, direction))) is not { } step)
            {
                break;
            }

            if (!isInRange(step.Next))
            {
                return new TieLineTrace(points.ToImmutable(), PhaseDiagramEnd.LimitOfEquations);
            }

            points.Add(step.Next);
            if (targets.FirstOrDefault(end => TieLineCurve.Distance(end, step.Next) < 1) is { } reached)
            {
                points.Add(reached);
                return new TieLineTrace(points.ToImmutable(), PhaseDiagramEnd.PureComponent);
            }

            if (IsAlmostPure(step.Next) || curve.TangentAwayFrom(now, step.Next) is not { } next)
            {
                break;
            }

            direction = next;
            size = Math.Min(1, Growth * step.Size);
        }

        return new TieLineTrace(points.ToImmutable(), PhaseDiagramEnd.NotCalculated);
    }

    /// <summary>Whether the next step would make both phases more than twice as similar.</summary>
    private static bool IsNextToCriticalPoint(TieLine now, TieLineDirection direction)
    {
        const double Share = 0.5;
        return LargeDifferencesOf(now) is { Length: > 0 } differences
            && differences.All(i => direction.Coordinates[i] / now.Coordinates[i] < -Share);
    }

    /// <summary>
    /// The longest step that does not lead to the other side of a critical point. Not every curve with similar phases has one: the
    /// phases can become more different again.
    /// </summary>
    private static double LongestSizeAt(TieLine now, TieLineDirection direction)
    {
        const double Share = 0.3;
        return LargeDifferencesOf(now)
            .Select(i => Share * Math.Abs(now.Coordinates[i] / direction.Coordinates[i]))
            .Prepend(1)
            .Min();
    }

    /// <summary>
    /// The coordinates that tell two similar phases apart. A small one does not count, because the densities of two liquids can become
    /// equal while their compositions stay different. There is always at least one, unless the phases are clearly different.
    /// </summary>
    private static int[] LargeDifferencesOf(TieLine line)
    {
        const double Similar = 1.2;
        const double Share = 0.5;
        return line.Difference < Similar
            ? [.. Enumerable.Range(0, TieLine.DifferenceCount).Where(i => Math.Abs(line.Coordinates[i]) > Share * line.Difference)]
            : [];
    }

    /// <summary>Points with a smaller and smaller difference between both phases, or null if there is no critical point.</summary>
    private List<TieLine>? ApproachCriticalPoint(TieLine start)
    {
        double[] factors = [0.5, 0.7, 0.9];
        List<TieLine> points = [];
        for (TieLine now = start; now.Difference > Closest;)
        {
            TieLine? next = factors
                .Select(factor => curve.Approach(now, factor))
                .FirstOrDefault(point => point?.Difference < now.Difference);
            if (next is null || points.Count > MostPoints)
            {
                return null;
            }

            points.Add(next);
            now = next;
        }

        return points;
    }

    /// <summary>
    /// Whether one of the components has almost disappeared from both phases. If this is not the known end of the curve, it is a boiling
    /// point that exists only in the equation: that of methanol, for example, has several in its unstable range.
    /// </summary>
    private static bool IsAlmostPure(TieLine line)
    {
        const double Trace = 1e-6;
        return Enumerable.Range(0, 2).Any(i => line.X.Amounts[i] < Trace && line.Y.Amounts[i] < Trace);
    }
}

/// <summary>A curve of tie lines.</summary>
/// <param name="Points">At least one point, in the order of the curve.</param>
/// <param name="End">Why the curve ends at its last point.</param>
internal sealed record TieLineTrace(ImmutableArray<TieLine> Points, PhaseDiagramEnd End);
