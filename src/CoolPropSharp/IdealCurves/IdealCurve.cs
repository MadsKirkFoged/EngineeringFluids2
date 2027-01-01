namespace CoolPropSharp;

/// <summary>
/// Curves on which a real fluid behaves like an ideal gas in one respect. They reach very high temperatures and pressures, so
/// they show whether an equation of state can be extrapolated: with a good equation they are smooth.
/// </summary>
/// <remarks>
/// Z = p·v / (R·T) is the compressibility factor. It is 1 for an ideal gas, and all of its derivatives are 0. See R. Span and
/// W. Wagner, Int. J. Thermophys. 18 (1997) 1415.
/// </remarks>
public enum IdealCurve
{
    /// <summary>Z = 1, also called Zeno line. Attraction and repulsion of the molecules cancel in the pressure.</summary>
    Ideal,

    /// <summary>
    /// (dZ/dp) = 0 at constant temperature. It starts at the Boyle temperature, where the second virial coefficient is zero.
    /// </summary>
    Boyle,

    /// <summary>
    /// (dZ/dT) = 0 at constant pressure: the inversion curve. Between it and the axis of temperature a gas cools down in a throttle, and
    /// outside of it, it warms up.
    /// </summary>
    JouleThomsonInversion,

    /// <summary>
    /// (dZ/dT) = 0 at constant density. A gas that expands into a vacuum keeps its temperature here. For most fluids it starts
    /// at 7 to 20 times the critical temperature.
    /// </summary>
    JouleInversion,
}

/// <summary>A point of an <see cref="IdealCurve"/>.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="MolarDensity">In mol/m³.</param>
public sealed record IdealCurvePoint(double Temperature, double Pressure, double MolarDensity);
