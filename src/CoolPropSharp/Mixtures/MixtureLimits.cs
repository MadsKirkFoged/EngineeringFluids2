namespace CoolPropSharp.Mixtures;

/// <summary>The range of the equations for one composition.</summary>
/// <remarks>
/// A search may leave it, because the way to a solution can lead through states that are out of range. Only the result is
/// checked, and only if <see cref="MixtureOptions.CheckLimits"/> is set. The original also checks on the way, and
/// therefore finds no critical point with GERG-2008 (08-14.2).
/// </remarks>
/// <param name="MinimumTemperature">In K. Searches start here.</param>
/// <param name="MaximumTemperature">In K. Searches end here.</param>
/// <param name="MinimumPressure">In Pa. Searches start here. Positive, also for equations without a triple point.</param>
/// <param name="MaximumPressure">In Pa. Searches end here.</param>
/// <param name="IsTemperatureEnforced">
/// Whether a result outside the two temperatures is refused. This is so for the GERG equations and AGA 8. For the others the
/// temperatures are only bounds for searches.
/// </param>
internal readonly record struct MixtureLimits(
    double MinimumTemperature,
    double MaximumTemperature,
    double MinimumPressure,
    double MaximumPressure,
    bool IsTemperatureEnforced = false);
