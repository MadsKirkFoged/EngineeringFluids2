using CoolPropSharp.Helmholtz;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.Transport;

/// <summary>What the transport correlations need to know about a fluid, besides its state.</summary>
/// <param name="Name">Canonical name, for error messages.</param>
/// <param name="Equation">The equation of state.</param>
/// <param name="ReducingPressure">Pressure in Pa at the point that reduces temperature and density.</param>
/// <param name="CriticalTemperature">In K, as the equation of state gives it. Often the reducing temperature.</param>
/// <param name="CriticalDensity">In mol/m³, as the equation of state gives it.</param>
/// <param name="TripleTemperature">In K.</param>
/// <param name="SaturatedVapourDensity">Approximate density in mol/m³ of the saturated vapour.</param>
internal sealed record TransportFluid(
    string Name,
    EquationOfState Equation,
    double ReducingPressure,
    double CriticalTemperature,
    double CriticalDensity,
    double TripleTemperature,
    AncillaryCurve SaturatedVapourDensity)
{
    /// <summary>
    /// Several threads can use the fluid at once. That is safe without a lock: the reference is replaced in one step, and
    /// <see cref="IsothermAt"/> compares the temperature before it uses the object.
    /// </summary>
    private EquationAtTemperature? _lastIsotherm;

    /// <summary>In kg/mol.</summary>
    public double MolarMass => Equation.MolarMass;

    /// <summary>In J/(mol·K). It belongs to the equation of state and differs a little from fluid to fluid.</summary>
    public double GasConstant => Equation.GasConstant;

    /// <summary>
    /// The equation of state at a temperature in K that is the same for many states, such as the one at which the critical
    /// point has no influence any more. The last one is remembered.
    /// </summary>
    public EquationAtTemperature IsothermAt(double temperature)
    {
        if (_lastIsotherm is { } last && last.Temperature == temperature)
        {
            return last;
        }

        EquationAtTemperature isotherm = Equation.AtTemperature(temperature);
        _lastIsotherm = isotherm;
        return isotherm;
    }
}
