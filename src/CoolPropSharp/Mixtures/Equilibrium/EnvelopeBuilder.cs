using System.Collections.Immutable;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Calculates the line on which a mixture begins to condense or to boil, from the dew point at a low pressure to the bubble
/// point at the same pressure.
/// </summary>
/// <param name="equation">The equation of the components.</param>
/// <param name="whole">The composition of the mixture.</param>
/// <param name="startingPressure">In Pa.</param>
internal sealed class EnvelopeBuilder(IMixtureEquation equation, Composition whole, double startingPressure)
{
    private readonly SaturationLine _line = new(equation, equation.At(whole));

    /// <summary>Calculates the line.</summary>
    /// <exception cref="SolutionNotFoundException">
    /// There is no dew point at the starting pressure, or the line cannot be followed from there.
    /// </exception>
    public PhaseEnvelope Build()
    {
        (ImmutableArray<SaturationPoint> points, bool isClosed) = new QualityFlash(equation, whole)
            .FindDewPoints(startingPressure)
            .Select(_line.StartFrom)
            .OfType<SaturationPoint>()
            .Select(Follow)
            .FirstOrDefault(line => line.Points.Length > 1);
        if (points.IsDefault)
        {
            throw new SolutionNotFoundException(
                $"The phase envelope could not be started. No dew point was found at {startingPressure} Pa, or the line "
                + $"cannot be followed from there. Try a higher {nameof(MixtureOptions.EnvelopeStartingPressure)}.");
        }

        return new PhaseEnvelope(
            [.. points.Select(point => point.ToEnvelopePoint())],
            isClosed,
            (index, property, value) => FindBetween(points[index], points[index + 1], property, value));
    }

    private (ImmutableArray<SaturationPoint> Points, bool IsClosed) Follow(SaturationPoint start)
    {
        const int MostPoints = 1000; // Usually, there are less than 100.
        double highestPressure = equation.At(whole).Limits.MaximumPressure;
        ImmutableArray<SaturationPoint>.Builder points = ImmutableArray.CreateBuilder<SaturationPoint>();
        points.Add(start);
        foreach (SaturationPoint next in _line.Follow(start).Skip(1))
        {
            SaturationPoint last = points[^1];
            if (next.Pressure < startingPressure)
            {
                if (FindPressure(last, next, startingPressure) is { } end)
                {
                    points.Add(end);
                }

                return (points.ToImmutable(), true);
            }

            foreach (SaturationPoint point in _line.PointsNearCriticalPoint(last, next).Append(next))
            {
                points.AddRange(ExtremesBetween(points[^1], point));
                points.Add(point);
            }

            if (next.Pressure > highestPressure || points.Count > MostPoints)
            {
                break;
            }
        }

        return (points.ToImmutable(), false);
    }

    /// <summary>The points at which temperature or pressure turn back, in the order of the line.</summary>
    private IEnumerable<SaturationPoint> ExtremesBetween(SaturationPoint first, SaturationPoint second)
    {
        SaturationPoint? hottest = _line.FindBetween(first, second, (_, tangent) => tangent[_line.LogTemperature]);
        SaturationPoint? highest = _line.FindBetween(first, second, _line.ChangeOfLogPressure);
        return new[] { hottest, highest }
            .OfType<SaturationPoint>()
            .OrderBy(extreme => Math.Abs(extreme.Mixture.Density - first.Mixture.Density));
    }

    private SaturationPoint? FindPressure(SaturationPoint first, SaturationPoint second, double pressure) =>
        _line.FindBetween(first, second, (point, _) => Math.Log(point.Pressure / pressure));

    private PhaseEnvelopePoint FindBetween(
        SaturationPoint first, SaturationPoint second, Property property, double value)
    {
        SaturationPoint? point = property == Property.Temperature
            ? _line.FindBetween(first, second, (candidate, _) => Math.Log(candidate.Temperature / value))
            : FindPressure(first, second, value);
        return point?.ToEnvelopePoint() ?? throw new SolutionNotFoundException(
            $"The phase envelope could not be calculated exactly at the {property} {value}. It is very close to a critical "
            + $"point there.");
    }
}
