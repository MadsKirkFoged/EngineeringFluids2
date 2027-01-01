using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Enhancements of the thermal conductivity near the critical point that hold for one fluid only, in W/(m·K).
/// </summary>
internal static class CriticalConductivity
{
    /// <summary>R123: A. Laesecke, R. A. Perkins and J. B. Howley, Int. J. Refrig. 19 (1996) 231.</summary>
    public static double R123(TransportState state) =>
        0.486742e-2 * Exp(-100 * Pow(state.Uniform.Tau - 1, 4) - 7.08535 * Pow(state.Uniform.Delta - 1, 2));

    /// <summary>
    /// Ammonia: R. Tufeu, D. Y. Ivanov, Y. Garrabos and B. Le Neindre, Ber. Bunsenges. Phys. Chem. 88 (1984) 422. The
    /// shipped data use a newer equation.
    /// </summary>
    public static double Ammonia(TransportState state)
    {
        const double CriticalTemperature = 405.4;
        const double CriticalDensity = 235;
        const double BoltzmannConstant = 1.3806504e-23;

        double temperature = state.Temperature;
        double t = Abs((temperature - CriticalTemperature) / CriticalTemperature);
        double density = state.MassDensity;

        // Enhancement at the critical density.
        double viscosity = (2.60 + 1.6 * t) * 1e-5;
        double pressurePerTemperature = (2.18 - 0.12 * Exp(-17.8 * t)) * 1e5;
        double correlationLength = 1.34e-10 * Pow(t, -0.63) * (1 + Sqrt(t));
        double compressibility = 0.423e-8 * Pow(t, -1.24) * (1 + Sqrt(t) / 0.7);
        double largest = 1.2 * BoltzmannConstant * temperature * temperature
            / (6 * PI * viscosity * correlationLength)
            * pressurePerTemperature * pressurePerTemperature * compressibility
            * Exp(-36 * t * t);

        // At other densities it follows a bell curve of the squared width below. Below 0.6 times the critical density
        // the curve is replaced by a parabola through zero.
        double width = Pow(0.61 * CriticalDensity + 16.5 * Log(t), 2);
        double lowDensity = 0.6 * CriticalDensity;
        double curveDensity = Max(density, lowDensity);
        double enhancement = largest * width / (width + Pow(curveDensity - 0.96 * CriticalDensity, 2));
        return density < lowDensity ? enhancement * Pow(density / lowDensity, 2) : enhancement;
    }
}
