namespace CoolPropSharp;

/// <summary>A point at which liquid and vapour of a mixture become identical.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa. It can be negative at an unstable point.</param>
/// <param name="MolarDensity">In mol/m³.</param>
/// <param name="IsStable">
/// Whether the mixture really has this critical point. At an unstable one it would rather split into other phases.
/// </param>
public readonly record struct CriticalPoint(double Temperature, double Pressure, double MolarDensity, bool IsStable);
