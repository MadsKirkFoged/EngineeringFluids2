using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Contributions to the viscosity and thermal conductivity of ethane after D. G. Friend, H. Ingham and J. F. Ely, J.
/// Phys. Chem. Ref. Data 20 (1991) 275.
/// </summary>
internal static class EthaneTransport
{
    /// <summary>Depth of the molecular potential epsilon/k in K.</summary>
    private const double WellDepth = 245;

    private const double CriticalTemperature = 305.33;

    /// <summary>In mol/m³.</summary>
    private const double CriticalDensity = 6870;

    private static readonly FriendViscosity s_viscosity = FriendViscosity.Read(
        CoefficientFile.Read("ethane-viscosity"), "numerator", "denominator");

    /// <summary>Returns the viscosity in Pa·s of the dilute gas.</summary>
    public static double DiluteViscosity(TransportState state) =>
        12.0085e-6 * s_viscosity.Dilute(state.Temperature / WellDepth);

    /// <summary>Returns the contribution of the density to the viscosity in Pa·s.</summary>
    public static double ResidualViscosity(TransportState state) => 15.977e-6 * s_viscosity.Residual(
        state.MolarDensity / CriticalDensity, CriticalTemperature / state.Temperature);

    /// <summary>Returns the thermal conductivity in W/(m·K) of the dilute gas.</summary>
    /// <param name="diluteViscosity">Viscosity of the dilute gas in Pa·s.</param>
    /// <param name="state">The state.</param>
    public static double DiluteConductivity(double diluteViscosity, TransportState state)
    {
        double internalFactor = 1.7104147 - 0.6936482 * WellDepth / state.Temperature;

        // The publication reduces the temperature with 305.33 K, but the heat capacity comes from the equation of
        // state, which has a slightly different reducing temperature. The original mixes the two in this way.
        double tau = CriticalTemperature / state.Temperature;
        double heatCapacity = tau * tau * state.Uniform.IdealHelmholtz.TauTau;
        return 0.276505e-3 * diluteViscosity * 1e6 * (3.75 - internalFactor * (heatCapacity + 1.5));
    }
}

/// <summary>The form that D. G. Friend and co-workers use for the viscosity of methane and of ethane.</summary>
/// <param name="DiluteFactors">
/// Factors of the powers -1, -2/3, -1/3, ... of the reduced temperature in the inverse collision integral.
/// </param>
/// <param name="Numerator">Terms of the residual viscosity.</param>
/// <param name="Denominator">Terms of its denominator, to which 1 is added.</param>
internal sealed record FriendViscosity(
    ImmutableArray<double> DiluteFactors,
    ImmutableArray<DensityTemperatureCoefficients> Numerator,
    ImmutableArray<DensityTemperatureCoefficients> Denominator)
{
    public static FriendViscosity Read(DataNode file, string numerator, string denominator) => new(
        file.Numbers("C"),
        file.Child(numerator).ReadDensityTemperatureSum(),
        file.Child(denominator).ReadDensityTemperatureSum());

    /// <summary>Returns the viscosity of the dilute gas without its constant factor.</summary>
    /// <param name="reducedTemperature">T* = T / (epsilon/k).</param>
    public double Dilute(double reducedTemperature) =>
        Sqrt(reducedTemperature) / reducedTemperature
        * Polynomial.At(Cbrt(reducedTemperature), DiluteFactors.AsSpan());

    /// <summary>Returns the contribution of the density without its constant factor.</summary>
    public double Residual(double delta, double tau) => Numerator.At(delta, tau) / (1 + Denominator.At(delta, tau));
}
