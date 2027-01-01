using System.Collections.Immutable;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Everything that decides the numbers in the tables of one surface, before they are calculated.</summary>
/// <param name="Source">The model that the tables are calculated from.</param>
/// <param name="Kind">The coordinates.</param>
/// <param name="Regions">The regions.</param>
/// <param name="Properties">The properties that get a table.</param>
/// <param name="Across">The nodes between the borders of each region.</param>
/// <param name="Along">The nodes along each region.</param>
/// <param name="Rank">Number of terms of each table.</param>
internal sealed record SurfacePlan(
    SurfaceSource Source,
    SurfaceKind Kind,
    ImmutableArray<Region> Regions,
    ImmutableArray<Property> Properties,
    NodeLine Across,
    NodeLine Along,
    int Rank)
{
    /// <summary>Plans a surface.</summary>
    /// <exception cref="UnsupportedInputException">The source has no surface of this kind.</exception>
    public static SurfacePlan Create(SurfaceSource source, SurfaceKind kind, SurfaceOptions options) => new(
        source,
        kind,
        source.RegionsFor(kind, options.MinimumPressure ?? source.LowestPressure),
        [.. kind.Tabulated.Where(property => IsAvailable(source, property))],
        NodeLine.DenseAtBorders(options.NodesAcross),
        NodeLine.Even(options.NodesAlong),
        options.Rank);

    /// <summary>
    /// Some fluids have no equation for viscosity or thermal conductivity, or none for the whole range. Then there is no table.
    /// </summary>
    private static bool IsAvailable(SurfaceSource source, Property property)
    {
        if (property is not (Property.Viscosity or Property.ThermalConductivity))
        {
            return true;
        }

        // A liquid far from all limits, for which every equation gives a value.
        const double ReducedTemperature = 0.85;
        const double ReducedPressure = 0.5;
        try
        {
            FluidState liquid = source.Model.StateAt(
                Property.Temperature, ReducedTemperature * source.CriticalTemperature,
                Property.Pressure, ReducedPressure * source.CriticalPressure);
            return double.IsFinite(liquid[property]) && source.IsKnownEverywhere(property);
        }
        catch (FluidPropertyException)
        {
            return false;
        }
    }
}
