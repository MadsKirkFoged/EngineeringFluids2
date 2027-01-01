using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Transport;

/// <summary>
/// The enhancement of the thermal conductivity near the critical point, after G. A. Olchowy and J. V. Sengers, Int. J.
/// Thermophys. 10 (1989) 417.
/// </summary>
/// <remarks>
/// <para>
/// Near the critical point the density fluctuates over ever longer distances, and these fluctuations carry heat. The
/// size of the regions with equal density is the correlation length. It follows from how easily the fluid can be
/// compressed, compared with a temperature so high that the critical point has no influence.
/// </para>
/// <para>
/// The procedure is that of E. W. Lemmon and R. T Jacobsen, Int. J. Thermophys. 25 (2004) 21. The formulations for
/// water and heavy water use the same functions.
/// </para>
/// </remarks>
internal static class CriticalEnhancement
{
    /// <summary>In J/K. The value of the year 2010, with which the correlations were made.</summary>
    private const double BoltzmannConstant = 1.3806488e-23;

    /// <summary>Universal exponent nu of the correlation length.</summary>
    private const double CorrelationLengthExponent = 0.63;

    /// <summary>
    /// Below this excess susceptibility there is no enhancement. It prevents rounding errors from being taken for one.
    /// </summary>
    private const double SmallestSusceptibility = 10 * DoublePrecision.MachineEpsilon;

    /// <summary>Returns the enhancement in W/(m·K).</summary>
    /// <param name="data">Parameters of the fluid.</param>
    /// <param name="state">The state.</param>
    public static double Conductivity(OlchowySengersData data, TransportState state)
    {
        TransportFluid fluid = state.Fluid;
        double referenceTemperature = data.ReferenceTemperature ?? 1.5 * fluid.Equation.ReducingTemperature;
        double susceptibility = ExcessSusceptibility(
            state, fluid.ReducingPressure, fluid.Equation.ReducingDensity, referenceTemperature);
        return IsNoticeable(susceptibility)
            ? Conductivity(data, state.Uniform, susceptibility, state.Viscosity)
            : 0;
    }

    /// <summary>
    /// Whether the excess susceptibility is so large that there is an enhancement. It is not where a uniform fluid is unstable.
    /// </summary>
    public static bool IsNoticeable(double susceptibility) => !(susceptibility < SmallestSusceptibility);

    /// <summary>Returns the enhancement in W/(m·K) for a known susceptibility.</summary>
    /// <param name="data">Parameters of the fluid.</param>
    /// <param name="uniform">The thermodynamic properties.</param>
    /// <param name="susceptibility">See <see cref="ExcessSusceptibility"/>.</param>
    /// <param name="viscosity">In Pa·s.</param>
    public static double Conductivity(
        OlchowySengersData data, HomogeneousState uniform, double susceptibility, double viscosity)
    {
        double correlationLength = data.CorrelationLength * Math.Pow(
            susceptibility / data.CompressibilityAmplitude, CorrelationLengthExponent / data.CompressibilityExponent);

        double heatCapacity = uniform.IsobaricHeatCapacity;
        double crossover = Crossover(
            data.CutoffWaveNumber * correlationLength,
            heatCapacity / uniform.IsochoricHeatCapacity,
            uniform.Delta);
        return uniform.Density * heatCapacity * data.Amplitude * BoltzmannConstant * uniform.Temperature
            / (6 * Math.PI * viscosity * correlationLength) * crossover;
    }

    /// <summary>
    /// Returns the reduced susceptibility p_c·rho/rho_c²·(drho/dp) minus the part that has nothing to do with the
    /// critical point. It is negative where a uniform fluid is unstable.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="criticalPressure">p_c in Pa.</param>
    /// <param name="criticalDensity">rho_c in mol/m³.</param>
    /// <param name="referenceTemperature">Temperature in K at which the enhancement vanishes.</param>
    public static double ExcessSusceptibility(
        TransportState state, double criticalPressure, double criticalDensity, double referenceTemperature) =>
        ExcessSusceptibilityOf(
            state.Uniform,
            state.PressurePerDensityAt(referenceTemperature),
            criticalPressure,
            criticalDensity,
            referenceTemperature);

    /// <summary>Like the other method, for any equation of state.</summary>
    /// <param name="uniform">The thermodynamic properties.</param>
    /// <param name="slopeAtReference">(dp/drho) in Pa·m³/mol at the same density and the reference temperature.</param>
    /// <param name="criticalPressure">p_c in Pa.</param>
    /// <param name="criticalDensity">rho_c in mol/m³.</param>
    /// <param name="referenceTemperature">Temperature in K at which the enhancement vanishes.</param>
    public static double ExcessSusceptibilityOf(
        HomogeneousState uniform,
        double slopeAtReference,
        double criticalPressure,
        double criticalDensity,
        double referenceTemperature)
    {
        double compressibility = 1 / uniform.GradientOf(Property.Pressure).Y;
        double background = referenceTemperature / uniform.Temperature / slopeAtReference;
        return criticalPressure * uniform.Density / (criticalDensity * criticalDensity)
            * (compressibility - background);
    }

    /// <summary>
    /// The crossover function Omega - Omega0. It is 0 far from the critical point and grows with the correlation
    /// length.
    /// </summary>
    /// <param name="y">Correlation length multiplied by the cut-off wave number.</param>
    /// <param name="heatCapacityRatio">cp/cv.</param>
    /// <param name="reducedDensity">Density divided by the critical density.</param>
    public static double Crossover(double y, double heatCapacityRatio, double reducedDensity)
    {
        double omega = (1 - 1 / heatCapacityRatio) * Math.Atan(y) + y / heatCapacityRatio;
        double omega0 = 1 - Math.Exp(-1 / (1 / y + y * y / (3 * reducedDensity * reducedDensity)));
        return 2 / Math.PI * (omega - omega0);
    }
}
