using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Numerics;
using static System.Math;

namespace CoolPropSharp.Transport.Fluids;

/// <summary>Contributions to the viscosity and thermal conductivity of carbon dioxide.</summary>
internal static class CarbonDioxideTransport
{
    /// <summary>Density of the saturated liquid at the triple point in kg/m³.</summary>
    private const double TripleLiquidDensity = 1178.53;

    /// <summary>
    /// Returns the viscosity in Pa·s of the dilute gas: A. Laesecke and C. D. Muzny, J. Phys. Chem. Ref. Data 46 (2017)
    /// 013107, eq. 4.
    /// </summary>
    public static double DiluteViscosity(TransportState state)
    {
        double temperature = state.Temperature;
        double u = Cbrt(temperature);
        double denominator = 1749.354893188350
            - 369.069300007128 * Sqrt(u)
            + 5423856.34887691 * Exp(-2.21283852168356 * u)
            + (-269503.247933569 + 73145.021531826 * u) * Exp(-u)
            + 5.34368649509278 * Sqrt(temperature);
        return 0.0010055 * Sqrt(temperature) / denominator;
    }

    /// <summary>
    /// Returns the contribution of higher densities to the viscosity in Pa·s: Laesecke and Muzny (2017), eqs. 8 and 9.
    /// </summary>
    public static double ResidualViscosity(TransportState state)
    {
        TransportFluid fluid = state.Fluid;

        // The factor that makes the viscosity of the liquid at the triple point dimensionless.
        double unit = Pow(TripleLiquidDensity, 2.0 / 3) * Sqrt(fluid.GasConstant * fluid.TripleTemperature)
            / (Pow(fluid.MolarMass, 1.0 / 6) * 84446887.43579945);

        double t = state.Temperature / fluid.TripleTemperature;
        double r = state.MassDensity / TripleLiquidDensity;
        return unit * (
            0.360603235428487 * t * Pow(r, 3)
            + (r * r + Pow(r, 8.06282737481277)) / (t - 0.121550806591497));
    }

    /// <summary>
    /// Returns the thermal conductivity in W/(m·K) of the dilute gas: M. L. Huber, E. A. Sykioti, M. J. Assael and R.
    /// A. Perkins, J. Phys. Chem. Ref. Data 45 (2016) 013102, eq. 3.
    /// </summary>
    public static double DiluteConductivity(TransportState state)
    {
        double tau = state.Uniform.Tau;
        return 1e-3 / Sqrt(tau)
            / Polynomial.At(tau, 0.0151874307, 0.0280674040, 0.0228564190, -0.00741624210);
    }

    // ---- Older equations, which the shipped data do not use ----

    /// <summary>
    /// Returns the thermal conductivity in W/(m·K) of the dilute gas: V. Vesovic et al., J. Phys. Chem. Ref. Data 19
    /// (1990) 763.
    /// </summary>
    public static double DiluteConductivity1990(TransportState state)
    {
        const double WellDepth = 251.196;

        DataNode file = CoefficientFile.Read("carbon-dioxide-conductivity-1990");
        ImmutableArray<double> heatCapacityFactors = file.Numbers("c");
        ImmutableArray<double> collisionFactors = file.Numbers("b");

        double temperature = state.Temperature;
        double internalHeatCapacity = 1 + Exp(-183.5 / temperature)
            * Polynomial.At(100 / temperature, heatCapacityFactors.AsSpan()) * temperature / 100;
        double collisionIntegral =
            Polynomial.At(WellDepth / temperature, collisionFactors.AsSpan());
        return 0.475598e-3 * Sqrt(temperature) * (1 + 0.4 * internalHeatCapacity) / collisionIntegral;
    }

    /// <summary>
    /// Returns the enhancement of the conductivity in W/(m·K) near the critical point: G. Scalabrin, P. Marchi, F.
    /// Finezzo and R. Span, J. Phys. Chem. Ref. Data 35 (2006) 1549.
    /// </summary>
    public static double CriticalConductivity2006(TransportState state)
    {
        double t = state.Temperature / 304.1282;
        double r = state.MassDensity / 467.6;

        double alpha = 1 - 0.90 * Acosh(1 + 0.02 * Pow(Pow(1 - t, 2), 0.20));
        double numerator = r * Exp(-Pow(r, 3) / 3 - Pow(6.70697 * (t - 1), 2) - Pow(0.94604 * (r - 1), 2));
        double distance = 1 - 1 / t + 0.30 * Pow(Pow(r - 1, 2), 0.5 / 0.30);
        double denominator = Pow(
            Pow(distance * distance, 0.39751) + Pow(Pow(0.33791 * (r - alpha), 2), 0.77963), 0.79857);
        return 0.775547504e-3 * 4.81384 * numerator / denominator;
    }
}
