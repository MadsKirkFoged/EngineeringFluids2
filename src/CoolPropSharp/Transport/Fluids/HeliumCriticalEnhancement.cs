using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// The enhancement of the thermal conductivity of helium near its critical point, after B. A. Hands and V. D. Arp,
/// Cryogenics 21 (1981) 697.
/// </summary>
/// <remarks>
/// It depends on the isothermal compressibility. Close to the critical point the authors did not trust their equation
/// of state and took the compressibility from the scaled equation of the National Bureau of Standards (NBS):
/// p - p(T, rho_c) is proportional to dRho^delta·h(x) with x = dT·dRho^(-1/beta), where dT and dRho are the relative
/// distances from the critical point.
/// </remarks>
internal static class HeliumCriticalEnhancement
{
    private const double CriticalTemperature = 5.18992;

    /// <summary>In kg/m³.</summary>
    private const double CriticalDensity = 69.158;

    /// <summary>In Pa.</summary>
    private const double CriticalPressure = 2.2746e5;

    // Parameters of the scaled equation with their usual symbols.
    private const double X0 = 0.392;
    private const double E1 = 2.8461;
    private const double E2 = 0.27156;
    private const double Beta = 0.3554;
    private const double Gamma = 1.1743;
    private const double Delta = 4.304;

    /// <summary>Returns the enhancement in W/(m·K).</summary>
    /// <param name="viscosity">Viscosity of the state in Pa·s.</param>
    /// <param name="state">The state.</param>
    public static double At(double viscosity, TransportState state)
    {
        double temperature = state.Temperature;
        if (temperature is <= 3.5 or >= 12)
        {
            return 0;
        }

        double density = state.MassDensity;
        double temperatureDistance = Abs(1 - temperature / CriticalTemperature);
        double densityDistance = Abs(1 - density / CriticalDensity);
        double compressibility = Compressibility(state, temperatureDistance, densityDistance);
        double pressurePerTemperature = state.PressurePerTemperature;

        // The origin of the first two factors is not known; the original took them from REFPROP.
        return 3.4685233e-17 * 3.726229668 * Sqrt(compressibility) * temperature * temperature / (density * viscosity)
            * pressurePerTemperature * pressurePerTemperature
            * Exp(-18.66 * Pow(temperatureDistance, 2) - 4.25 * Pow(densityDistance, 4));
    }

    /// <summary>
    /// Returns the isothermal compressibility in 1/Pa, with a smooth transition from the equation of state to the
    /// scaled equation.
    /// </summary>
    private static double Compressibility(TransportState state, double temperatureDistance, double densityDistance)
    {
        double ofEquationOfState = state.Uniform[Property.IsothermalCompressibility];
        double weight = Pow(temperatureDistance / 0.2, 2) + Pow(densityDistance / 0.25, 2);
        return weight > 1
            ? ofEquationOfState
            : weight * ofEquationOfState
                + (1 - weight) * ScaledCompressibility(state.MassDensity, temperatureDistance, densityDistance);
    }

    /// <summary>Returns the isothermal compressibility in 1/Pa from the scaled equation.</summary>
    /// <remarks>
    /// The original has the exponents of x and of u wrong: see 04-16.1 in docs/DIFFERENCES.md. With them the
    /// compressibility is up to 100 times too large, or even negative.
    /// </remarks>
    public static double ScaledCompressibility(double density, double temperatureDistance, double densityDistance)
    {
        // At the critical density x is infinite. A tiny distance gives the limit, because the terms cancel there.
        densityDistance = Max(densityDistance, 1e-6);

        double x = temperatureDistance * Pow(densityDistance, -1 / Beta);
        double u = 1 + x / X0;
        double power = E2 * Pow(u, 2 * Beta);
        double exponent = (Gamma - 1) / (2 * Beta);
        double h = E1 * u * Pow(1 + power, exponent);
        double slope = E1 / X0 * Pow(1 + power, exponent - 1) * (1 + power + (Gamma - 1) * power);

        double reducedDensity = density / CriticalDensity;
        return 1 / (CriticalPressure * reducedDensity * reducedDensity * Pow(densityDistance, Delta - 1)
            * (Delta * h - x / Beta * slope));
    }
}
