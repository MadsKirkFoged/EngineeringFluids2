using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Contributions to the viscosity of hydrocarbons and hydrogen that do not fit a common form. Most of them are found by
/// symbolic regression: a program searches for the equation.
/// </summary>
/// <remarks>t is T/Tc and r is rho/rho_c with the critical point of each publication. Results are in Pa·s.</remarks>
internal static class HydrocarbonViscosity
{
    /// <summary>Cyclohexane, dilute gas: U. Tariq et al., J. Phys. Chem. Ref. Data 43 (2014) 033101.</summary>
    public static double DiluteCyclohexane(TransportState state)
    {
        double collisionIntegral = Exp(Polynomial.At(1 / state.Temperature, -1.5093, 364.87, -39537));
        return 0.19592e-6 * Sqrt(state.Temperature) / collisionIntegral;
    }

    /// <summary>Benzene: S. Avgeri et al., J. Phys. Chem. Ref. Data 43 (2014) 033103.</summary>
    public static double Benzene(TransportState state)
    {
        (double t, double r) = Reduce(state, 562.02, 304.792);
        return Scale(t, r) * (
            -9.98945 * r * r
            + 86.06260 * r / (2.74872 + 1.11130 * t - r)
            + (-134.1330 * r - 352.473 * r * r) / (6.60989 + 88.4174 * r * r));
    }

    /// <summary>Toluene: S. Avgeri et al., J. Phys. Chem. Ref. Data 44 (2015) 033101.</summary>
    public static double Toluene(TransportState state)
    {
        (double t, double r) = Reduce(state, 591.75, 291.987);
        return Scale(t, r) * (
            (19.919216 * r - 2.6557905 * Pow(r, 4)) / t
            - 135.904211 * Pow(r, 3) / (r * r - 7.9962719 - 11.014795 * t)
            - 10.113817 * r);
    }

    /// <summary>n-Hexane: E. K. Michailidou et al., J. Phys. Chem. Ref. Data 42 (2013) 033104.</summary>
    public static double Hexane(TransportState state)
    {
        (double t, double r) = Reduce(state, 507.82, 233.182);
        return Scale(t, r) * (
            2.53402335 / t
            - 9.724061002 / (0.469437316 + t + 158.5571631 * r * r)
            + 72.42916856 * (1 + r)
                / (10.60751253 + 8.628373915 * t - 6.61346441 * r + r * r - 2.212724566 * r * t));
    }

    /// <summary>n-Heptane: E. K. Michailidou et al., J. Phys. Chem. Ref. Data 43 (2014) 023103.</summary>
    public static double Heptane(TransportState state)
    {
        (double t, double r) = Reduce(state, 540.13, 232);
        return Scale(t, r) * (
            22.15000 * r
            - 15.00870 * r * r
            + 3.71791 * Pow(r, 3)
            + 77.72818 * r / (9.73449 + 9.51900 * t - 6.34076 * r + r * r - 2.51909 * r * t));
    }

    /// <summary>
    /// Hydrogen: C. D. Muzny, M. L. Huber and A. F. Kazakov, J. Chem. Eng. Data 58 (2013) 969. Also for parahydrogen.
    /// </summary>
    public static double Hydrogen(TransportState state)
    {
        double t = state.Temperature / 33.145;
        double r = state.MassDensity * 0.011;
        return 6.43449673e-6 * r * r * Exp(
            4.56334068e-2 * t
            + 2.32797868e-1 / t
            + 9.58326120e-1 * r * r / (1.27941189e-1 + t)
            + 3.63576595e-1 * Pow(r, 6));
    }

    private static (double T, double R) Reduce(
        TransportState state, double criticalTemperature, double criticalMassDensity) =>
        (state.Temperature / criticalTemperature, state.MassDensity / criticalMassDensity);

    /// <summary>
    /// The factor from the theory of hard spheres that these equations share, with the change to Pa·s.
    /// </summary>
    private static double Scale(double t, double r) => 1e-6 * Pow(r, 2.0 / 3) * Sqrt(t);
}
