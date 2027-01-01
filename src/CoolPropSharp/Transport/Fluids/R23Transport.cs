using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Viscosity and thermal conductivity of R23 after Z. Shan, S. G. Penoncello and R. T Jacobsen, ASHRAE Trans. 106
/// (2000) 757.
/// </summary>
/// <remarks>
/// Both correlations are a mixture of a gas and a liquid. The weights are powers of the density relative to that of an
/// extremely compressed liquid. A third term is a small enhancement at the critical point.
/// </remarks>
internal static class R23Transport
{
    private const double CriticalTemperature = 299.2793;

    /// <summary>In mol/L.</summary>
    private const double CriticalDensity = 7.5114;

    /// <summary>In J/(mol·K), as in the publication.</summary>
    private const double GasConstant = 8.31451;

    /// <summary>Returns the viscosity in Pa·s.</summary>
    public static double Viscosity(TransportState state)
    {
        const double LiquidDensity = 32.174;

        double temperature = state.Temperature;
        double u = Log(temperature / 243.91);
        double collisionIntegral = Exp(Polynomial.At(
            u, 0.4425728, -0.5138403, 0.1547566, -0.02821844, 0.001578286));
        double gas = 1.25 * 0.021357 * Sqrt(70.014 * temperature) / (0.4278 * 0.4278 * collisionIntegral);

        return 1e-6 * (
            Mixture(state, LiquidDensity, exponent: 1.3163, gas, liquidFactor: 0.1832, activationEnergy: 771.23)
            + CriticalEnhancement(state, amplitude: 3.967));
    }

    /// <summary>Returns the thermal conductivity in W/(m·K).</summary>
    public static double Conductivity(TransportState state)
    {
        const double LiquidDensity = 68.345;

        double gas = -2.5370 + 0.05366 * state.Temperature;
        return 1e-3 * (
            Mixture(state, LiquidDensity, exponent: 0.94215, gas, liquidFactor: 0.14914, activationEnergy: 2508.58)
            + CriticalEnhancement(state, amplitude: 25));
    }

    private static double Mixture(
        TransportState state,
        double liquidDensity,
        double exponent,
        double gas,
        double liquidFactor,
        double activationEnergy)
    {
        double density = state.MolarDensity / 1000;
        double free = liquidDensity - density;
        double liquid = liquidFactor * liquidDensity * liquidDensity / free * Sqrt(state.Temperature)
            * Exp(density / free * activationEnergy / (GasConstant * state.Temperature));
        return Pow(free / liquidDensity, exponent) * gas + Pow(density / liquidDensity, exponent) * liquid;
    }

    /// <summary>The distances from the critical point are not reduced: they are in mol/L and K.</summary>
    private static double CriticalEnhancement(TransportState state, double amplitude) =>
        amplitude
        / Cosh(state.MolarDensity / 1000 - CriticalDensity)
        / Cosh(state.Temperature - CriticalTemperature);
}
