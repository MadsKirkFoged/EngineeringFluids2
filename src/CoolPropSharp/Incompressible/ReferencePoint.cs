namespace CoolPropSharp.Incompressible;

/// <summary>The condition at which enthalpy and entropy of a liquid have agreed values.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="MassEnthalpy">Enthalpy there in J/kg.</param>
/// <param name="MassEntropy">Entropy there in J/(kg·K).</param>
internal readonly record struct ReferencePoint(
    double Temperature, double Pressure, double MassEnthalpy, double MassEntropy)
{
    /// <summary>Zero at 20 °C and one atmosphere, for every liquid and every composition.</summary>
    public static ReferencePoint Default { get; } = new(293.15, 101_325, 0, 0);
}
