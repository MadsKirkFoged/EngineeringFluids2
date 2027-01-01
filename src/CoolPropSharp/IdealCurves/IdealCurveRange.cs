namespace CoolPropSharp.IdealCurves;

/// <summary>Where an <see cref="IdealCurve"/> ends.</summary>
/// <remarks>
/// The upper limits of the equation of state do not count, because these curves are drawn to see what happens beyond them. For
/// the same reason, freezing is not considered. Besides, most fluids have no equation for it.
/// </remarks>
internal sealed record IdealCurveRange
{
    private const double HighestReducedPressure = 1000; // as in the original

    /// <summary>
    /// In K. The search for the first point of the curve begins here. For a mixture this is the highest one of its components.
    /// </summary>
    public required double CriticalTemperature { get; init; }

    /// <summary>In Pa. An approximate value is enough.</summary>
    public required double CriticalPressure { get; init; }

    /// <summary>In K, usually that of the triple point.</summary>
    public required double MinimumTemperature { get; init; }

    /// <summary>In mol/m³. The equation of state has no meaning above it.</summary>
    public required double MaximumDensity { get; init; }

    /// <summary>Whether the fluid is stable as a single phase at a point.</summary>
    public required Func<IdealCurvePoint, bool> IsUniform { get; init; }

    /// <summary>Whether a point is a real state of the fluid.</summary>
    public bool Contains(IdealCurvePoint point) =>
        point.Temperature >= MinimumTemperature
        && point.MolarDensity <= MaximumDensity
        && point.Pressure > 0
        && point.Pressure <= HighestReducedPressure * CriticalPressure
        && IsUniform(point);

    /// <summary>Whether a pure fluid is uniform at a temperature and a density. Otherwise it boils.</summary>
    /// <param name="pureFluid">The fluid.</param>
    /// <param name="criticalTemperature">In K. Above it nothing has to be calculated.</param>
    /// <param name="point">The temperature and the density.</param>
    public static bool IsUniformIn(FluidModel pureFluid, double criticalTemperature, IdealCurvePoint point) =>
        point.Temperature >= criticalTemperature
        || IsPossible(() => pureFluid.StateAt(
            Property.Temperature, point.Temperature, Property.MolarDensity, point.MolarDensity).VapourQuality is null);

    /// <summary>Whether a search finds a uniform state. If it finds no state at all, there is none.</summary>
    public static bool IsPossible(Func<bool> isUniform)
    {
        try
        {
            return isUniform();
        }
        catch (FluidPropertyException)
        {
            return false;
        }
    }
}
