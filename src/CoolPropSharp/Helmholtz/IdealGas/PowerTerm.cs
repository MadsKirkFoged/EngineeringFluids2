using System.Collections.Immutable;
using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.IdealGas;

/// <summary>
/// alpha = sum of n·tau^t.
/// </summary>
internal sealed class PowerTerm(ImmutableArray<PowerCoefficients> rows) : IHelmholtzTerm
{
    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        foreach ((double n, double t) in rows)
        {
            double value = n * Math.Pow(tau, t);
            double first = value * t / tau;
            double second = first * (t - 1) / tau;
            double third = second * (t - 2) / tau;
            double fourth = third * (t - 3) / tau;

            sum.Value += value;
            sum.Tau += first;
            sum.TauTau += second;
            sum.TauTauTau += third;
            sum.TauTauTauTau += fourth;
        }
    }
}
