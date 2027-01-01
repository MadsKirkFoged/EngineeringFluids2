using System.Collections.Immutable;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>Viscosity and thermal conductivity of heavy water.</summary>
/// <remarks>
/// M. J. Assael et al., J. Phys. Chem. Ref. Data 50 (2021) 033102, and IAPWS R17-20 for the viscosity; M. L. Huber et
/// al., J. Phys. Chem. Ref. Data 51 (2022) 013102, and IAPWS R18-21 for the conductivity.
/// </remarks>
internal static class HeavyWaterTransport
{
    private static readonly IapwsFormulation s_formulation = new()
    {
        ReferenceTemperature = 643.847,
        ReferenceDensity = 356,
        ReferencePressure = 21.6618e6,
        ViscosityCutoffLength = 0.4,
        ShortCorrelationLength = 0.03021806692,
        ConductivityCutoffLength = 0.36,
        ConductivityAmplitude = 175.9870,
    };

    private static readonly ImmutableArray<ImmutableArray<double>> s_viscosityTable =
        IapwsFormulation.ReadTable("heavy-water-viscosity", "H");

    private static readonly ImmutableArray<ImmutableArray<double>> s_conductivityTable =
        IapwsFormulation.ReadTable("heavy-water-conductivity", "L");

    /// <summary>Returns the viscosity in Pa·s.</summary>
    public static double Viscosity(TransportState state)
    {
        double temperature = s_formulation.ReducedTemperature(state);
        double dilute = Sqrt(temperature)
            * Polynomial.At(temperature, 0.889754, 61.22217, -44.8866, 111.5812, 3.547412)
            / Polynomial.At(temperature, 0.79637, 2.38127, -0.33463, 2.669, 0.000211366);
        return 1e-6 * dilute
            * s_formulation.DensityFactor(s_viscosityTable, state)
            * s_formulation.ViscosityEnhancement(state);
    }

    /// <summary>Returns the thermal conductivity in W/(m·K).</summary>
    /// <param name="viscosity">Viscosity of the state in Pa·s.</param>
    /// <param name="state">The state.</param>
    public static double Conductivity(double viscosity, TransportState state)
    {
        double temperature = s_formulation.ReducedTemperature(state);
        double dilute = Sqrt(temperature)
            * Polynomial.At(temperature, 1, 3.3620798, -1.0191198, 2.8518117)
            / Polynomial.At(temperature, 0.10779213, -0.034637234, 0.036603464, 0.0091018912);
        return 1e-3 * (
            dilute * s_formulation.DensityFactor(s_conductivityTable, state)
            + s_formulation.ConductivityEnhancement(viscosity * 1e6, state));
    }
}
