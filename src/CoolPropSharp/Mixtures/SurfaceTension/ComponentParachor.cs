using CoolPropSharp.Data;
using CoolPropSharp.PureFluids;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures.SurfaceTension;

/// <summary>
/// The parachor of a component, calculated from the surface tension and the saturated densities of the pure fluid. It hardly
/// depends on the temperature.
/// </summary>
/// <param name="identity">Names the fluid.</param>
/// <param name="equations">Gives the densities of the pure fluid.</param>
/// <param name="surfaceTension">The curve of the pure fluid, or null when there is none.</param>
internal sealed class ComponentParachor(
    FluidIdentity identity, Lazy<PureFluidEquations> equations, SurfaceTensionData? surfaceTension)
{
    /// <summary>
    /// In units of the critical temperature. Above this temperature the parachor is that of this temperature. Closer to the
    /// critical point, it would be the quotient of two numbers that both go to zero.
    /// </summary>
    private const double HighestReducedTemperature = 0.9;

    private readonly SurfaceTensionCurve? _curve = surfaceTension is null ? null : new SurfaceTensionCurve(surfaceTension);

    public string Name => identity.Name;

    public string CasNumber => identity.CasNumber;

    /// <summary>Returns the parachor in (N/m)^(1/exponent)·m³/mol.</summary>
    /// <param name="temperature">
    /// Temperature of the mixture in K. Below the triple point of the component, where it would be solid, the parachor is that of
    /// the triple point.
    /// </param>
    /// <param name="exponent">The power of the density to which the surface tension is proportional.</param>
    /// <exception cref="PropertyNotAvailableException">There is no surface tension curve for this fluid.</exception>
    public double At(double temperature, double exponent)
    {
        SurfaceTensionCurve curve = _curve ?? throw new PropertyNotAvailableException(
            $"The surface tension of the mixture needs that of each pure component, but there is no equation for {Name}.");
        FluidLimits limits = equations.Value.Limits;
        double ofParachor = Math.Clamp(
            temperature, limits.TripleTemperature, HighestReducedTemperature * limits.CriticalTemperature);
        SaturatedPhases phases = equations.Value.Saturation.AtTemperature(ofParachor);
        return Math.Pow(curve.At(ofParachor), 1 / exponent) / (phases.Liquid.Density - phases.Vapour.Density);
    }
}
