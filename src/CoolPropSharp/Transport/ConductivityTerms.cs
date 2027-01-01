using CoolPropSharp.Data;

namespace CoolPropSharp.Transport;

/// <summary>
/// The terms of which the conductivity correlations of many fluids are made. Their coefficients are in the data files.
/// </summary>
/// <remarks>All results are in W/(m·K). tau is an inverse reduced temperature and delta a reduced density.</remarks>
internal static class ConductivityTerms
{
    /// <summary>A quotient of two sums of powers of the reduced temperature.</summary>
    public static double Dilute(PolynomialRatioDiluteConductivityData data, TransportState state)
    {
        double reducedTemperature = state.Temperature / data.ReducingTemperature;
        return data.Numerator.At(reducedTemperature) / data.Denominator.At(reducedTemperature);
    }

    /// <summary>
    /// The form of E. W. Lemmon and R. T Jacobsen, Int. J. Thermophys. 25 (2004) 21, for air and its components.
    /// </summary>
    public static double Dilute(
        ViscosityAndPowersDiluteConductivityData data, double diluteViscosity, TransportState state) =>
        data.ViscosityFactor * diluteViscosity * 1e6 + data.Rows.At(state.Uniform.Tau);

    /// <summary>A sum of powers of temperature and density.</summary>
    public static double Residual(PolynomialResidualConductivityData data, TransportState state) => data.Rows.At(
        state.MassDensity / data.ReducingMassDensity, data.ReducingTemperature / state.Temperature);

    /// <summary>A sum of powers of temperature and density, some of them damped at high density.</summary>
    public static double Residual(DampedPolynomialResidualConductivityData data, TransportState state) =>
        data.Rows.At(state.Uniform.Delta, state.Uniform.Tau, sign: -1);
}
