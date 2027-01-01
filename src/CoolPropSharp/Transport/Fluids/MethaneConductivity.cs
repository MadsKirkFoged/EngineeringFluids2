using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Thermal conductivity of methane after D. G. Friend, J. F. Ely and H. Ingham, J. Phys. Chem. Ref. Data 18 (1989) 583.
/// </summary>
/// <remarks>
/// The correlation has its own equation for the viscosity. The derivatives of the Helmholtz energy come from the
/// equation of state in use, while tau and delta are those of the publication.
/// </remarks>
internal static class MethaneConductivity
{
    /// <summary>In K.</summary>
    private const double CriticalTemperature = 190.55;

    /// <summary>In mol/m³.</summary>
    private const double CriticalDensity = 10139.0;

    /// <summary>Depth of the molecular potential epsilon/k in K.</summary>
    private const double WellDepth = 174;

    private static readonly FriendViscosity s_viscosity;
    private static readonly ImmutableArray<DensityTemperatureCoefficients> s_residual;

    static MethaneConductivity()
    {
        DataNode file = CoefficientFile.Read("methane-conductivity");
        s_viscosity = FriendViscosity.Read(file, "viscosity_numerator", "viscosity_denominator");
        s_residual = file.Child("conductivity").ReadDensityTemperatureSum("j");
    }

    /// <summary>Returns the thermal conductivity in W/(m·K).</summary>
    public static double At(TransportState state)
    {
        double tau = CriticalTemperature / state.Temperature;
        double delta = state.MolarDensity / CriticalDensity;
        double reducedTemperature = state.Temperature / WellDepth;

        double diluteViscosity = 10.50 * s_viscosity.Dilute(reducedTemperature);
        double viscosity = diluteViscosity + 12.149 * s_viscosity.Residual(delta, tau);

        double internalFactor = 1.458850 - 0.4377162 / reducedTemperature;
        double idealHeatCapacity = state.Uniform[Property.IdealGasMolarIsobaricHeatCapacity] / state.Fluid.GasConstant;
        double dilute = 0.51828 * diluteViscosity * (3.75 - internalFactor * (2.5 - idealHeatCapacity));

        double residual = 6.29638 * (
            s_residual.At(delta, tau) + 1.5554612 * delta * delta / ReducedVapourDensity(state));

        return 1e-3 * (dilute + residual + Critical(state, tau, delta, viscosity));
    }

    /// <summary>
    /// For a gas below the critical temperature, the density at which it would condense, relative to the critical one;
    /// otherwise 1. The conductivity therefore has small jumps at the critical temperature and density.
    /// </summary>
    private static double ReducedVapourDensity(TransportState state)
    {
        TransportFluid fluid = state.Fluid;
        return state.Temperature < fluid.CriticalTemperature && state.MolarDensity < fluid.CriticalDensity
            ? fluid.SaturatedVapourDensity.At(state.Temperature) / fluid.CriticalDensity
            : 1;
    }

    /// <summary>The enhancement near the critical point in mW/(m·K).</summary>
    private static double Critical(TransportState state, double tau, double delta, double viscosity)
    {
        double temperatureDistance = 1 - 1 / tau;
        double densityDistance = 1 - delta;
        double damping = Exp(
            -2.646 * Sqrt(Abs(temperatureDistance))
            - 2.678 * densityDistance * densityDistance
            + 0.637 * densityDistance);

        double thermalPressure = 1
            + delta * state.Uniform.ResidualHelmholtz.Delta
            - delta * tau * state.Uniform.ResidualHelmholtz.DeltaTau;
        double susceptibility = Susceptibility(state, tau, delta, temperatureDistance, densityDistance);
        return 91.855 / (viscosity * tau * tau) * thermalPressure * thermalPressure
            * Pow(susceptibility, 0.4681) * damping;
    }

    /// <summary>
    /// The reduced susceptibility, a measure of how easily the fluid is compressed. Close to the critical point it
    /// comes from a scaled equation of state, elsewhere from the ordinary one.
    /// </summary>
    private static double Susceptibility(
        TransportState state, double tau, double delta, double temperatureDistance, double densityDistance)
    {
        const double ScalingRegion = 0.03;

        if (Abs(temperatureDistance) >= ScalingRegion || Abs(densityDistance) >= ScalingRegion)
        {
            double stiffness = 1
                + 2 * delta * state.Uniform.ResidualHelmholtz.Delta
                + delta * delta * state.Uniform.ResidualHelmholtz.DeltaDelta;
            return 0.28631 * delta * tau / stiffness;
        }

        return Abs(densityDistance) < 1e-16
            ? 0.0801 * Pow(Abs(temperatureDistance), -1.190)
            : ScaledSusceptibility(temperatureDistance, densityDistance);
    }

    /// <summary>The scaled equation of state of the publication, valid close to the critical point.</summary>
    /// <remarks>
    /// The parameter theta is defined where the number below is positive, and 1 elsewhere. The original tests this with
    /// a wrong sign of an exponent: see 04-16.6 in docs/DIFFERENCES.md.
    /// </remarks>
    public static double ScaledSusceptibility(double temperatureDistance, double densityDistance)
    {
        const double Beta = 0.355;

        double scaledTemperature = temperatureDistance * Pow(Abs(densityDistance), -1 / Beta);
        double number = 1 - 6.098 * scaledTemperature;
        double theta = number > 0 ? 1 + 0.287 * Pow(number, 0.71) : 1;
        double omega = -1.401 * scaledTemperature;
        return 0.1133 * Pow(Abs(densityDistance), -3.352) * Pow(theta, 0.732)
            / (theta + omega * (theta + 0.535));
    }
}
