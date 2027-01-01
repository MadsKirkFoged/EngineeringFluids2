namespace CoolPropSharp.Saturation;

/// <summary>
/// The caloric properties that an equation of state gives for a temperature in K and a density in mol/m3.
/// </summary>
/// <param name="Enthalpy">Molar enthalpy in J/mol.</param>
/// <param name="Entropy">Molar entropy in J/(mol K).</param>
/// <param name="InternalEnergy">Molar internal energy in J/mol.</param>
internal sealed record CaloricEquations(
    Func<double, double, double> Enthalpy,
    Func<double, double, double> Entropy,
    Func<double, double, double> InternalEnergy);
