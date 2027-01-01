namespace CoolPropSharp.Helmholtz.IdealGas;

/// <summary>
/// alpha = a1 + a2·tau.
/// </summary>
/// <remarks>
/// Shifts the zero of the caloric properties and nothing else: enthalpy changes by R·T_reducing·a2 and entropy by
/// -R·a1.
/// </remarks>
internal sealed class OffsetTerm(double a1, double a2) : IHelmholtzTerm
{
    /// <summary>Entropy part: the entropy changes by -R times this number.</summary>
    public double A1 { get; } = a1;

    /// <summary>Enthalpy part: the enthalpy changes by R·T_reducing times this number.</summary>
    public double A2 { get; } = a2;

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        sum.Value += A1 + A2 * tau;
        sum.Tau += A2;
    }
}
