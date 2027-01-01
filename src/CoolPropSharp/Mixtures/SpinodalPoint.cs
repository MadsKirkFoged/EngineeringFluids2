namespace CoolPropSharp;

/// <summary>A condition at which a uniform mixture or pure fluid becomes unstable against small disturbances.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa. It is negative for a liquid that is stretched.</param>
/// <param name="MolarDensity">In mol/m³.</param>
public sealed record SpinodalPoint(double Temperature, double Pressure, double MolarDensity);
