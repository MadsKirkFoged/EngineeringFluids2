namespace CoolPropSharp.Tables.Grids;

/// <summary>Calculates the table of saturated liquid and vapour.</summary>
internal static class SaturationTableBuilder
{
    /// <summary>Number of pressures. It does not depend on the grid.</summary>
    private const int PointCount = 1000;

    /// <summary>
    /// The regular points end a little below the critical pressure, because heat capacities become infinite there.
    /// </summary>
    private const double HighestRegularPressure = 0.9999;

    /// <exception cref="SolutionNotFoundException">The source has almost no saturated states.</exception>
    public static SaturationTable Create(FluidModel source, TableLimits limits)
    {
        double[] pressures = Pressures(limits);
        var points = new (double[] Liquid, double[] Vapour)?[PointCount];
        Parallel.For(0, PointCount - 1, i => points[i] = RegularPoint(source, pressures[i]));
        points[^1] = CriticalPoint(source, limits);

        // Where a state cannot be found, the neighbours take over.
        int[] known = [.. Enumerable.Range(0, PointCount).Where(i => points[i] is not null)];
        const int Fewest = 4;
        if (known.Length < Fewest)
        {
            throw new SolutionNotFoundException($"The saturation curve of {source.Name} cannot be calculated.");
        }

        double[] knownPressures = [.. known.Select(i => pressures[i])];
        return new SaturationTable(
            new SaturatedPhaseTable(knownPressures, Columns([.. known.Select(i => points[i]!.Value.Liquid)])),
            new SaturatedPhaseTable(knownPressures, Columns([.. known.Select(i => points[i]!.Value.Vapour)])));
    }

    /// <summary>The pressures in Pa. All but the last one have the same ratio.</summary>
    private static double[] Pressures(TableLimits limits)
    {
        double lowest = Math.Log(limits.LowestPressure);
        double highest = Math.Log(HighestRegularPressure * limits.CriticalPressure);
        return
        [
            limits.LowestPressure, // Not rounded, so that it does not lie below the triple point.
            .. Enumerable.Range(1, PointCount - 2).Select(i => Math.Exp(lowest + (highest - lowest) / (PointCount - 1) * i)),
            limits.CriticalPressure,
        ];
    }

    private static (double[] Liquid, double[] Vapour)? RegularPoint(FluidModel source, double pressure)
    {
        try
        {
            return (
                ValuesOf(source.StateAt(Property.Pressure, pressure, Property.MolarQuality, 0)),
                ValuesOf(source.StateAt(Property.Pressure, pressure, Property.MolarQuality, 1)));
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    /// <summary>
    /// At the critical point liquid and vapour are the same. For some blends the curve of the vapour ends a few pascals below it,
    /// and only that of the liquid reaches it.
    /// </summary>
    private static (double[] Liquid, double[] Vapour)? CriticalPoint(FluidModel source, TableLimits limits) =>
        CriticalPoint(source, limits, quality: 1) ?? CriticalPoint(source, limits, quality: 0);

    private static (double[] Liquid, double[] Vapour)? CriticalPoint(FluidModel source, TableLimits limits, double quality)
    {
        try
        {
            FluidState state = source.StateAt(Property.Pressure, limits.CriticalPressure, Property.MolarQuality, quality);
            double[] values = [.. SaturatedPhaseTable.StoredProperties.Select(
                property => HasFiniteValueAtCriticalPoint(property) ? state[property] : double.NaN)];
            return (values, values);
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    private static bool HasFiniteValueAtCriticalPoint(Property property) => property
        is Property.Temperature
        or Property.MolarDensity
        or Property.MolarEnthalpy
        or Property.MolarEntropy
        or Property.MolarInternalEnergy;

    private static double[] ValuesOf(FluidState state) =>
    [
        .. SaturatedPhaseTable.StoredProperties.Select(property => UniformTable.TransportProperties.Contains(property)
            ? UniformTableBuilder.ValueOrNaN(state, property)
            : state[property]),
    ];

    /// <summary>Turns one array per pressure into one array per property.</summary>
    private static Dictionary<Property, double[]> Columns(double[][] points) => SaturatedPhaseTable.StoredProperties
        .Select((property, i) => (property, column: Array.ConvertAll(points, point => point[i])))
        .ToDictionary(pair => pair.property, pair => pair.column);
}
