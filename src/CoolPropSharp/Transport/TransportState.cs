using System.Runtime.CompilerServices;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Transport;

/// <summary>The condition of a fluid in one phase, as the transport correlations see it.</summary>
/// <param name="equations">The fluid and its models.</param>
/// <param name="uniform">Its thermodynamic properties.</param>
/// <param name="pressure">
/// Pressure of the state in Pa. For a saturated phase this is the saturation pressure, which is more exact than the
/// pressure that the equation of state gives for a rounded density.
/// </param>
internal sealed class TransportState(TransportEquations equations, HomogeneousState uniform, double pressure)
{
    /// <summary>Null as long as nobody has asked for it. Several threads can ask at once, so it is replaced in one step.</summary>
    private StrongBox<double>? _viscosity;

    public TransportFluid Fluid => equations.Fluid;

    /// <summary>The thermodynamic properties.</summary>
    public HomogeneousState Uniform => uniform;

    /// <summary>In K.</summary>
    public double Temperature => uniform.Temperature;

    /// <summary>In Pa.</summary>
    public double Pressure => pressure;

    /// <summary>In mol/m³.</summary>
    public double MolarDensity => uniform.Density;

    /// <summary>In kg/m³.</summary>
    public double MassDensity => uniform.Density * Fluid.MolarMass;

    /// <summary>(dp/dT) at constant density, in Pa/K.</summary>
    public double PressurePerTemperature => uniform.GradientOf(Property.Pressure).X;

    /// <summary>(dp/drho) at constant temperature, in Pa·m³/mol.</summary>
    public double PressurePerDensity => uniform.GradientOf(Property.Pressure).Y;

    /// <summary>(dp/drho) at the same density, but at another temperature in K. In Pa·m³/mol.</summary>
    public double PressurePerDensityAt(double temperature) =>
        Fluid.IsothermAt(temperature).PressureAt(uniform.Density).First;

    /// <summary>In Pa·s. It is calculated only once, because the conductivity often needs it too.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no model for this fluid.</exception>
    public double Viscosity => (_viscosity ??= new StrongBox<double>(equations.Viscosity.At(this))).Value;
}

/// <summary>
/// An equation for a transport property, or for a part of it. The result is in Pa·s or in W/(m·K).
/// </summary>
internal delegate double TransportCorrelation(TransportState state);
