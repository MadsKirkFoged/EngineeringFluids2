namespace CoolPropSharp.Saturation;

/// <summary>Liquid and vapour of a pure fluid in equilibrium.</summary>
/// <param name="Temperature">Temperature in K.</param>
/// <param name="Pressure">Pressure in Pa.</param>
/// <param name="LiquidDensity">Density of the saturated liquid in mol/m3.</param>
/// <param name="VapourDensity">Density of the saturated vapour in mol/m3.</param>
internal readonly record struct SaturationPoint(
    double Temperature, double Pressure, double LiquidDensity, double VapourDensity);
