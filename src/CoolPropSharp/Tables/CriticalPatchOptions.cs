namespace CoolPropSharp;

/// <summary>
/// What a <see cref="SurfaceModel"/> does close to the critical point. Properties change so steeply there that tables
/// are inaccurate, so the states in a small box around the point are calculated with the equations themselves.
/// </summary>
public sealed record CriticalPatchOptions
{
    /// <summary>How the size of the box is found. (mode)</summary>
    public CriticalPatchMode Mode { get; init; } = CriticalPatchMode.Automatic;

    /// <summary>
    /// The model that calculates the states in the box, or null for the one that the tables are made from. (source)
    /// </summary>
    public FluidModel? Source { get; init; }

    /// <summary>
    /// The box, or null. With <see cref="CriticalPatchMode.Automatic"/> it replaces the search for the right size, with
    /// <see cref="CriticalPatchMode.Fixed"/> it replaces the default box. (bbox)
    /// </summary>
    public CriticalPatchBox? Box { get; init; }

    /// <exception cref="InvalidTableOptionsException">The box has no area.</exception>
    internal void Validate() => SurfaceOptions.Require(
        Box is not { } box || box.IsValid, $"The box around the critical point must have ascending, positive limits.");
}

/// <summary>How the size of the box around the critical point is found.</summary>
public enum CriticalPatchMode
{
    /// <summary>The box is as small as the accuracy of the tables around it permits.</summary>
    Automatic,

    /// <summary>There is no box. States close to the critical point come from the tables or are out of range.</summary>
    Off,

    /// <summary>The box is <see cref="CriticalPatchOptions.Box"/>, or <see cref="CriticalPatchBox.Default"/>.</summary>
    Fixed,
}

/// <summary>A box around the critical point. All limits are multiples of the critical values.</summary>
/// <param name="LowestTemperature">Lowest temperature divided by the critical temperature.</param>
/// <param name="HighestTemperature">Highest temperature divided by the critical temperature.</param>
/// <param name="LowestPressure">Lowest pressure divided by the critical pressure.</param>
/// <param name="HighestPressure">Highest pressure divided by the critical pressure.</param>
public sealed record CriticalPatchBox(
    double LowestTemperature, double HighestTemperature, double LowestPressure, double HighestPressure)
{
    /// <summary>5 % around the critical temperature and from 75 % to 115 % of the critical pressure.</summary>
    public static CriticalPatchBox Default { get; } = new(0.95, 1.05, 0.75, 1.15);

    internal bool IsValid =>
        LowestTemperature > 0 && LowestTemperature < HighestTemperature && double.IsFinite(HighestTemperature)
        && LowestPressure > 0 && LowestPressure < HighestPressure && double.IsFinite(HighestPressure);
}
