using System.Collections.Immutable;

namespace CoolPropSharp;

/// <summary>
/// The border of the region in which a mixture of given composition splits into liquid and vapour.
/// </summary>
/// <remarks>
/// The points start on the dew line at low pressure, pass the critical point and end on the bubble line. A mixture has two
/// different lines, because it does not boil at a single temperature as a pure fluid does.
/// <para>
/// Every point is an exact equilibrium of the mixture and the first trace of a second phase. Whether a third phase would be
/// more stable is not tested. This happens mostly at low temperatures, where two liquids form.
/// </para>
/// </remarks>
public sealed class PhaseEnvelope
{
    private readonly Refinement _refine;

    /// <param name="points">At least one point, in the order of the curve.</param>
    /// <param name="isClosed">Whether the curve came back to the pressure at which it started.</param>
    /// <param name="refine">Calculates points between those of the list.</param>
    internal PhaseEnvelope(ImmutableArray<PhaseEnvelopePoint> points, bool isClosed, Refinement refine)
    {
        Points = points;
        IsClosed = isClosed;
        _refine = refine;
        Cricondentherm = points.MaxBy(point => point.Temperature)!;
        Cricondenbar = points.MaxBy(point => point.Pressure)!;
    }

    /// <summary>Calculates the point between two neighbours of the list that has a given temperature or pressure.</summary>
    /// <param name="index">The number of the first neighbour.</param>
    /// <param name="property">Temperature or pressure.</param>
    /// <param name="value">Its value, in K or Pa. It lies between those of the two neighbours.</param>
    internal delegate PhaseEnvelopePoint Refinement(int index, Property property, double value);

    /// <summary>The points in the order of the curve.</summary>
    public IReadOnlyList<PhaseEnvelopePoint> Points { get; }

    /// <summary>
    /// Whether the curve came back to the pressure at which it started. The lines of some mixtures never do, because two
    /// liquids form at high pressure.
    /// </summary>
    public bool IsClosed { get; }

    /// <summary>The point with the highest temperature. Above it, no pressure makes the mixture split.</summary>
    public PhaseEnvelopePoint Cricondentherm { get; }

    /// <summary>The point with the highest pressure. Above it, no temperature makes the mixture split.</summary>
    public PhaseEnvelopePoint Cricondenbar { get; }

    /// <summary>
    /// Calculates all points of the curve that have a given temperature or pressure, for example the dew point and the bubble
    /// point at a pressure. They are exact and not interpolated.
    /// </summary>
    /// <param name="property">Temperature in K or pressure in Pa.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The points in the order of the curve. The list is empty if the curve does not reach the value.</returns>
    /// <exception cref="ArgumentException">The property is another one.</exception>
    /// <exception cref="SolutionNotFoundException">A point is too close to a critical point to be calculated.</exception>
    public IReadOnlyList<PhaseEnvelopePoint> FindPoints(Property property, double value)
    {
        if (property is not (Property.Temperature or Property.Pressure))
        {
            throw new ArgumentException($"A phase envelope can be searched for a temperature or a pressure, not for {property}.");
        }

        double ValueOf(PhaseEnvelopePoint point) => property == Property.Temperature ? point.Temperature : point.Pressure;
        var found = new List<PhaseEnvelopePoint>();
        for (int i = 0; i < Points.Count; i++)
        {
            double here = ValueOf(Points[i]);
            if (here == value)
            {
                found.Add(Points[i]);
            }
            else if (i + 1 < Points.Count && (here - value) * (ValueOf(Points[i + 1]) - value) < 0)
            {
                found.Add(_refine(i, property, value));
            }
        }

        return found;
    }
}

/// <summary>
/// A condition at which the first trace of a second phase appears in a mixture: a dew point or a bubble point.
/// </summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="MolarDensity">Density in mol/m³ of the phase that has the composition of the mixture.</param>
/// <param name="IncipientMolarDensity">Density in mol/m³ of the phase that is about to form.</param>
/// <param name="IncipientComposition">Composition of the phase that is about to form.</param>
/// <param name="IsBubblePoint">Whether bubbles form in a liquid. Otherwise drops form in a vapour.</param>
public sealed record PhaseEnvelopePoint(
    double Temperature,
    double Pressure,
    double MolarDensity,
    double IncipientMolarDensity,
    Composition IncipientComposition,
    bool IsBubblePoint);
