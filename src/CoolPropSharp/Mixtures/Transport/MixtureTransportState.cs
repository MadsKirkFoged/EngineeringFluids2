using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>The condition of a mixture in one phase, as the methods for its transport properties see it.</summary>
/// <param name="Equation">The equation of state for the composition.</param>
/// <param name="Uniform">The thermodynamic properties.</param>
/// <param name="Pressure">
/// In Pa. For a cold liquid it is more exact than the pressure that the equation gives for a rounded density.
/// </param>
/// <param name="Composition">The mole fractions.</param>
internal sealed record MixtureTransportState(
    EquationOfState Equation, HomogeneousState Uniform, double Pressure, Composition Composition)
{
    /// <summary>In K.</summary>
    public double Temperature => Uniform.Temperature;

    /// <summary>In mol/m³.</summary>
    public double Density => Uniform.Density;

    /// <summary>
    /// s+ = -s_residual/R. It is 0 for an ideal gas and grows with the density, to about 10 in a cold liquid. In a hot thin gas
    /// of small molecules it can be a little below 0.
    /// </summary>
    public double ReducedResidualEntropy => -Uniform[Property.ResidualMolarEntropy] / Equation.GasConstant;
}
