using System.Collections.Immutable;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>
/// Viscosity and thermal conductivity of heavy water after the older release IAPWS R4-84(2007). The shipped data use
/// <see cref="HeavyWaterTransport"/>; a fluid added by the user can still ask for these.
/// </summary>
internal static class HeavyWaterTransport2007
{
    private const double ReferenceTemperature = 643.847;
    private const double ReferenceDensity = 358;

    private static readonly ImmutableArray<ImmutableArray<double>> s_viscosityTable =
        IapwsFormulation.ReadTable("heavy-water-viscosity-2007", "B");

    /// <summary>Returns the viscosity in Pa·s.</summary>
    public static double Viscosity(TransportState state)
    {
        double temperature = state.Temperature / ReferenceTemperature;
        double density = state.MassDensity / ReferenceDensity;
        double dilute = Sqrt(temperature)
            / Polynomial.At(1 / temperature, 1, 0.940695, 0.578377, -0.202044);
        return 55.2651e-6 * dilute * IapwsFormulation.DensityFactor(s_viscosityTable, temperature, density);
    }

    /// <summary>Returns the thermal conductivity in W/(m·K).</summary>
    public static double Conductivity(TransportState state)
    {
        double temperature = state.Temperature / ReferenceTemperature;
        double density = state.MassDensity / ReferenceDensity;

        double dilute = Polynomial.At(temperature, 1, 37.3223, 22.5485, 13.0465, 0, -2.60735);
        double ofDensity = -167.310 * (1 - Exp(-2.506 * density))
            + Polynomial.At(density, 0, 483.656, -191.039, 73.0358, -7.57467);

        // Enhancement near the critical point and a correction at high density, with the symbols of the release.
        double f1 = Exp(0.144847 * temperature - 5.64493 * temperature * temperature);
        double f2 = Exp(-2.8 * Pow(density - 1, 2)) - 0.080738543 * Exp(-17.9430 * Pow(density - 0.125698, 2));
        double tau = temperature / (Abs(temperature - 1.1) + 1.1);
        double f3 = 1 + Exp(60 * (tau - 1) + 20);
        double f4 = 1 + Exp(100 * (tau - 1) + 15);
        double critical = 35429.6 * f1 * f2 * (1 + f2 * f2 * (5e9 * Pow(f1, 4) / f3 + 3.5 * f2 / f4));
        double dense = -741.112 * Pow(f1, 1.2) * (1 - Exp(-Pow(density / 2.5, 10)));

        return 0.742128e-3 * (dilute + ofDensity + critical + dense);
    }
}
