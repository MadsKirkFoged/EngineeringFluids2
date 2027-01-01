using System.Collections.Immutable;
using CoolPropSharp.Numerics;
using CoolPropSharp.Transport.Fluids;

namespace CoolPropSharp.Water97;

/// <summary>Viscosity and thermal conductivity of water in the form for industrial use.</summary>
/// <remarks>
/// IAPWS R12-08 for the viscosity and IAPWS R15-11 for the conductivity. The background is that of the scientific form,
/// <see cref="WaterTransport"/>. Near the critical point the industrial form is simpler: the viscosity has no
/// enhancement, and the conductivity uses a fit instead of the equation of state at 1.5 times the critical temperature.
/// </remarks>
internal static class IndustrialTransport
{
    /// <summary>In J/(kg·K). Slightly different from the constant of the equation of state.</summary>
    private const double GasConstantOfConductivity = 461.51805;

    /// <summary>
    /// The coefficients of the susceptibility at 1.5 times the critical temperature: one polynomial for each range of
    /// density.
    /// </summary>
    private static readonly ImmutableArray<double[]> s_backgroundPolynomials = ReadBackgroundPolynomials();

    /// <summary>Returns the viscosity in Pa·s.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In kg/m³.</param>
    public static double Viscosity(double temperature, double density) => WaterTransport.ViscosityBackground(
        temperature / WaterConstants.CriticalTemperature, density / WaterConstants.CriticalDensity);

    /// <summary>Returns the thermal conductivity in W/(m·K).</summary>
    public static double Conductivity(UniformWater water)
    {
        double t = water.Temperature / WaterConstants.CriticalTemperature;
        double rho = water.Density / WaterConstants.CriticalDensity;
        var fluctuations = new ReducedFluctuations
        {
            Temperature = t,
            Density = rho,
            Susceptibility = ExcessSusceptibility(water, t, rho),
            HeatCapacity = LimitDivergence(water.IsobaricHeatCapacity / GasConstantOfConductivity),
            HeatCapacityRatio = water.IsobaricHeatCapacity / water.IsochoricHeatCapacity,
            Viscosity = 1e6 * Viscosity(water.Temperature, water.Density),
        };
        return WaterTransport.ConductivityBackground(t, rho)
            + 1e-3 * WaterTransport.Formulation.ConductivityEnhancement(fluctuations);
    }

    /// <summary>How much easier water can be compressed than far above the critical temperature, without unit.</summary>
    private static double ExcessSusceptibility(UniformWater water, double t, double rho)
    {
        double compressibility = LimitDivergence(
            water.DensityPerPressure * WaterConstants.CriticalPressure / WaterConstants.CriticalDensity);
        return rho * (compressibility - BackgroundCompressibility(rho) * 1.5 / t);
    }

    /// <summary>
    /// At the critical point the heat capacity and the compressibility are infinite, and rounding can even make them
    /// negative. The publication replaces them by a large number there.
    /// </summary>
    private static double LimitDivergence(double value)
    {
        const double Largest = 1e13;
        return value is >= 0 and <= Largest ? value : Largest;
    }

    /// <summary>
    /// The reduced compressibility at 1.5 times the critical temperature, where the critical point has no influence.
    /// </summary>
    private static double BackgroundCompressibility(double rho)
    {
        int range = rho switch
        {
            <= 0.310559006 => 0,
            <= 0.776397516 => 1,
            <= 1.242236025 => 2,
            <= 1.863354037 => 3,
            _ => 4,
        };
        return 1 / Polynomial.At(rho, s_backgroundPolynomials[range]);
    }

    /// <summary>In the published table, each column belongs to one range of density.</summary>
    private static ImmutableArray<double[]> ReadBackgroundPolynomials()
    {
        ImmutableArray<ImmutableArray<double>> table = WaterCoefficients.Read("conductivity-background").Table("A");
        return [.. Enumerable.Range(0, table[0].Length).Select(range => table.Select(row => row[range]).ToArray())];
    }
}
