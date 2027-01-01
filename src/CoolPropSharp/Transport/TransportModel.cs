namespace CoolPropSharp.Transport;

/// <summary>A complete model for the viscosity in Pa·s or the thermal conductivity in W/(m·K) of a fluid.</summary>
internal abstract class TransportModel
{
    /// <summary>Returns the property.</summary>
    public abstract double At(TransportState state);
}

/// <summary>A model in one piece.</summary>
internal sealed class UndividedModel(TransportCorrelation correlation) : TransportModel
{
    /// <inheritdoc/>
    public override double At(TransportState state) => correlation(state);
}

/// <summary>A model that is a sum of separate contributions.</summary>
/// <param name="dilute">Limit of zero density.</param>
/// <param name="initialDensity">Part that is proportional to density, or null if there is none.</param>
/// <param name="residual">Part at higher densities.</param>
/// <param name="critical">Enhancement near the critical point, or null if there is none.</param>
internal sealed class SumOfContributions(
    TransportCorrelation dilute,
    TransportCorrelation? initialDensity,
    TransportCorrelation residual,
    TransportCorrelation? critical) : TransportModel
{
    /// <inheritdoc/>
    public override double At(TransportState state) => ContributionsAt(state).Total;

    /// <summary>Returns the contributions separately.</summary>
    public TransportContributions ContributionsAt(TransportState state) => new(
        dilute(state),
        initialDensity?.Invoke(state) ?? 0,
        residual(state),
        critical?.Invoke(state) ?? 0);

    /// <summary>Returns the limit of zero density alone.</summary>
    public double DiluteAt(TransportState state) => dilute(state);

    /// <summary>
    /// Returns the part that comes from the density, without the enhancement near the critical point. The method of
    /// corresponding states takes this part from a reference fluid.
    /// </summary>
    public double BackgroundAt(TransportState state) => (initialDensity?.Invoke(state) ?? 0) + residual(state);
}
