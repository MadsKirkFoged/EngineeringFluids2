namespace CoolPropSharp;

/// <summary>
/// The parameters with which a multi-fluid equation, such as GERG-2008, describes how two components influence each other.
/// </summary>
/// <remarks>
/// The first four change the reducing temperature and the reducing molar volume of the mixture. With 1 for all four and
/// without a departure function, the pair follows the simplest mixing rule, that of Lorentz and Berthelot. See section 2 of
/// docs/behaviour/08.
/// </remarks>
public sealed record BinaryInteraction
{
    /// <summary>beta_T. It depends on the order of the two components.</summary>
    public required double TemperatureBeta { get; init; }

    /// <summary>gamma_T.</summary>
    public required double TemperatureGamma { get; init; }

    /// <summary>beta_v. It depends on the order of the two components.</summary>
    public required double VolumeBeta { get; init; }

    /// <summary>gamma_v.</summary>
    public required double VolumeGamma { get; init; }

    /// <summary>F, the factor of the departure function. With 0 there is no departure function.</summary>
    public double DepartureFactor { get; init; }

    /// <summary>Name of the departure function in the data, or null when there is none.</summary>
    public string? DepartureFunction { get; init; }

    /// <summary>
    /// The rule that estimated these parameters because there are no fitted ones, or null if this is not an estimate.
    /// </summary>
    public InteractionEstimate? Estimate { get; internal init; }

    /// <summary>The same interaction with the two components in the opposite order.</summary>
    public BinaryInteraction Reversed() => this with
    {
        TemperatureBeta = 1 / TemperatureBeta,
        VolumeBeta = 1 / VolumeBeta,
    };
}
