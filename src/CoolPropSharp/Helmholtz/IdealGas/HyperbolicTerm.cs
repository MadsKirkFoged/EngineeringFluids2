using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.IdealGas;

/// <summary>
/// alpha = sum of n·ln|sinh(theta·Tc/T)|, or alpha = -sum of n·ln|cosh(theta·Tc/T)|.
/// </summary>
/// <remarks>
/// The ideal-gas part of the GERG-2004 and GERG-2008 equations: Kunz and Wagner, J. Chem. Eng. Data 57 (2012) 3032.
/// No fluid in the data folder has it; it is there for fluids added by the user.
/// </remarks>
/// <param name="data">Coefficients of the term.</param>
/// <param name="reducingTemperature">
/// The temperature in K that forms tau = reducingTemperature / T. It can differ from the Tc of the correlation.
/// </param>
internal sealed class HyperbolicTerm(HyperbolicTermData data, double reducingTemperature) : IHelmholtzTerm
{
    private readonly double _criticalPerReducingTemperature = data.CriticalTemperature / reducingTemperature;

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        foreach ((double n, double theta) in data.Rows)
        {
            double s = theta * _criticalPerReducingTemperature;
            if (data.IsSinh)
            {
                AddLogSinh(ref sum, n, s, tau);
            }
            else
            {
                AddLogCosh(ref sum, -n, s, tau);
            }
        }
    }

    private static void AddLogSinh(ref HelmholtzDerivatives sum, double n, double s, double tau)
    {
        double sinh = Math.Sinh(s * tau);
        double coth = 1 / Math.Tanh(s * tau);
        double perSinhSquared = 1 / (sinh * sinh);

        sum.Value += n * Math.Log(Math.Abs(sinh));
        sum.Tau += n * s * coth;
        sum.TauTau -= n * s * s * perSinhSquared;
        sum.TauTauTau += 2 * n * s * s * s * coth * perSinhSquared;
        sum.TauTauTauTau -= 2 * n * s * s * s * s * perSinhSquared * (3 * coth * coth - 1);
    }

    private static void AddLogCosh(ref HelmholtzDerivatives sum, double n, double s, double tau)
    {
        double cosh = Math.Cosh(s * tau);
        double tanh = Math.Tanh(s * tau);
        double perCoshSquared = 1 / (cosh * cosh);

        sum.Value += n * Math.Log(cosh);
        sum.Tau += n * s * tanh;
        sum.TauTau += n * s * s * perCoshSquared;
        sum.TauTauTau -= 2 * n * s * s * s * tanh * perCoshSquared;
        sum.TauTauTauTau += 2 * n * s * s * s * s * perCoshSquared * (3 * tanh * tanh - 1);
    }
}
