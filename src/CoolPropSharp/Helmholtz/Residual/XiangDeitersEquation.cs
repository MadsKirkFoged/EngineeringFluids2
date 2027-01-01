using CoolPropSharp.Data;

namespace CoolPropSharp.Helmholtz.Residual;

/// <summary>
/// A generalised equation of state that needs only the critical point and the acentric factor of a fluid.
/// </summary>
/// <remarks>
/// Xiang and Deiters, Chem. Eng. Sci. 63 (2008) 1490, doi:10.1016/j.ces.2007.11.029:
/// alpha = alpha_simple + omega·alpha_acentric + theta·alpha_polar, where omega is the acentric factor and
/// theta = (Z_critical - 0.29)². The three parts have the same exponents and differ only in their coefficients, so
/// the sum is one ordinary <see cref="ExponentialTerm"/>.
/// </remarks>
internal static class XiangDeitersEquation
{
    /// <summary>Critical compressibility factor of a simple fluid.</summary>
    private const double SimpleFluidCompressibility = 0.29;

    private readonly record struct Row(double D, double T, double L, double Simple, double Acentric, double Polar);

    private static readonly Row[] s_rows =
    [
        new(1, 0.25, 0, 8.5740489e-01, 5.6200117e-01, -8.1680511e+01),
        new(1, 1.25, 0, -3.2863233e+00, 3.2439544e+00, 4.6384732e+02),
        new(1, 1.5, 0, 1.6480939e+00, -4.9628768e+00, -2.7970850e+02),
        new(2, 1.375, 0, -5.4524817e-02, -2.2132851e-01, 2.9317364e+01),
        new(3, 0.25, 0, 6.1623592e-02, 9.3388356e-02, -2.2324825e+01),
        new(7, 0.875, 0, 2.7389266e-04, 2.4940171e-05, -5.0932691e-02),
        new(1, 0, 1, -6.0655087e-02, -1.7519204e-01, -7.2836590e+00),
        new(1, 2.375, 1, -3.1811852e-02, 8.9325660e-01, -2.2063100e+02),
        new(2, 2, 1, -1.1550422e-01, 2.9886613e+00, -3.0435126e+02),
        new(5, 2.125, 1, -1.8610466e-02, 1.0881387e-01, 5.8514719e+00),
        new(1, 3.5, 2, -1.8348671e-01, -6.7166746e-01, 1.7995451e+02),
        new(1, 6.5, 2, 5.5071325e-03, 1.4477326e-01, -1.0178400e+02),
        new(4, 4.75, 2, -1.2268039e-02, -2.8716809e-01, 4.0848053e+01),
        new(2, 12.5, 3, -5.0433436e-03, -1.1478402e-01, 1.2411984e+01),
    ];

    /// <param name="criticalTemperature">In K; it is also the reducing temperature.</param>
    /// <param name="criticalPressure">In Pa.</param>
    /// <param name="criticalDensity">In mol/m³; it is also the reducing density.</param>
    /// <param name="acentricFactor">Acentric factor of the fluid.</param>
    /// <param name="gasConstant">In J/(mol·K).</param>
    public static IHelmholtzTerm CreateTerm(
        double criticalTemperature,
        double criticalPressure,
        double criticalDensity,
        double acentricFactor,
        double gasConstant)
    {
        double compressibility = criticalPressure / (gasConstant * criticalTemperature * criticalDensity);
        double theta = Math.Pow(compressibility - SimpleFluidCompressibility, 2);

        return new ExponentialTerm([.. s_rows.Select(row => ExponentialCoefficients.WithDensityDecay(
            n: row.Simple + acentricFactor * row.Acentric + theta * row.Polar,
            d: row.D,
            t: row.T,
            l: row.L))]);
    }
}
