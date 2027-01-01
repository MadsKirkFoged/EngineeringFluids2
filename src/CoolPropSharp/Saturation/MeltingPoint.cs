namespace CoolPropSharp.Saturation;

/// <summary>A point on the melting line.</summary>
/// <param name="Temperature">Temperature in K.</param>
/// <param name="Pressure">Pressure in Pa.</param>
internal readonly record struct MeltingPoint(double Temperature, double Pressure);
