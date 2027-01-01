namespace CoolPropSharp;

/// <summary>The parts of which many correlations for viscosity and thermal conductivity are the sum.</summary>
/// <param name="Dilute">Value in the limit of zero density. It depends on temperature alone.</param>
/// <param name="InitialDensity">
/// Contribution of collisions between three molecules, proportional to density. Always 0 for the conductivity, where it
/// is a part of <paramref name="Residual"/>.
/// </param>
/// <param name="Residual">Contribution at higher densities.</param>
/// <param name="Critical">Enhancement near the critical point. Always 0 for the viscosity.</param>
/// <remarks>All parts have the unit of the property: Pa·s or W/(m·K).</remarks>
public readonly record struct TransportContributions(
    double Dilute, double InitialDensity, double Residual, double Critical)
{
    /// <summary>The property itself.</summary>
    public double Total => Dilute + InitialDensity + Residual + Critical;
}
