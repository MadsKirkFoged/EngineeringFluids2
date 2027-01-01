using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.Equilibrium.Diagram;

/// <summary>A curve of tie lines with the reasons for both of its ends.</summary>
/// <param name="Lines">At least one point, in the order of the curve.</param>
/// <param name="Start">Why the curve begins at its first point.</param>
/// <param name="End">Why it ends at its last point.</param>
internal sealed record TieLineSequence(ImmutableArray<TieLine> Lines, PhaseDiagramEnd Start, PhaseDiagramEnd End)
{
    /// <summary>Whether a point lies on this curve.</summary>
    public bool Contains(TieLine point)
    {
        TieLine exchanged = point.Exchanged();
        return Lines.Any(line => TieLineCurve.Distance(line, point) < 1 || TieLineCurve.Distance(line, exchanged) < 1);
    }
}

/// <summary>
/// Keeps those parts of a curve that pass the checks of <see cref="QualityFlash"/>, and turns them into what users see.
/// </summary>
/// <param name="equation">The equation of the two components.</param>
/// <param name="curve">Calculates further points.</param>
internal sealed class TieLineChecks(IMixtureEquation equation, TieLineCurve curve)
{
    private readonly StabilityTest _stability = new(equation);

    /// <summary>The parts of the curve in which every point is a real state, in the order of the curve.</summary>
    public IEnumerable<PhaseDiagramCurve> StableParts(TieLineSequence sequence)
    {
        ImmutableArray<TieLine> lines = sequence.Lines;
        bool IsPure(int i) => (i == 0 && sequence.Start == PhaseDiagramEnd.PureComponent)
            || (i == lines.Length - 1 && sequence.End == PhaseDiagramEnd.PureComponent);
        bool[] isReal = [.. lines.Select((line, i) => IsPure(i) || IsReal(line))];
        for (int first = 0; first < lines.Length; first++)
        {
            if (!isReal[first])
            {
                continue;
            }

            int last = first;
            while (last + 1 < lines.Length && isReal[last + 1])
            {
                last++;
            }

            List<TieLine> part = [.. lines[first..(last + 1)]];
            PhaseDiagramEnd start = first == 0 ? sequence.Start : ExtendTo(part, lines[first - 1], atStart: true);
            PhaseDiagramEnd end = last == lines.Length - 1 ? sequence.End : ExtendTo(part, lines[last + 1], atStart: false);
            yield return Create(new TieLineSequence([.. part], start, end));
            first = last;
        }
    }

    /// <summary>Whether liquid and vapour are what the mixture really forms.</summary>
    private bool IsReal(TieLine line) => new QualityFlash(equation, line.X.Mixture.Composition).IsRealState(line.ToPhasePair());

    /// <summary>Adds the last point that still passes the checks, and returns the reason why the next one does not.</summary>
    /// <param name="part">The points so far.</param>
    /// <param name="failed">The next point of the curve, which does not pass.</param>
    /// <param name="atStart">Whether it lies before the first point. Otherwise it lies behind the last one.</param>
    private PhaseDiagramEnd ExtendTo(List<TieLine> part, TieLine failed, bool atStart)
    {
        // So many halvings make a step shorter than 1e-7 of the longest one. Their number is fixed, because next to a critical point the
        // solver is not exact enough to make the distance itself so small.
        const int Halvings = 24;
        TieLine lastGood = atStart ? part[0] : part[^1];
        (TieLine good, TieLine bad) = (lastGood, failed);
        for (int i = 0; i < Halvings && curve.Between(good, bad, 0.5) is { } middle; i++)
        {
            (good, bad) = IsReal(middle) ? (middle, bad) : (good, middle);
        }

        if (good != lastGood)
        {
            part.Insert(atStart ? 0 : part.Count, good);
        }

        return _stability.FindBetterPhases(bad.ToPhasePair()).Any() ? PhaseDiagramEnd.ThirdPhase : PhaseDiagramEnd.NotCalculated;
    }

    private PhaseDiagramCurve Create(TieLineSequence sequence)
    {
        List<(TieLine Line, PhaseDiagramPoint Point)> points =
            [.. AddSpecialPoints(WithDenserLiquid(sequence.Lines)).Select(line => (line, PointOf(line)))];
        if (sequence.Start == PhaseDiagramEnd.PureComponent)
        {
            points[0] = (points[0].Line, WithoutTraces(points[0].Point));
        }

        if (sequence.End == PhaseDiagramEnd.PureComponent)
        {
            points[^1] = (points[^1].Line, WithoutTraces(points[^1].Point));
        }

        if (sequence.Start == PhaseDiagramEnd.CriticalPoint)
        {
            points.Insert(0, (points[0].Line, CriticalPointBehind(points[1].Line, points[0].Line)));
        }

        if (sequence.End == PhaseDiagramEnd.CriticalPoint)
        {
            points.Add((points[^1].Line, CriticalPointBehind(points[^2].Line, points[^1].Line)));
        }

        TieLine[] lines = [.. points.Select(point => point.Line)];
        return new PhaseDiagramCurve(
            [.. points.Select(point => point.Point)],
            sequence.Start,
            sequence.End,
            (index, axis, value) => Refine(lines[index], lines[index + 1], axis, value));
    }

    /// <summary>
    /// The liquid is the denser phase where both differ most. It keeps its name along the whole part, also where the vapour is so
    /// compressed that it would sink to the bottom.
    /// </summary>
    private static IReadOnlyList<TieLine> WithDenserLiquid(ImmutableArray<TieLine> lines)
    {
        TieLine clearest = lines.MaxBy(line => Math.Abs(Math.Log(line.X.MassDensity / line.Y.MassDensity)))!;
        return clearest.X.MassDensity >= clearest.Y.MassDensity ? lines : [.. lines.Select(line => line.Exchanged())];
    }

    /// <summary>
    /// Adds azeotropes, and the points at which the fraction in one of the phases turns back. Without the latter, a search for a
    /// fraction close to such an extreme would miss both of its points.
    /// </summary>
    private IEnumerable<TieLine> AddSpecialPoints(IReadOnlyList<TieLine> lines)
    {
        yield return lines[0];
        for (int i = 1; i < lines.Count; i++)
        {
            (TieLine before, TieLine after) = (lines[i - 1], lines[i]);
            foreach (TieLine special in SpecialPointsBetween(before, after)
                .OfType<TieLine>()
                .Where(IsReal)
                .OrderBy(line => TieLineCurve.Distance(line, before)))
            {
                yield return special;
            }

            yield return after;
        }
    }

    private IEnumerable<TieLine?> SpecialPointsBetween(TieLine before, TieLine after)
    {
        if (Enrichment(before) * Enrichment(after) < 0)
        {
            yield return curve.FindBetween(before, after, Enrichment);
        }

        foreach (int fraction in new[] { TieLine.FractionOfX, TieLine.FractionOfY })
        {
            if (curve.FindTurningPoint(before, after, fraction) is { } turn && Exceeds(turn, before) && Exceeds(turn, after))
            {
                yield return turn;
            }

            // The fraction of an almost pure phase is constant except for its rounding, which has many extremes.
            bool Exceeds(TieLine turn, TieLine neighbour)
            {
                const double Rounding = 1e-14;
                return Math.Abs(turn.Coordinates[fraction] - neighbour.Coordinates[fraction]) > Rounding;
            }
        }
    }

    /// <summary>
    /// How much more the first component goes into the vapour than the second one, as the logarithm of the ratio of both K. It is zero at
    /// an azeotrope.
    /// </summary>
    private static double Enrichment(TieLine line) => line.Coordinates[0] - line.Coordinates[1];

    private PhaseDiagramPoint Refine(TieLine first, TieLine second, PhaseDiagramAxis axis, double value)
    {
        Func<TieLine, double> condition = axis switch
        {
            PhaseDiagramAxis.Temperature => line => Math.Log(line.Temperature / value),
            PhaseDiagramAxis.Pressure => line => Math.Log(line.Pressure / value),
            PhaseDiagramAxis.LiquidFraction => line => line.Coordinates[TieLine.FractionOfX] - value,
            _ => line => line.Coordinates[TieLine.FractionOfY] - value,
        };
        return curve.FindBetween(first, second, condition) is { } found && IsReal(found)
            ? PointOf(found)
            : throw new SolutionNotFoundException(
                $"The point of the phase diagram with {axis} = {value} could not be calculated. It is very close to a critical point or "
                + $"to a pure component, or it does not pass the checks.");
    }

    private static PhaseDiagramPoint PointOf(TieLine line)
    {
        const double SameRatio = 1e-9;
        return new PhaseDiagramPoint(
            line.Temperature,
            line.Pressure,
            line.X.Mixture.Composition,
            line.Y.Mixture.Composition,
            line.X.Density,
            line.Y.Density,
            Math.Abs(Enrichment(line)) < SameRatio);
    }

    private static PhaseDiagramPoint WithoutTraces(PhaseDiagramPoint point)
    {
        Composition pure = Composition.OfOne(point.Liquid[0] > point.Liquid[1] ? 0 : 1, 2);
        return point with { Liquid = pure, Vapour = pure, IsAzeotrope = false };
    }

    /// <summary>
    /// The critical point, from the last two points before it. Behind it, the curve would go on with the same phases in each other's
    /// place. So the averages of both phases are even functions of their difference, and their first terms are a constant and a square.
    /// </summary>
    private static PhaseDiagramPoint CriticalPointBehind(TieLine further, TieLine closer)
    {
        int coordinate = Enumerable.Range(0, TieLine.DifferenceCount).MaxBy(i => Math.Abs(closer.Coordinates[i]));
        double ratio = closer.Coordinates[coordinate] / further.Coordinates[coordinate];
        double weight = ratio * ratio / (1 - ratio * ratio);
        double Extrapolate(Func<TieLine, double> average) => average(closer) + weight * (average(closer) - average(further));

        double fraction = Extrapolate(line => 0.5 * (line.Coordinates[TieLine.FractionOfX] + line.Coordinates[TieLine.FractionOfY]));
        fraction = Math.Clamp(fraction, 0, 1); // It can be a little outside next to the critical point of a pure component.
        double density = Extrapolate(line => 0.5 * (line.X.Density + line.Y.Density));
        var composition = new Composition(fraction, 1 - fraction);
        return new PhaseDiagramPoint(
            Extrapolate(line => line.Temperature), Extrapolate(line => line.Pressure), composition, composition, density, density);
    }
}
