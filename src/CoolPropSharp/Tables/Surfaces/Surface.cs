using System.Collections.Frozen;
using System.Collections.Immutable;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// The tables with which all properties are found from one pair of properties, for example from pressure and enthalpy.
/// </summary>
/// <param name="Kind">The pair of properties.</param>
/// <param name="Regions">The regions, each with its own tables. The first one that contains a point is used.</param>
internal sealed record Surface(SurfaceKind Kind, ImmutableArray<TabulatedRegion> Regions)
{
    /// <summary>Returns the point with these coordinates, or null when no region contains it.</summary>
    public SurfacePoint? Find(double primary, double secondary)
    {
        foreach (TabulatedRegion region in Regions)
        {
            if (region.Find(primary, secondary) is { } point)
            {
                return point;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a point that no region contains has a region on either side. Close to the critical point the saturation curve of a blend
    /// jumps, and the borders are smooth curves beside it.
    /// </summary>
    public bool IsBetweenBorders(double primary, double secondary)
    {
        (double Lower, double Upper)[] borders =
        [
            .. Regions
                .Where(region => region.Region.Primary.Contains(primary))
                .Select(region => region.Region.BordersAt(primary)),
        ];
        return Array.Exists(borders, border => border.Upper < secondary)
            && Array.Exists(borders, border => border.Lower > secondary);
    }
}

/// <summary>A region with one table per property.</summary>
/// <param name="Region">The region.</param>
/// <param name="Across">The nodes between its borders.</param>
/// <param name="Along">The nodes in the direction of the primary coordinate.</param>
/// <param name="Tables">The tables.</param>
internal sealed record TabulatedRegion(
    Region Region, NodeLine Across, NodeLine Along, FrozenDictionary<Property, DecomposedTable> Tables)
{
    /// <summary>Returns the point with these coordinates, or null when it is outside of the region.</summary>
    public SurfacePoint? Find(double primary, double secondary) => Region.Locate(primary, secondary) is { } position
        ? new SurfacePoint(this, Across.Locate(position.Across), Along.Locate(position.Along))
        : null;

    /// <summary>Returns the first node between the borders, at any value of the primary coordinate.</summary>
    /// <returns>Its secondary coordinate and the point itself.</returns>
    public (double Secondary, SurfacePoint Point) FirstNodeAt(double primary)
    {
        var position = new UnitPoint(Region.Primary.ToUnit(primary), Across[0]);
        return (Region.At(position).Secondary,
            new SurfacePoint(this, Across.Locate(position.Across), Along.Locate(position.Along)));
    }
}

/// <summary>A point on a surface.</summary>
/// <param name="Region">The region it lies in.</param>
/// <param name="Across">Its cell between the borders.</param>
/// <param name="Along">Its cell in the direction of the primary coordinate.</param>
internal readonly record struct SurfacePoint(TabulatedRegion Region, CellPosition Across, CellPosition Along)
{
    /// <summary>Whether there is a table for a property.</summary>
    public bool Has(Property property) => Region.Tables.ContainsKey(property);

    /// <summary>Interpolates a property that has a table.</summary>
    public double this[Property property] => Region.Tables[property].At(Across, Along);
}
