using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Searches among the stable states along a line of constant temperature or pressure for one that has a given property. This is
/// slow, because every state is found anew. But it needs no start, and it does not follow phases that are not stable.
/// </summary>
internal static class StableStateSearch
{
    /// <summary>Finds a state.</summary>
    /// <param name="points">Pressures or temperatures in the order of the line.</param>
    /// <param name="stateAt">The stable state at a point, or null if none was found.</param>
    /// <param name="property">Molar density, enthalpy, entropy or internal energy, or the mass quality.</param>
    /// <param name="value">Its wanted value.</param>
    /// <param name="tolerance">The largest error of the property, relative to its value plus 1 in its unit.</param>
    /// <returns>The state, or null if there is none.</returns>
    public static StableState? Find(
        IEnumerable<double> points, Func<double, StableState?> stateAt, Property property, double value, double tolerance)
    {
        const int Halvings = 10; // Every state takes long.

        // With pressure, the density of a stable state rises and its entropy falls. With temperature, it is the opposite.
        // Cold water is an exception: it expands when it is cooled, and its entropy rises with pressure.
        bool isSteady = property is Property.MolarDensity or Property.MolarEntropy;
        var threePhases = new ThreePhaseLine();
        var search = new RootSearch(
            DifferenceAt,
            (_, difference) => Math.Abs(difference) <= tolerance * (Math.Abs(value) + 1),
            Halvings);

        double? root = property switch
        {
            Property.MolarDensity => search.AmongSteady(points),
            Property.MolarEntropy => search.AmongSteady(points) ?? SearchBetweenNeighbours(search, points),
            _ => search.Among(points),
        };
        return root is { } found ? stateAt(found) : null;

        double DifferenceAt(double point)
        {
            if (threePhases.Contains(point) || stateAt(point) is not { } state)
            {
                return double.NaN;
            }

            double difference = state[property] - value;
            if (isSteady)
            {
                threePhases.Examine(point, state, difference);
            }

            return difference;
        }
    }

    /// <summary>Searches wherever a function has different signs at two points that follow each other.</summary>
    private static double? SearchBetweenNeighbours(RootSearch search, IEnumerable<double> points)
    {
        CurvePoint[] values = [.. points.Select(point => new CurvePoint(point, search.ValueAt(point)))];
        return values.Zip(values.Skip(1))
            .Where(pair => pair.First.Y * pair.Second.Y <= 0)
            .Select(pair => search.AmongSteady([pair.First, pair.Second]))
            .FirstOrDefault(root => root is not null);
    }
}
