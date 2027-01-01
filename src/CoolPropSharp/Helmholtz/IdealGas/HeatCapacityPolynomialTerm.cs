using CoolPropSharp.Data;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Helmholtz.IdealGas;

/// <summary>
/// The contribution of an ideal-gas heat capacity c_p/R = sum of c·T^t.
/// </summary>
/// <remarks>
/// <para>
/// The second derivative follows directly from the heat capacity: alpha_tautau = -(c_p/R)/tau². Integrating twice
/// gives the value and the first derivative. The integration constants are chosen so that this term adds nothing to
/// enthalpy and entropy at the temperature T0.
/// </para>
/// <para>
/// T is calculated as Tc/tau with the Tc of the correlation. For R123 it differs slightly from the reducing
/// temperature that forms tau (456.82 K against 456.831 K); the original has the same small inconsistency.
/// </para>
/// </remarks>
internal sealed class HeatCapacityPolynomialTerm(HeatCapacityPolynomialData data) : IHelmholtzTerm
{
    /// <summary>An exponent this close to 0 or -1 is taken to be 0 or -1, where the integral is a logarithm.</summary>
    private const double ExponentTolerance = 10 * DoublePrecision.MachineEpsilon;

    /// <inheritdoc/>
    public void AddTo(ref HelmholtzDerivatives sum, double tau, double delta)
    {
        double temperature = data.CriticalTemperature / tau;
        foreach ((double c, double t) in data.Rows)
        {
            (double value, double first) = Integrate(t, temperature, tau);
            double heatCapacity = Math.Pow(temperature, t);
            double second = -heatCapacity / (tau * tau);

            sum.Value += c * value;
            sum.Tau += c * first;
            sum.TauTau += c * second;
            sum.TauTauTau -= c * second * (t + 2) / tau;
            sum.TauTauTauTau += c * second * (t + 2) * (t + 3) / (tau * tau);
        }
    }

    /// <summary>Returns the value and the first derivative for c_p/R = T^t.</summary>
    private (double Value, double First) Integrate(double t, double temperature, double tau)
    {
        double tc = data.CriticalTemperature;
        double t0 = data.ReferenceTemperature;
        double tau0 = tc / t0;

        if (Math.Abs(t) < ExponentTolerance)
        {
            return (1 - tau / tau0 + Math.Log(tau / tau0), 1 / tau - 1 / tau0);
        }

        if (Math.Abs(t + 1) < ExponentTolerance)
        {
            double logarithm = Math.Log(tau0 / tau);
            return ((tau * logarithm + tau - tau0) / tc, logarithm / tc);
        }

        double power = Math.Pow(temperature, t);
        double power0 = Math.Pow(t0, t);
        double value = power0 / t - power / (t * (t + 1)) - power0 * t0 / (temperature * (t + 1));
        double first = (power / tau - power0 * t0 / tc) / (t + 1);
        return (value, first);
    }
}
