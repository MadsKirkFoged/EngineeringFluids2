namespace CoolPropSharp.Helmholtz.IdealGas;

/// <summary>
/// alpha = a·ln tau, the contribution of a heat capacity c_v = a·R that does not depend on temperature.
/// </summary>
internal sealed class LogTauTerm(double a) : IHelmholtzTerm
{
    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        double perTau = 1 / tau;

        sum.Value += a * Math.Log(tau);
        sum.Tau += a * perTau;
        sum.TauTau -= a * perTau * perTau;
        sum.TauTauTau += 2 * a * perTau * perTau * perTau;
        sum.TauTauTauTau -= 6 * a * perTau * perTau * perTau * perTau;
    }
}
