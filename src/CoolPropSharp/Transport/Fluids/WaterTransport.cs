using System.Collections.Immutable;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>Viscosity and thermal conductivity of water and steam.</summary>
/// <remarks>
/// M. L. Huber et al., J. Phys. Chem. Ref. Data 38 (2009) 101, and IAPWS R12-08 for the viscosity; M. L. Huber et al.,
/// J. Phys. Chem. Ref. Data 41 (2012) 033102, and IAPWS R15-11 for the conductivity.
/// </remarks>
internal static class WaterTransport
{
    /// <summary>The constants that the scientific and the industrial form have in common.</summary>
    public static IapwsFormulation Formulation { get; } = new()
    {
        ReferenceTemperature = 647.096,
        ReferenceDensity = 322,
        ReferencePressure = 22.064e6,
        ViscosityCutoffLength = 1.1,
        ShortCorrelationLength = 0.3817016416,
        ConductivityCutoffLength = 0.4,
        ConductivityAmplitude = 177.8514,
    };

    private static readonly ImmutableArray<ImmutableArray<double>> s_viscosityTable =
        IapwsFormulation.ReadTable("water-viscosity", "H");

    private static readonly ImmutableArray<ImmutableArray<double>> s_conductivityTable =
        IapwsFormulation.ReadTable("water-conductivity", "L");

    /// <summary>Returns the viscosity in Pa·s.</summary>
    public static double Viscosity(TransportState state) =>
        ViscosityBackground(Formulation.ReducedTemperature(state), Formulation.ReducedDensity(state))
        * Formulation.ViscosityEnhancement(state);

    /// <summary>Returns the thermal conductivity in W/(m·K).</summary>
    /// <param name="viscosity">Viscosity of the state in Pa·s.</param>
    /// <param name="state">The state.</param>
    public static double Conductivity(double viscosity, TransportState state) =>
        ConductivityBackground(Formulation.ReducedTemperature(state), Formulation.ReducedDensity(state))
        + 1e-3 * Formulation.ConductivityEnhancement(viscosity * 1e6, state);

    /// <summary>The viscosity in Pa·s without the influence of the critical point.</summary>
    /// <param name="temperature">Divided by the critical temperature.</param>
    /// <param name="density">Divided by the critical density.</param>
    public static double ViscosityBackground(double temperature, double density)
    {
        double dilute = 100 * Sqrt(temperature)
            / Polynomial.At(1 / temperature, 1.67752, 2.20462, 0.6366564, -0.241605);
        return 1e-6 * dilute * IapwsFormulation.DensityFactor(s_viscosityTable, temperature, density);
    }

    /// <summary>The conductivity in W/(m·K) without the influence of the critical point.</summary>
    /// <param name="temperature">Divided by the critical temperature.</param>
    /// <param name="density">Divided by the critical density.</param>
    public static double ConductivityBackground(double temperature, double density)
    {
        double dilute = Sqrt(temperature) / Polynomial.At(
            1 / temperature, 2.443221e-3, 1.323095e-2, 6.770357e-3, -3.454586e-3, 4.096266e-4);
        return 1e-3 * dilute * IapwsFormulation.DensityFactor(s_conductivityTable, temperature, density);
    }
}
