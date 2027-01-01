namespace CoolPropSharp;

/// <summary>
/// The state of a reference fluid that corresponds to a state of another fluid: there both have the same
/// compressibility factor and the same reduced residual Helmholtz energy.
/// </summary>
/// <param name="Temperature">Temperature of the reference fluid in K.</param>
/// <param name="MolarDensity">Density of the reference fluid in mol/m³.</param>
public readonly record struct ConformalState(double Temperature, double MolarDensity);
