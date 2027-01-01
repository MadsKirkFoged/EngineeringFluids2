namespace CoolPropSharp;

/// <summary>What is roughly known about a state before it is calculated.</summary>
/// <param name="Temperature">
/// In K. Selects one state when several saturated states match, for example two with the same enthalpy of the vapour.
/// </param>
/// <param name="MolarDensity">
/// In mol/m³. The search for the density at a pressure and a temperature starts here.
/// </param>
public sealed record StartingGuess(double? Temperature = null, double? MolarDensity = null);
