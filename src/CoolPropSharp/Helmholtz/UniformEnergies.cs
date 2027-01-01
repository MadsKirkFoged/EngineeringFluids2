namespace CoolPropSharp.Helmholtz;

/// <summary>
/// Enthalpy, entropy and the other energies of a fluid that fills its volume uniformly, without its pressure, heat capacities and
/// derivatives. A mixture of liquid and vapour needs no more of its phases, and this takes less than half the time of a
/// <see cref="HomogeneousState"/>. The formulas are the same.
/// </summary>
/// <param name="gasConstant">R in J/(mol·K).</param>
/// <param name="temperature">In K.</param>
/// <param name="idealValue">The ideal-gas part of the reduced Helmholtz energy.</param>
/// <param name="idealTau">Its derivative by tau, multiplied by tau.</param>
/// <param name="residual">The residual part.</param>
internal sealed class UniformEnergies(
    double gasConstant, double temperature, double idealValue, double idealTau, EnergyTerms residual)
{
    /// <summary>In J/mol.</summary>
    public double Enthalpy => gasConstant * temperature * (1 + idealTau + residual.Tau + residual.Delta);

    /// <summary>In J/(mol·K).</summary>
    public double Entropy => gasConstant * (idealTau + residual.Tau - idealValue - residual.Value);

    /// <summary>In J/mol.</summary>
    public double InternalEnergy => gasConstant * temperature * (idealTau + residual.Tau);

    /// <summary>In J/mol.</summary>
    public double GibbsEnergy => gasConstant * temperature * (1 + idealValue + residual.Value + residual.Delta);

    /// <summary>In J/mol.</summary>
    public double HelmholtzEnergy => gasConstant * temperature * (idealValue + residual.Value);

    /// <summary>Returns one of these energies, in the molar form.</summary>
    public double this[Property molar] => molar switch
    {
        Property.MolarEnthalpy => Enthalpy,
        Property.MolarEntropy => Entropy,
        Property.MolarInternalEnergy => InternalEnergy,
        Property.MolarGibbsEnergy => GibbsEnergy,
        Property.MolarHelmholtzEnergy => HelmholtzEnergy,
        _ => throw new ArgumentOutOfRangeException(nameof(molar), molar, "This is no energy per mole."),
    };
}

/// <summary>The residual part of the reduced Helmholtz energy with the derivatives that the energies need.</summary>
/// <param name="Value">alpha.</param>
/// <param name="Delta">delta·(d alpha / d delta).</param>
/// <param name="Tau">tau·(d alpha / d tau).</param>
internal readonly record struct EnergyTerms(double Value, double Delta, double Tau);
