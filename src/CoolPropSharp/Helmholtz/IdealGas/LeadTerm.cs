namespace CoolPropSharp.Helmholtz.IdealGas;

/// <summary>
/// alpha = ln delta + a1 + a2·tau.
/// </summary>
/// <remarks>
/// The logarithm is the ideal-gas law itself. The constants fix the zero of entropy and enthalpy. This is the only
/// ideal-gas term that depends on density.
/// </remarks>
internal sealed class LeadTerm(double a1, double a2) : IHelmholtzTerm
{
    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        double perDelta = 1 / delta;

        sum.Value += Math.Log(delta) + a1 + a2 * tau;
        sum.Tau += a2;
        sum.Delta += perDelta;
        sum.DeltaDelta -= perDelta * perDelta;
        sum.DeltaDeltaDelta += 2 * perDelta * perDelta * perDelta;
        sum.DeltaDeltaDeltaDelta -= 6 * perDelta * perDelta * perDelta * perDelta;
    }
}
