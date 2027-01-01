namespace CoolPropSharp;

/// <summary>Temperature, pressure and density at the critical point. They decide what the phase of a uniform fluid is called.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Density">In mol/m³ or kg/m³.</param>
internal readonly record struct CriticalValues(double Temperature, double Pressure, double Density)
{
    /// <summary>Returns the name of the phase of a uniform fluid.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <param name="density">In the unit of <see cref="Density"/>.</param>
    public Phase PhaseOf(double temperature, double pressure, double density) =>
        (pressure > Pressure, temperature > Temperature) switch
        {
            (true, true) => Phase.Supercritical,
            (true, false) => Phase.SupercriticalLiquid,
            (false, true) => Phase.SupercriticalGas,
            (false, false) => density > Density ? Phase.Liquid : Phase.Gas,
        };
}
