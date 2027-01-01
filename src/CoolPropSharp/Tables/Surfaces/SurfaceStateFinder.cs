namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Finds a state: next to the critical point, on the saturation curve or on a surface.</summary>
/// <remarks>
/// A state in the small gaps between the regions of a surface is calculated with the equations, like those next to the critical point.
/// </remarks>
/// <param name="source">The model that the tables are calculated from.</param>
/// <param name="surfaces">The tables.</param>
/// <param name="patch">The box around the critical point, or null when there is none.</param>
internal sealed class SurfaceStateFinder(SurfaceSource source, SurfaceSet surfaces, Lazy<CriticalPatch?> patch)
{
    /// <summary>
    /// The vapour quality of a saturated state may be so much outside of the range from 0 to 1 because of rounding
    /// errors.
    /// </summary>
    private const double QualityTolerance = 1e-9;

    /// <summary>The same as a fraction of the density.</summary>
    private const double DensityTolerance = 1e-10;

    /// <summary>
    /// A temperature this close to that of boiling, relative to it, counts as the same. Then only rounding errors would
    /// decide between liquid and vapour.
    /// </summary>
    private const double TemperatureTolerance = 1e-9;

    /// <summary>Finds a boiling fluid from its quality.</summary>
    /// <param name="property">Temperature or pressure.</param>
    /// <param name="value">Its value.</param>
    /// <param name="quality">Mass of the vapour divided by the total mass.</param>
    /// <exception cref="OutOfRangeException">There is no such state.</exception>
    public ISurfaceProperties FindBoiling(Property property, double value, double quality)
    {
        if (quality is not (>= 0 and <= 1))
        {
            throw new OutOfRangeException($"The vapour quality must be from 0 to 1, but is {quality}.");
        }

        SaturatedPair? pair = property == Property.Pressure
            ? source.Saturation.AtPressure(value)
            : source.Saturation.AtTemperature(value);
        return pair is null
            ? throw new OutOfRangeException($"{source.Model.Name} does not boil at {property} = {value}.")
            : new BoilingProperties(pair, quality);
    }

    /// <summary>Finds a state from a pair of properties that has tables.</summary>
    /// <param name="kind">The pair.</param>
    /// <param name="primary">Value of the first one.</param>
    /// <param name="secondary">Value of the second one.</param>
    /// <exception cref="OutOfRangeException">The tables do not contain the state.</exception>
    /// <exception cref="AmbiguousStateException">Liquid and vapour exist at this temperature and pressure.</exception>
    public ISurfaceProperties Find(SurfaceKind kind, double primary, double secondary)
    {
        if (kind != SurfaceKind.TemperatureDensity
            && patch.Value is { } box
            && box.Contains(kind, primary, secondary))
        {
            return new ModelProperties(box.StateAt(kind, primary, secondary));
        }

        SaturatedPair? pair = PairAt(kind, primary);
        if (pair is not null && FindBoiling(pair, kind, primary, secondary) is { } boiling)
        {
            return boiling;
        }

        Surface surface = surfaces[kind];
        if (surface.Find(primary, secondary) is { } point)
        {
            return new TabulatedProperties(
                source, kind, primary, secondary, point, PressureOfAlmostBoiling(pair, kind, secondary, point));
        }

        bool isBetweenRegions = kind.Primary == Property.Pressure
            && (source.IsInGapAtCriticalPressure(primary) || surface.IsBetweenBorders(primary, secondary));
        return isBetweenRegions
            ? new ModelProperties(source.StateAt(kind, primary, secondary))
            : throw new OutOfRangeException(
                $"The tables of {source.Model.Name} do not contain a state with {kind.Primary} = {primary} and "
                + $"{kind.Secondary} = {secondary}. They were made from \"{source.Name}\" for "
                + $"{source.Range}.");
    }

    /// <summary>
    /// Returns the pressure in Pa of a liquid between the saturation curve and the first node of a table, or null for all
    /// other states.
    /// </summary>
    /// <remarks>
    /// The tables contain the logarithm of the pressure. That of a cold liquid can rise a hundredfold up to the first node, and
    /// no table can follow. The pressure itself is a straight line there: see 05-S-9 in docs/DIFFERENCES.md.
    /// </remarks>
    private static double? PressureOfAlmostBoiling(
        SaturatedPair? pair, SurfaceKind kind, double density, SurfacePoint point)
    {
        if (kind != SurfaceKind.TemperatureDensity || pair?.Liquid is not { } boiling || density <= boiling.Density)
        {
            return null;
        }

        (double firstDensity, SurfacePoint first) = point.Region.FirstNodeAt(boiling.Temperature);
        return density < firstDensity
            ? boiling.Pressure + (first[Property.Pressure] - boiling.Pressure)
                * (density - boiling.Density) / (firstDensity - boiling.Density)
            : null;
    }

    /// <summary>Returns liquid and vapour at a pressure or temperature, or null where the fluid cannot boil.</summary>
    private SaturatedPair? PairAt(SurfaceKind kind, double primary) => kind.Primary == Property.Temperature
        ? primary < source.CriticalTemperature ? source.Saturation.AtTemperature(primary) : null
        : primary <= source.CriticalPressure ? source.Saturation.AtPressure(primary) : null;

    /// <summary>Returns null when the fluid does not boil.</summary>
    /// <exception cref="AmbiguousStateException">
    /// Pressure and temperature cannot tell liquid and vapour apart.
    /// </exception>
    private BoilingProperties? FindBoiling(SaturatedPair pair, SurfaceKind kind, double primary, double secondary)
    {
        switch (kind.Secondary)
        {
            case Property.Temperature:
                return secondary < pair.Liquid.Temperature * (1 - TemperatureTolerance)
                    || secondary > pair.Vapour.Temperature * (1 + TemperatureTolerance)
                    ? null
                    : throw new AmbiguousStateException(
                        $"At {secondary} K and {primary} Pa both liquid and vapour of {source.Model.Name} exist. "
                        + $"Give the vapour quality together with the pressure or the temperature.");

            case Property.MassDensity:
                return secondary >= pair.Vapour.Density * (1 - DensityTolerance)
                    && secondary <= pair.Liquid.Density * (1 + DensityTolerance)
                        ? new BoilingProperties(pair, Math.Clamp(pair.QualityAtDensity(secondary), 0, 1))
                        : null;

            default:
                double quality = pair.QualityAt(kind.Secondary, secondary);
                return pair.Vapour[kind.Secondary] > pair.Liquid[kind.Secondary]
                    && quality is >= -QualityTolerance and <= 1 + QualityTolerance
                        ? new BoilingProperties(pair, Math.Clamp(quality, 0, 1))
                        : null;
        }
    }
}
